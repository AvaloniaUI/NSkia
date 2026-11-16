using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nuke.Common;
using Nuke.Common.IO;
using NSkia.Tooling;
using Serilog;

/// <summary>Native build of libnskia.so.</summary>
partial class Build
{
    [Parameter("A self-built Skia tree to use instead of the pinned archive (local debugging only, never packed)")]
    readonly AbsolutePath SkiaDir;

    [Parameter("Extra gn args for BuildSkiaLocal, for example 'is_debug=false skia_use_lto=true'")]
    readonly string GnArgs;

    [Parameter("Build the natives with -DNSKIA_TRACK_LIVE (leak tests)")]
    readonly bool TrackLive;

    [Parameter("Build with the host compiler instead of the gcc-11 Ubuntu 20.04 image")]
    readonly bool NoDocker;

    [Parameter("Build linux-arm64 on an x64 host in the arm64 image under qemu instead of cross-compiling with clang")]
    readonly bool Emulate;

    /// <summary>linux-arm64 on an x64 host: cross-compile in the x64 image unless --emulate.</summary>
    bool CrossCompile(string rid) => rid == "linux-arm64" && SkiaFetcher.HostRid() == "linux-x64" && !Emulate && !NoDocker;

    static readonly string[] AllowedNeeded =
    [
        "libc.so.6", "libm.so.6", "libpthread.so.0", "libdl.so.2", "libfontconfig.so.1",
        "ld-linux-x86-64.so.2", "ld-linux-aarch64.so.1",
    ];

    static readonly Version MaxGlibc = new(2, 31);

    AbsolutePath NativeOut(string rid) => RootDirectory / "native" / "out" / rid / "libnskia.so";

    Target Native => _ => _
        .Description("Build libnskia.so for --rid from native/generated, then run NativeChecks")
        .DependsOn(GenerateBindings)
        .Executes(async () =>
        {
            var rid = HostOrRid;
            string skia;
            string libDir = null;
            if (SkiaDir != null)
            {
                skia = SkiaDir;
                var outs = Directory.GetDirectories(SkiaDir / "out").Where(d => d.Contains($"linux-{(rid == "linux-arm64" ? "arm64" : "x64")}")).ToList();
                libDir = outs.FirstOrDefault() ?? throw new Exception($"No out/*-linux-* directory in {SkiaDir}; run BuildSkiaLocal first");
            }
            else
                skia = await SkiaFetcher.EnsureSkiaAsync(RootDirectory, rid, SkiaConfig, LogInfo);

            var cmakeArgs = new List<string>
            {
                $"-DNSKIA_SKIA_CONFIG={SkiaConfig}",
                $"-DNSKIA_TRACK_LIVE={(TrackLive ? "ON" : "OFF")}",
            };
            if (NoDocker)
            {
                var skiaRel = Path.GetRelativePath(RootDirectory, skia);
                if (libDir != null) cmakeArgs.Add($"-DNSKIA_SKIA_LIB_DIR={libDir}");
                SkiaFetcher.Run("bash", new[] { (string)(RootDirectory / "native" / "build-native.sh"), rid, skiaRel }.Concat(cmakeArgs), LogInfo);
            }
            else
            {
                var imageRid = CrossCompile(rid) ? "linux-x64" : rid;
                if (CrossCompile(rid)) cmakeArgs.Add("-DCMAKE_TOOLCHAIN_FILE=/src/native/cmake/aarch64-linux-gnu-clang.cmake");
                SkiaFetcher.EnsureImage(RootDirectory, imageRid, LogInfo);
                var args = new List<string> { "run", "--rm", "--platform", SkiaFetcher.DockerPlatform(imageRid), "-u", $"{Id("-u")}:{Id("-g")}", "-v", $"{RootDirectory}:/src", "-w", "/src" };
                string skiaInContainer;
                if (skia.StartsWith(RootDirectory, StringComparison.Ordinal))
                    skiaInContainer = Path.GetRelativePath(RootDirectory, skia);
                else
                {
                    args.AddRange(["-v", $"{skia}:/skia"]);
                    skiaInContainer = "/skia";
                }
                if (libDir != null)
                    cmakeArgs.Add($"-DNSKIA_SKIA_LIB_DIR=/skia/{Path.GetRelativePath(skia, libDir)}");
                args.Add(SkiaFetcher.NativeImage(imageRid));
                args.AddRange(["native/build-native.sh", rid, skiaInContainer]);
                args.AddRange(cmakeArgs);
                SkiaFetcher.Run("docker", args, LogInfo);
            }
            CheckNative(rid);
        });

    Target NativeChecks => _ => _
        .Description("Check NEEDED entries, the glibc baseline and the exported symbols of libnskia.so")
        .Executes(() => CheckNative(HostOrRid));

    void CheckNative(string rid)
    {
        var lib = NativeOut(rid);
        if (!lib.FileExists()) throw new Exception($"{lib} does not exist");

        var needed = Capture("readelf", "-d", "-W", lib)
            .Select(l => Regex.Match(l, @"\(NEEDED\)\s+Shared library: \[(.+)\]"))
            .Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
        var unexpected = needed.Except(AllowedNeeded).ToList();
        if (unexpected.Count > 0) throw new Exception($"Unexpected NEEDED entries: {string.Join(", ", unexpected)}");

        var dynsyms = Capture("readelf", "--dyn-syms", "-W", lib);
        var glibc = dynsyms.SelectMany(l => Regex.Matches(l, @"GLIBC_(\d+(?:\.\d+)+)").Select(m => Version.Parse(m.Groups[1].Value)))
            .DefaultIfEmpty(new Version(0, 0)).Max();
        if (glibc > MaxGlibc) throw new Exception($"libnskia.so needs GLIBC_{glibc}; the baseline is {MaxGlibc}");

        var exported = dynsyms
            .Select(l => l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 8 && p[6] != "UND" && p[4] == "GLOBAL" && p[3] is "FUNC" or "OBJECT")
            .Select(p => p[7].Split('@')[0]).ToList();
        var stray = exported.Where(n => !n.StartsWith("nskia_", StringComparison.Ordinal)).ToList();
        if (stray.Count > 0) throw new Exception($"Symbols exported outside nskia_*: {string.Join(", ", stray.Take(20))}");

        Log.Information("NativeChecks {Rid}: {Size:N0} bytes, {Exports} exports, NEEDED [{Needed}], max GLIBC_{Glibc}",
            rid, new FileInfo(lib).Length, exported.Count, string.Join(", ", needed), glibc);
    }

    static List<string> Capture(string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        var lines = new List<string>();
        string line;
        while ((line = p.StandardOutput.ReadLine()) != null) lines.Add(line);
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception($"{file} exited with {p.ExitCode}");
        return lines;
    }

    static string Id(string flag) => Capture("id", flag).Single().Trim();

    // ------------------------------------------------------------------ Skia build arguments

    /// <summary>The gn arguments of tools/skia_release/build.py for a Linux Release (or Debug) build.</summary>
    static List<string> LinuxGnArgs(string rid, bool debug, string compilerPrefix = "")
    {
        var arm = rid == "linux-arm64";
        var args = new List<string> { debug ? "is_debug=true" : "is_official_build=true" };
        args.AddRange(
        [
            $"target_cpu=\"{(arm ? "arm64" : "x64")}\"",
            "skia_use_system_expat=false", "skia_use_system_libjpeg_turbo=false", "skia_use_system_libpng=false",
            "skia_use_system_libwebp=false", "skia_use_system_zlib=false", "skia_use_system_freetype2=false",
            "skia_use_system_harfbuzz=false", "skia_pdf_subset_harfbuzz=true", "skia_use_system_icu=false",
            "skia_enable_skottie=true", "extra_cflags=[]", "extra_cflags_cc=[]", "extra_cflags+=[\"-fvisibility=default\"]",
            "skia_icu_data_filter=\"//third_party/externals/icu/filters/common.json\"",
            "skia_icu_data_filter_patch=\"//third_party/icu/skiko_desktop/filter.patch\"",
            "skia_use_vulkan=true",
        ]);
        if (arm)
            args.AddRange(["skia_gl_standard=\"gles\"", "skia_use_egl=true",
                "extra_cflags_cc+=[\"-fno-exceptions\",\"-fno-rtti\",\"-D_GLIBCXX_USE_CXX11_ABI=0\",\"-mno-outline-atomics\"]"]);
        else
            args.Add("extra_cflags_cc+=[\"-fno-exceptions\",\"-fno-rtti\",\"-D_GLIBCXX_USE_CXX11_ABI=0\"]");
        args.AddRange([$"cc=\"{compilerPrefix}gcc-11\"", $"cxx=\"{compilerPrefix}g++-11\"", "skia_gpu_as_extension=true", "skia_enable_graphite=true"]);
        return args;
    }

    /// <summary>The third-party checkouts that a Linux build with LinuxGnArgs needs (Dawn, ANGLE, SwiftShader, V8 and emsdk are not).</summary>
    static readonly string[] LocalBuildDeps =
    [
        "buildtools", "brotli", "dng_sdk", "expat", "freetype", "harfbuzz", "highway", "icu", "libjpeg-turbo", "libpng",
        "libwebp", "perfetto", "piex", "vulkanmemoryallocator", "vulkan-headers", "vulkan-utility-libraries", "wuffs", "zlib",
    ];

    Target BuildSkiaLocal => _ => _
        .Description("Build a Skia checkout (--skia-dir) with the Linux arguments of the pinned release, plus --gn-args")
        .Requires(() => SkiaDir)
        .Executes(() =>
        {
            var rid = HostOrRid;
            var outDir = $"out/{SkiaConfig}-linux-{(rid == "linux-arm64" ? "arm64" : "x64")}";

            // Sync only the dependencies this configuration uses.
            var deps = File.ReadAllLines(SkiaDir / "DEPS");
            var filtered = deps.Where(l =>
            {
                var m = Regex.Match(l, "^\\s*\"([^\"]+)\"\\s*:");
                if (!m.Success || !(m.Groups[1].Value.StartsWith("third_party/externals/", StringComparison.Ordinal) || m.Groups[1].Value == "buildtools"))
                    return true;
                var name = m.Groups[1].Value.Replace("third_party/externals/", "");
                return LocalBuildDeps.Contains(name);
            });
            var depsFile = SkiaDir / "DEPS.nskia";
            File.WriteAllLines(depsFile, filtered);
            var sync = new ProcessStartInfo("python3") { WorkingDirectory = SkiaDir };
            sync.ArgumentList.Add(SkiaDir / "tools" / "git-sync-deps");
            sync.Environment["GIT_SYNC_DEPS_PATH"] = depsFile;
            sync.Environment["GIT_SYNC_DEPS_SKIP_EMSDK"] = "1";
            using (var p = Process.Start(sync))
            {
                p.WaitForExit();
                if (p.ExitCode != 0) throw new Exception("git-sync-deps failed");
            }
            if (!(SkiaDir / "bin" / "gn").FileExists())
                SkiaFetcher.Run("python3", [SkiaDir / "bin" / "fetch-gn"], LogInfo);

            var args = LinuxGnArgs(rid, SkiaConfig == "Debug");
            if (NoDocker) args = args.Select(a => a.Replace("gcc-11", "gcc").Replace("g++-11", "g++")).ToList();
            if (!string.IsNullOrWhiteSpace(GnArgs)) args.Add(GnArgs);
            var script = $"bin/gn gen {outDir} --args='{string.Join(" ", args)}' && ninja -C {outDir} skia modules skia_ganesh_ext skia_graphite_ext";
            if (NoDocker)
                SkiaFetcher.Run("bash", ["-c", $"cd '{SkiaDir}' && {script}"], LogInfo);
            else
            {
                SkiaFetcher.EnsureImage(RootDirectory, rid, LogInfo);
                SkiaFetcher.Run("docker", ["run", "--rm", "--platform", SkiaFetcher.DockerPlatform(rid), "-u", $"{Id("-u")}:{Id("-g")}",
                    "-v", $"{SkiaDir}:/skia", "-w", "/skia", SkiaFetcher.NativeImage(rid), "bash", "-c", script], LogInfo);
            }
            Log.Information("Built {Dir}. Use ./build.sh Native --skia-dir {Skia}", SkiaDir / outDir, SkiaDir);
        });

    Target VerifyDefines => _ => _
        .Description("Compare bindings/defines.*.rsp with `gn desc` of the pinned Skia tag")
        .Executes(() =>
        {
            var lockFile = SkiaFetcher.ReadLock(RootDirectory);
            var src = RootDirectory / "external" / "skia-src" / lockFile.Tag;
            if (!(src / "BUILD.gn").FileExists())
            {
                src.CreateOrCleanDirectory();
                SkiaFetcher.Run("git", ["clone", "--depth", "1", "--branch", lockFile.Tag, $"https://github.com/{lockFile.Repository}.git", src], LogInfo);
            }
            if (!(src / "bin" / "gn").FileExists())
                SkiaFetcher.Run("python3", [src / "bin" / "fetch-gn"], LogInfo);

            string[] targets =
            [
                "//:skia", "//:skia_ganesh_ext", "//:skia_graphite_ext", "//modules/skparagraph:skparagraph",
                "//modules/skottie:skottie", "//modules/svg:svg", "//modules/skunicode:skunicode_icu",
            ];
            var sets = new Dictionary<string, HashSet<string>>();
            foreach (var rid in new[] { "linux-x64", "linux-arm64" })
            {
                var outDir = src / "out" / ("verify-" + rid);
                SkiaFetcher.Run(src / "bin" / "gn", ["gen", outDir, $"--root={src}", "--args=" + string.Join(" ", LinuxGnArgs(rid, false).Select(a => a.Replace("gcc-11", "gcc").Replace("g++-11", "g++")))], LogInfo);
                var defines = new HashSet<string>();
                foreach (var t in targets)
                    foreach (var d in Capture(src / "bin" / "gn", "desc", outDir, t, "defines", $"--root={src}"))
                        if (!d.Contains("_IMPLEMENTATION") && !d.StartsWith("U_", StringComparison.Ordinal) && d.Trim().Length > 0)
                            defines.Add("-D" + d.Trim());
                sets[rid] = defines;
            }
            var common = sets["linux-x64"];
            var arm = sets["linux-arm64"].Except(common).ToHashSet();
            var expectedCommon = File.ReadAllLines(RootDirectory / "bindings" / "defines.linux.rsp").Where(l => l.Trim().Length > 0).ToHashSet();
            var expectedArm = File.ReadAllLines(RootDirectory / "bindings" / "defines.linux-arm64.rsp").Where(l => l.Trim().Length > 0).ToHashSet();
            var problems = new List<string>();
            problems.AddRange(common.Except(expectedCommon).Select(d => $"missing in defines.linux.rsp: {d}"));
            problems.AddRange(expectedCommon.Except(common).Select(d => $"extra in defines.linux.rsp: {d}"));
            problems.AddRange(arm.Except(expectedArm).Select(d => $"missing in defines.linux-arm64.rsp: {d}"));
            problems.AddRange(expectedArm.Except(arm).Select(d => $"extra in defines.linux-arm64.rsp: {d}"));
            if (problems.Count > 0)
            {
                foreach (var p in problems) Log.Error(p);
                throw new Exception("The defines differ from the pinned Skia build");
            }
            Log.Information("Defines match {Tag} ({Count} common, {Arm} arm64-only)", lockFile.Tag, common.Count, arm.Count);
        });
}
