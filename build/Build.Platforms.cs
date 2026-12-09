using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Nuke.Common;
using Nuke.Common.IO;
using NSkia.Tooling;
using Serilog;

/// <summary>Native builds for the targets other than Linux, from native/generated and the archive's defines.txt.</summary>
partial class Build
{
    [Parameter("Android NDK for the android-* natives (default: ANDROID_NDK_HOME or ANDROID_NDK_ROOT)")]
    readonly AbsolutePath Ndk;

    /// <summary>The native targets, named like the assets of the skia-builder release.</summary>
    static readonly string[] NativeTargets =
    [
        "linux-x64", "linux-arm64", "win-x64", "win-arm64", "osx-x64", "osx-arm64", "android-arm64", "android-x64",
        "ios", "tvos", "maccatalyst", "browser-wasm-emscripten-3.1.56", "browser-wasm-emscripten-6.0.3",
    ];

    const string AndroidApi = "24";
    const string AppleMinimumOS = "15.0";

    static string HostOs => OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Linux";

    static string TargetHost(string target) => target switch
    {
        _ when target.StartsWith("linux-") || target.StartsWith("android-") || target.StartsWith("browser-wasm-") => "Linux",
        _ when target.StartsWith("win-") => "Windows",
        _ => "macOS",
    };

    /// <summary>The files a target's build writes to native/out/&lt;target&gt;/.</summary>
    static string[] NativeFiles(string target) => target switch
    {
        _ when target.StartsWith("linux-") || target.StartsWith("android-") => ["libnskia.so"],
        _ when target.StartsWith("win-") => ["libnskia.dll"],
        _ when target.StartsWith("osx-") => ["libnskia.dylib"],
        _ when target.StartsWith("browser-wasm-") => ["nskia.a"],
        "maccatalyst" => ["libnskia.framework.zip"],
        _ => [$"{target}/libnskia.framework/libnskia", $"{target}simulator/libnskia.framework/libnskia"],
    };

    AbsolutePath NativeOutDir(string target) => RootDirectory / "native" / "out" / target;

    async Task BuildNativeTarget(string target)
    {
        if (!NativeTargets.Contains(target)) throw new Exception($"Unknown native target {target}; one of {string.Join(", ", NativeTargets)}");
        if (TargetHost(target) != HostOs) throw new Exception($"{target} builds on {TargetHost(target)}, not on {HostOs}");
        if (SkiaDir != null) throw new Exception("--skia-dir is for Linux natives only");
        var skia = await SkiaFetcher.EnsureSkiaAsync(RootDirectory, target, LogInfo);
        var outDir = NativeOutDir(target);
        outDir.CreateOrCleanDirectory();
        if (target.StartsWith("android-")) BuildAndroid(target, skia, outDir);
        else if (target.StartsWith("browser-wasm-")) await BuildWasm(target, skia, outDir);
        else if (target.StartsWith("win-")) BuildWindows(target, skia, outDir);
        else if (target.StartsWith("osx-")) BuildMac(target, skia, outDir);
        else BuildAppleMobile(target, skia, outDir);
        CopyLicenses(skia, outDir);
        CheckNativeTarget(target);
    }

    /// <summary>The archive's licenses/ go with the native library, for the package's third-party notices.</summary>
    static void CopyLicenses(string skia, AbsolutePath outDir)
    {
        var licenses = Path.Combine(skia, "licenses");
        if (Directory.Exists(licenses)) ((AbsolutePath)licenses).Copy(outDir / "licenses", ExistsPolicy.MergeAndOverwrite);
    }

    // ------------------------------------------------------------------ CMake

    /// <summary>Builds native/ for one target or slice and returns the build directory.</summary>
    AbsolutePath CMake(string slice, string skia, string libDir, string defines, IEnumerable<string> args, IReadOnlyDictionary<string, string> env = null)
    {
        var obj = RootDirectory / "native" / "obj" / $"{slice}{(TrackLive ? "-track" : "")}";
        var configure = new List<string>
        {
            "-S", RootDirectory / "native", "-B", obj, "-G", "Ninja", "-DCMAKE_BUILD_TYPE=Release",
            $"-DNSKIA_RID={slice}", $"-DNSKIA_SKIA_DIR={skia}", $"-DNSKIA_SKIA_LIB_DIR={libDir}", $"-DNSKIA_DEFINES_FILE={defines}",
            $"-DNSKIA_TRACK_LIVE={(TrackLive ? "ON" : "OFF")}",
        };
        configure.AddRange(args);
        SkiaFetcher.Run("cmake", configure, LogInfo, env, null);
        SkiaFetcher.Run("cmake", ["--build", obj], LogInfo, env, null);
        return obj;
    }

    // ------------------------------------------------------------------ Android

    void BuildAndroid(string target, string skia, AbsolutePath outDir)
    {
        var ndk = Ndk ?? (AbsolutePath)(Environment.GetEnvironmentVariable("ANDROID_NDK_HOME") ?? Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT")
            ?? throw new Exception("Pass --ndk or set ANDROID_NDK_HOME to an Android NDK (r27 or later)"));
        var libDir = SkiaFetcher.LibDir(skia, target);
        var obj = CMake(target, skia, libDir, Path.Combine(libDir, "defines.txt"),
        [
            $"-DCMAKE_TOOLCHAIN_FILE={ndk / "build" / "cmake" / "android.toolchain.cmake"}",
            $"-DANDROID_ABI={(target == "android-arm64" ? "arm64-v8a" : "x86_64")}",
            $"-DANDROID_PLATFORM=android-{AndroidApi}",
            "-DANDROID_STL=c++_static",
        ]);
        var strip = Directory.GetFiles(ndk / "toolchains" / "llvm" / "prebuilt", "llvm-strip", SearchOption.AllDirectories).First();
        SkiaFetcher.Run(strip, ["--strip-unneeded", "-o", outDir / "libnskia.so", obj / "libnskia.so"], LogInfo);
    }

    // ------------------------------------------------------------------ WebAssembly

    /// <summary>Compiles with the Emscripten packs named in the archive's build-info.json.</summary>
    async Task BuildWasm(string target, string skia, AbsolutePath outDir)
    {
        var info = JsonNode.Parse(File.ReadAllText(Path.Combine(skia, "build-info.json")))!["toolchain"]!;
        var emscripten = await EnsureEmscripten(info);
        var root = emscripten / "Sdk" / "tools";
        var env = new Dictionary<string, string>
        {
            ["DOTNET_EMSCRIPTEN_LLVM_ROOT"] = root / "bin",
            ["DOTNET_EMSCRIPTEN_BINARYEN_ROOT"] = root,
            ["DOTNET_EMSCRIPTEN_NODE_JS"] = emscripten / "Node" / "tools" / "bin" / "node",
            ["EM_CACHE"] = emscripten / "Cache" / "tools" / "emscripten" / "cache",
            ["EM_FROZEN_CACHE"] = "1",
        };
        var libDir = SkiaFetcher.LibDir(skia, target);
        var obj = CMake(target, skia, libDir, Path.Combine(libDir, "defines.txt"),
            [$"-DCMAKE_TOOLCHAIN_FILE={root / "emscripten" / "cmake" / "Modules" / "Platform" / "Emscripten.cmake"}"], env);
        File.Copy(obj / "libnskia.a", outDir / "nskia.a", true);
        (outDir / "licenses" / "notomono").CreateDirectory();
        File.Copy(RootDirectory / "native" / "fonts" / "NotoMono.LICENSE", outDir / "licenses" / "notomono" / "LICENSE", true);
        foreach (var lib in Directory.GetFiles(libDir, "*.a"))
            File.Copy(lib, outDir / Path.GetFileName(lib), true);
    }

    async Task<AbsolutePath> EnsureEmscripten(JsonNode toolchain)
    {
        var version = toolchain["emscripten"]!.GetValue<string>();
        var dir = RootDirectory / "external" / "emscripten" / version;
        var stamp = dir / ".nskia-emscripten";
        var packs = toolchain["packs"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!.GetValue<string>());
        var expected = string.Join("\n", packs.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"));
        if (stamp.FileExists() && File.ReadAllText(stamp) == expected) return dir;
        dir.CreateOrCleanDirectory();
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NSkia-build");
        foreach (var (name, spec) in packs)
        {
            var parts = spec.Split(' ');
            var (id, packVersion) = (parts[0].ToLowerInvariant(), parts[1]);
            Log.Information("Downloading {Pack} {Version}", parts[0], packVersion);
            var bytes = await http.GetByteArrayAsync($"https://api.nuget.org/v3-flatcontainer/{id}/{packVersion}/{id}.{packVersion}.nupkg");
            using var zip = new ZipArchive(new MemoryStream(bytes));
            zip.ExtractToDirectory(dir / name);
        }
        // nupkgs carry no file modes.
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            if (Path.GetFileName(Path.GetDirectoryName(file)) == "bin" || Path.GetExtension(file) is "" or ".py")
                File.SetUnixFileMode(file, File.GetUnixFileMode(file) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        File.WriteAllText(stamp, expected);
        return dir;
    }

    // ------------------------------------------------------------------ Windows

    void BuildWindows(string target, string skia, AbsolutePath outDir)
    {
        var arm64 = target == "win-arm64";
        var env = VsDevEnvironment(arm64 ? "arm64" : "x64");
        var llvm = (AbsolutePath)(Environment.GetEnvironmentVariable("NSKIA_LLVM") ?? @"C:\Program Files\LLVM");
        var libDir = SkiaFetcher.LibDir(skia, target);
        var triple = arm64 ? "aarch64-pc-windows-msvc" : "x86_64-pc-windows-msvc";
        var obj = CMake(target, skia, libDir, Path.Combine(libDir, "defines.txt"),
        [
            $"-DCMAKE_C_COMPILER={llvm / "bin" / "clang-cl.exe"}", $"-DCMAKE_CXX_COMPILER={llvm / "bin" / "clang-cl.exe"}",
            $"-DCMAKE_LINKER={llvm / "bin" / "lld-link.exe"}", $"-DCMAKE_C_COMPILER_TARGET={triple}", $"-DCMAKE_CXX_COMPILER_TARGET={triple}",
            "-DCMAKE_SYSTEM_NAME=Windows", $"-DCMAKE_SYSTEM_PROCESSOR={(arm64 ? "ARM64" : "AMD64")}",
        ], env);
        File.Copy(obj / "libnskia.dll", outDir / "libnskia.dll", true);
        if ((obj / "libnskia.pdb").FileExists()) File.Copy(obj / "libnskia.pdb", outDir / "libnskia.pdb", true);
    }

    /// <summary>The environment of vcvarsall.bat for the target architecture.</summary>
    static Dictionary<string, string> VsDevEnvironment(string arch)
    {
        var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        var vs = Capture(vswhere, "-latest", "-products", "*", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath").First().Trim();
        var vcvars = Path.Combine(vs, "VC", "Auxiliary", "Build", "vcvarsall.bat");
        var hostArch = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64";
        var spec = hostArch == arch ? arch : $"{hostArch}_{arch}";
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // cmd.exe does not understand the \" escaping of ArgumentList, so its command line is passed as is.
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/s /c \"\"{vcvars}\" {spec} > nul && set\"") { RedirectStandardOutput = true };
        using var process = System.Diagnostics.Process.Start(psi)!;
        var output = process.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        process.WaitForExit();
        if (process.ExitCode != 0) throw new Exception($"vcvarsall.bat {spec} exited with {process.ExitCode}");
        foreach (var line in output.Select(l => l.TrimEnd('\r')))
        {
            var eq = line.IndexOf('=');
            if (eq > 0) env[line[..eq]] = line[(eq + 1)..];
        }
        return env;
    }

    // ------------------------------------------------------------------ macOS

    void BuildMac(string target, string skia, AbsolutePath outDir)
    {
        var arm64 = target == "osx-arm64";
        var libDir = SkiaFetcher.LibDir(skia, target);
        var sdk = Capture("xcrun", "--sdk", "macosx", "--show-sdk-path").First().Trim();
        var obj = CMake(target, skia, libDir, Path.Combine(libDir, "defines.txt"),
        [
            $"-DCMAKE_OSX_SYSROOT={sdk}", $"-DCMAKE_OSX_ARCHITECTURES={(arm64 ? "arm64" : "x86_64")}",
            "-DCMAKE_OSX_DEPLOYMENT_TARGET=11.0",
        ]);
        SkiaFetcher.Run("strip", ["-x", "-o", outDir / "libnskia.dylib", obj / "libnskia.dylib"], LogInfo);
    }

    // ------------------------------------------------------------------ iOS, tvOS, Mac Catalyst

    sealed record AppleSlice(string Framework, string Platform, string Sdk, string XcLibrary, (string Arch, string Triple, string Defines)[] Archs);

    static AppleSlice[] AppleSlices(string target) => target switch
    {
        "ios" =>
        [
            new("ios", "iPhoneOS", "iphoneos", "ios-arm64", [("arm64", $"arm64-apple-ios{AppleMinimumOS}", "ios-arm64")]),
            new("iossimulator", "iPhoneSimulator", "iphonesimulator", "ios-arm64_x86_64-simulator",
                [("arm64", $"arm64-apple-ios{AppleMinimumOS}-simulator", "ios-simulator-arm64"), ("x86_64", $"x86_64-apple-ios{AppleMinimumOS}-simulator", "ios-simulator-x64")]),
        ],
        "tvos" =>
        [
            new("tvos", "AppleTVOS", "appletvos", "tvos-arm64", [("arm64", $"arm64-apple-tvos{AppleMinimumOS}", "tvos-arm64")]),
            new("tvossimulator", "AppleTVSimulator", "appletvsimulator", "tvos-arm64_x86_64-simulator",
                [("arm64", $"arm64-apple-tvos{AppleMinimumOS}-simulator", "tvos-simulator-arm64"), ("x86_64", $"x86_64-apple-tvos{AppleMinimumOS}-simulator", "tvos-simulator-x64")]),
        ],
        "maccatalyst" =>
        [
            new("maccatalyst", "MacOSX", "macosx", "ios-arm64_x86_64-maccatalyst",
                [("arm64", $"arm64-apple-ios{AppleMinimumOS}-macabi", "maccatalyst-arm64"), ("x86_64", $"x86_64-apple-ios{AppleMinimumOS}-macabi", "maccatalyst-x64")]),
        ],
        _ => throw new Exception($"{target} is not an Apple mobile target"),
    };

    /// <summary>
    /// One libnskia.framework per slice, combined with lipo. The Mac Catalyst framework is zipped because its
    /// symbolic links do not survive a NuGet package.
    /// </summary>
    void BuildAppleMobile(string target, string skia, AbsolutePath outDir)
    {
        var archiveOut = SkiaFetcher.LibDir(skia, target);
        var version = SkiaFetcher.ReadLock(RootDirectory).Version;
        foreach (var slice in AppleSlices(target))
        {
            var libDir = RootDirectory / "native" / "obj" / $"{slice.Framework}-libs";
            libDir.CreateOrCleanDirectory();
            foreach (var xc in Directory.GetDirectories(archiveOut, "*.xcframework"))
                foreach (var lib in Directory.GetFiles(Path.Combine(xc, slice.XcLibrary), "*.a"))
                    File.CreateSymbolicLink(libDir / Path.GetFileName(lib), lib);
            var sdk = Capture("xcrun", "--sdk", slice.Sdk, "--show-sdk-path").First().Trim();
            var binaries = new List<string>();
            foreach (var (arch, triple, defines) in slice.Archs)
            {
                var obj = CMake($"{(slice.Framework == "maccatalyst" ? "maccatalyst" : slice.Framework)}-{arch}", skia, libDir,
                    Path.Combine(archiveOut, defines, "defines.txt"),
                    [$"-DCMAKE_OSX_SYSROOT={sdk}", $"-DCMAKE_OSX_ARCHITECTURES={arch}", $"-DNSKIA_APPLE_TARGET={triple}"]);
                binaries.Add(obj / "libnskia");
            }
            // Mac Catalyst: the framework (for in-repo apps) and its zip (for the package) side by side.
            var framework = slice.Framework == "maccatalyst" ? outDir / "libnskia.framework" : outDir / slice.Framework / "libnskia.framework";
            framework.CreateOrCleanDirectory();
            var binaryDir = slice.Framework == "maccatalyst" ? framework / "Versions" / "A" : framework;
            var resources = slice.Framework == "maccatalyst" ? binaryDir / "Resources" : framework;
            resources.CreateDirectory();
            SkiaFetcher.Run("lipo", ["-create", .. binaries, "-output", binaryDir / "libnskia"], LogInfo);
            SkiaFetcher.Run("strip", ["-x", binaryDir / "libnskia"], LogInfo);
            File.WriteAllText(resources / "Info.plist", FrameworkPlist(slice, version));
            if (slice.Framework == "maccatalyst")
            {
                File.CreateSymbolicLink(framework / "Versions" / "Current", "A");
                File.CreateSymbolicLink(framework / "libnskia", "Versions/Current/libnskia");
                File.CreateSymbolicLink(framework / "Resources", "Versions/Current/Resources");
                SkiaFetcher.Run("ditto", ["-c", "-k", "--sequesterRsrc", "--keepParent", framework, outDir / "libnskia.framework.zip"], LogInfo);
            }
        }
    }

    static string FrameworkPlist(AppleSlice slice, string version) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>CFBundleDevelopmentRegion</key><string>en</string>
          <key>CFBundleExecutable</key><string>libnskia</string>
          <key>CFBundleIdentifier</key><string>NSkia.libnskia</string>
          <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
          <key>CFBundleName</key><string>libnskia</string>
          <key>CFBundlePackageType</key><string>FMWK</string>
          <key>CFBundleShortVersionString</key><string>{version}</string>
          <key>CFBundleVersion</key><string>{version}</string>
          <key>CFBundleSupportedPlatforms</key><array><string>{slice.Platform}</string></array>
          <key>{(slice.Framework == "maccatalyst" ? "LSMinimumSystemVersion" : "MinimumOSVersion")}</key><string>{(slice.Framework == "maccatalyst" ? "11.0" : AppleMinimumOS)}</string>
        </dict>
        </plist>
        """;

    // ------------------------------------------------------------------ WebAssembly smoke test

    /// <summary>
    /// The WebAssembly target frameworks, the Emscripten Node pack each one runs with, and its native target. The .NET
    /// 11 SDK builds both, with the wasm-tools (net11.0) and wasm-tools-net10 (net10.0) workloads.
    /// </summary>
    static readonly (string Framework, string NodePack, string Target)[] WasmFrameworks =
    [
        ("net10.0", "3.1.56", "browser-wasm-emscripten-3.1.56"),
        ("net11.0", "6.0.2", "browser-wasm-emscripten-6.0.3"),
    ];

    const string WasmSdkBand = "11.0.100";

    Target WasmSmoke => _ => _
        .Description("Publish tests/NSkia.WasmSmoke from artifacts/packages for net10.0 and net11.0 with the .NET 11 SDK and run it with Node")
        .Executes(() =>
        {
            var version = PackagesDirectory.GlobFiles("Avalonia.NSkia.*.nupkg").Select(p => Regex.Match(p.Name, @"^Avalonia\.NSkia\.(\d[^a-z]*?)\.nupkg$"))
                .FirstOrDefault(m => m.Success)?.Groups[1].Value ?? throw new Exception($"No Avalonia.NSkia package in {PackagesDirectory}: run ./build.sh Pack");
            var hash = Regex.Match(File.ReadAllText(RootDirectory / "src" / "NSkia" / "Generated" / "Common.g.cs"), "BindingHash = \"([0-9a-f]+)\"").Groups[1].Value;
            foreach (var (framework, nodePack, _) in WasmFrameworks)
            {
                var dir = ArtifactsDirectory / "wasm-smoke" / framework;
                dir.CreateOrCleanDirectory();
                foreach (var file in Directory.GetFiles(RootDirectory / "tests" / "NSkia.WasmSmoke"))
                    File.Copy(file, dir / Path.GetFileName(file));
                File.WriteAllText(dir / "global.json", $$"""{ "sdk": { "version": "{{WasmSdkBand}}", "rollForward": "latestFeature" } }""");
                File.WriteAllText(dir / "Directory.Build.props", $"<Project><PropertyGroup><TargetFramework>{framework}</TargetFramework><NSkiaVersion>{version}</NSkiaVersion></PropertyGroup></Project>");
                File.WriteAllText(dir / "nuget.config", $"""
                    <?xml version="1.0" encoding="utf-8"?>
                    <configuration>
                      <packageSources>
                        <clear />
                        <add key="nskia" value="{PackagesDirectory}" />
                        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                      </packageSources>
                    </configuration>
                    """);
                SkiaFetcher.Run("dotnet", ["publish", dir / "NSkia.WasmSmoke.csproj", "-c", "Release", "-p:RestoreNoCache=true", "-o", dir / "publish"], LogInfo, null, dir);
                var wwwroot = dir / "publish" / "wwwroot";
                File.Copy(dir / "main.mjs", wwwroot / "main.mjs", true);
                // Under Node, .NET loads its boot resources relative to the working directory.
                var output = CaptureIn(wwwroot, NodeFor(nodePack), "main.mjs");
                var line = output.LastOrDefault(l => l.StartsWith("hash=")) ?? throw new Exception($"{framework}: no result line in {string.Join(Environment.NewLine, output)}");
                Log.Information("{Framework}: {Line}", framework, line);
                if (!line.StartsWith($"hash={hash} ") || !line.Contains("center=ff0000ff") || line.Contains("png=0 ") || !line.EndsWith(" default=Noto Mono"))
                    throw new Exception($"{framework}: unexpected result {line}");
            }
        });

    /// <summary>Node from an installed Emscripten workload pack (Microsoft.NET.Runtime.Emscripten.&lt;version&gt;.Node.*).</summary>
    static string NodeFor(string emscripten)
    {
        var dotnet = Path.GetDirectoryName(Capture("dotnet", "--list-sdks").Select(l => Regex.Match(l, @"\[(.+)\]")).First(m => m.Success).Groups[1].Value)!;
        var node = Directory.GetDirectories(Path.Combine(dotnet, "packs"), $"Microsoft.NET.Runtime.Emscripten.{emscripten}.Node.*")
            .SelectMany(Directory.GetDirectories)
            .Select(v => Path.Combine(v, "tools", "bin", OperatingSystem.IsWindows() ? "node.exe" : "node")).Where(File.Exists).OrderBy(n => n).LastOrDefault();
        return node ?? throw new Exception($"No Emscripten {emscripten} Node pack: install the wasm-tools and wasm-tools-net10 workloads with the .NET {WasmSdkBand} SDK");
    }

    // ------------------------------------------------------------------ checks

    /// <summary>Checks that only nskia_* is exported and that shared libraries depend only on system libraries.</summary>
    void CheckNativeTarget(string target)
    {
        var outDir = NativeOutDir(target);
        foreach (var file in NativeFiles(target))
            if (!(outDir / file).FileExists()) throw new Exception($"{outDir / file} does not exist");
        if (target.StartsWith("linux-")) { CheckNative(target); return; }

        List<string> exported;
        List<string> deps = [];
        Func<string, bool> allowed;
        if (target.StartsWith("android-"))
        {
            var lib = outDir / "libnskia.so";
            var readelf = AndroidTool("llvm-readelf");
            deps = Capture(readelf, "-d", "-W", lib).Select(l => Regex.Match(l, @"\(NEEDED\)\s+Shared library: \[(.+)\]")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
            allowed = d => d is "libc.so" or "libm.so" or "libdl.so" or "liblog.so" or "libandroid.so" or "libEGL.so" or "libGLESv2.so";
            exported = Capture(readelf, "--dyn-syms", "-W", lib).Select(l => l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                .Where(p => p.Length >= 8 && p[6] != "UND" && p[4] == "GLOBAL" && p[3] is "FUNC" or "OBJECT").Select(p => p[7]).ToList();
            var align = Capture(readelf, "-l", "-W", lib).Where(l => l.TrimStart().StartsWith("LOAD"))
                .Select(l => Convert.ToInt64(l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Last(), 16)).Min();
            if (align < 0x4000) throw new Exception($"libnskia.so LOAD segments are aligned to {align:#,0}; Android needs 16 KB");
        }
        else if (target.StartsWith("browser-wasm-"))
        {
            Log.Information("NativeChecks {Target}: {Size:N0} bytes", target, new FileInfo(outDir / "nskia.a").Length);
            return;
        }
        else if (target.StartsWith("win-"))
        {
            var dll = outDir / "libnskia.dll";
            var readobj = Path.Combine(Environment.GetEnvironmentVariable("NSKIA_LLVM") ?? @"C:\Program Files\LLVM", "bin", "llvm-readobj.exe");
            var lines = Capture(readobj, "--coff-exports", "--coff-imports", dll);
            exported = lines.Select(l => Regex.Match(l, @"^\s*Name: (\S+)$")).Where(m => m.Success).Select(m => m.Groups[1].Value)
                .Where(n => !n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList();
            deps = lines.Select(l => Regex.Match(l, @"^\s*Name: (\S+\.dll)$", RegexOptions.IgnoreCase)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
            allowed = d => !Regex.IsMatch(d, @"^(vcruntime|msvcp|ucrtbase)", RegexOptions.IgnoreCase);
        }
        else
        {
            var binaries = target.StartsWith("osx-") ? [outDir / "libnskia.dylib"] : AppleSlices(target).Where(s => s.Framework != "maccatalyst")
                .Select(s => outDir / s.Framework / "libnskia.framework" / "libnskia").ToList();
            if (target == "maccatalyst") binaries = [outDir / "libnskia.framework" / "Versions" / "A" / "libnskia"];
            exported = binaries.SelectMany(b => Capture("nm", "-gUj", b)).Where(s => s.Length > 0 && !s.EndsWith(':')).Select(s => s.TrimStart('_')).Distinct().ToList();
            // otool prints a "<file> (architecture x):" header per slice of a universal binary.
            deps = binaries.SelectMany(b => Capture("otool", "-L", b)).Where(l => l.StartsWith('\t')).Select(l => l.Trim().Split(' ')[0]).Distinct().ToList();
            allowed = d => d.StartsWith("/System/Library/") || d.StartsWith("/System/iOSSupport/") || d.StartsWith("/usr/lib/") || d.StartsWith("@rpath/libnskia");
        }
        var stray = exported.Where(n => !n.StartsWith("nskia_", StringComparison.Ordinal)).ToList();
        if (stray.Count > 0) throw new Exception($"Symbols exported outside nskia_*: {string.Join(", ", stray.Take(20))}");
        var unexpected = deps.Where(d => !allowed(d)).ToList();
        if (unexpected.Count > 0) throw new Exception($"Unexpected dependencies: {string.Join(", ", unexpected)}");
        Log.Information("NativeChecks {Target}: {Exports} exports, dependencies [{Deps}]", target, exported.Count, string.Join(", ", deps));
    }

    string AndroidTool(string name)
    {
        var ndk = Ndk ?? (AbsolutePath)(Environment.GetEnvironmentVariable("ANDROID_NDK_HOME") ?? Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT"));
        return Directory.GetFiles(ndk / "toolchains" / "llvm" / "prebuilt", name, SearchOption.AllDirectories).First();
    }
}
