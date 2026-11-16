using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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


    static readonly string[] AllowedNeeded =
    [
        "libc.so.6", "libm.so.6", "libpthread.so.0", "libdl.so.2", "libfontconfig.so.1",
        "ld-linux-x86-64.so.2", "ld-linux-aarch64.so.1",
    ];

    static readonly Version MaxGlibc = new(2, 31);

    AbsolutePath NativeOut(string rid) => RootDirectory / "native" / "out" / rid / "libnskia.so";

    Target Native => _ => _
        .Description("Build the native library of --rid (default: the host) from native/generated, then check it")
        .DependsOn(GenerateBindings)
        .Executes(async () =>
        {
            var rid = HostOrRid;
            if (!rid.StartsWith("linux-"))
            {
                await BuildNativeTarget(rid);
                return;
            }
            string skia;
            string libDir = null;
            if (SkiaDir != null)
            {
                skia = SkiaDir;
                var outs = Directory.GetDirectories(SkiaDir / "out").Where(d => d.Contains($"linux-{(rid == "linux-arm64" ? "arm64" : "x64")}")).ToList();
                libDir = outs.FirstOrDefault() ?? throw new Exception($"No out/*-linux-* directory in {SkiaDir}; run BuildSkiaLocal first");
            }
            else if (SkiaConfig == "Debug")
                throw new Exception("A Debug Skia comes from ./build.sh BuildSkiaLocal --skia-config Debug; pass its checkout with --skia-dir");
            else
                skia = await SkiaFetcher.EnsureSkiaAsync(RootDirectory, rid, LogInfo);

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
                SkiaFetcher.EnsureImage(RootDirectory, rid, LogInfo);
                var args = new List<string> { "run", "--rm", "--platform", SkiaFetcher.DockerPlatform(rid), "-u", $"{Id("-u")}:{Id("-g")}", "-v", $"{RootDirectory}:/src", "-w", "/src" };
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
                args.Add(SkiaFetcher.NativeImage(rid));
                args.AddRange(["native/build-native.sh", rid, skiaInContainer]);
                args.AddRange(cmakeArgs);
                SkiaFetcher.Run("docker", args, LogInfo);
            }
            CopyLicenses(skia, NativeOutDir(rid));
            CheckNative(rid);
        });

    Target NativeChecks => _ => _
        .Description("Check the exports and dependencies of the native library of --rid (Linux: also the glibc baseline)")
        .Executes(() => CheckNativeTarget(HostOrRid));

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

    static List<string> Capture(string file, params string[] args) => CaptureIn(null, file, args);

    static List<string> CaptureIn(string workingDirectory, string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true };
        if (workingDirectory != null) psi.WorkingDirectory = workingDirectory;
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

    /// <summary>The gn arguments of a skia-builder Linux release (scripts/build.py), Release or Debug.</summary>
    static List<string> LinuxGnArgs(string rid, bool debug, string cc = "clang-20", string cxx = "clang++-20")
    {
        var arm = rid == "linux-arm64";
        var args = new List<string> { debug ? "is_debug=true" : "is_official_build=true" };
        args.AddRange(
        [
            $"target_os=\"linux\"", $"target_cpu=\"{(arm ? "arm64" : "x64")}\"", $"cc=\"{cc}\"", $"cxx=\"{cxx}\"",
            "skia_enable_tools=false", "skia_use_partition_alloc=false",
            "skia_enable_ganesh=true", "skia_enable_graphite=true", "skia_use_dawn=false", "skia_use_vulkan=true",
            "skia_enable_pdf=true", "skia_enable_skottie=true", "skia_enable_svg=true",
            "skia_use_icu=true", "skia_use_harfbuzz=true", "skia_pdf_subset_harfbuzz=true",
            "skia_use_system_expat=false", "skia_use_system_freetype2=false", "skia_use_system_harfbuzz=false",
            "skia_use_system_icu=false", "skia_use_system_libjpeg_turbo=false", "skia_use_system_libpng=false",
            "skia_use_system_libwebp=false", "skia_use_system_zlib=false",
            "extra_cflags_cc=[\"-fno-exceptions\",\"-fno-rtti\"]",
        ]);
        if (arm)
            args.AddRange(["skia_gl_standard=\"gles\"", "skia_use_egl=true",
                "extra_cflags=[\"-ffunction-sections\",\"-fdata-sections\",\"-mno-outline-atomics\"]"]);
        else
            args.Add("extra_cflags=[\"-ffunction-sections\",\"-fdata-sections\"]");
        return args;
    }

    /// <summary>The third-party checkouts that a build with LinuxGnArgs needs (as skia-builder's fetch-skia.py).</summary>
    static readonly string[] LocalBuildDeps =
    [
        "buildtools", "brotli", "delaunator-cpp", "dng_sdk", "expat", "freetype", "harfbuzz", "highway", "icu",
        "libjpeg-turbo", "libpng", "libwebp", "perfetto", "piex", "vulkanmemoryallocator", "vulkan-headers",
        "vulkan-utility-libraries", "wuffs", "zlib",
    ];

    Target BuildSkiaLocal => _ => _
        .Description("Build a Skia checkout (--skia-dir) with the arguments of the pinned release (--skia-config Debug for a debug build), plus --gn-args")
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

            var args = NoDocker ? LinuxGnArgs(rid, SkiaConfig == "Debug", "clang", "clang++") : LinuxGnArgs(rid, SkiaConfig == "Debug");
            if (!string.IsNullOrWhiteSpace(GnArgs)) args.Add(GnArgs);
            var script = $"bin/gn gen {outDir} --args='{string.Join(" ", args)}' && ninja -C {outDir} skia modules";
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

    // ------------------------------------------------------------------ defines

    /// <summary>Defines NSkia adds to the archive's: Skia's bundled Vulkan headers (include/third_party/vulkan).</summary>
    static readonly string[] NSkiaDefines = ["-DSK_USE_INTERNAL_VULKAN_HEADERS"];

    static readonly string[] Rids = ["linux-x64", "linux-arm64"];

    /// <summary>
    /// The contents of bindings/defines.*.rsp from the archives' defines.txt: defines.linux.rsp holds the defines of
    /// every RID plus NSkiaDefines, defines.&lt;rid&gt;.rsp those of one RID only.
    /// </summary>
    async Task<Dictionary<string, List<string>>> ExpectedDefinesAsync()
    {
        var perRid = new Dictionary<string, HashSet<string>>();
        foreach (var rid in Rids)
        {
            var dir = await SkiaFetcher.EnsureSkiaAsync(RootDirectory, rid, LogInfo);
            perRid[rid] = File.ReadAllLines(Path.Combine(SkiaFetcher.LibDir(dir, rid), "defines.txt")).Where(l => l.Trim().Length > 0).ToHashSet();
        }
        var common = perRid.Values.Aggregate((a, b) => a.Intersect(b).ToHashSet());
        var files = new Dictionary<string, List<string>>
        {
            ["defines.linux.rsp"] = common.Concat(NSkiaDefines).Distinct().OrderBy(d => d, StringComparer.Ordinal).ToList(),
        };
        foreach (var (rid, set) in perRid)
            files[$"defines.{rid}.rsp"] = set.Except(common).OrderBy(d => d, StringComparer.Ordinal).ToList();
        return files;
    }

    async Task WriteDefinesAsync()
    {
        foreach (var (file, defines) in await ExpectedDefinesAsync())
        {
            var path = RootDirectory / "bindings" / file;
            if (defines.Count == 0) path.DeleteFile();
            else File.WriteAllLines(path, defines);
        }
    }

    Target VerifyDefines => _ => _
        .Description("Compare bindings/defines.*.rsp with the defines.txt of the pinned archives")
        .Executes(async () =>
        {
            var problems = new List<string>();
            foreach (var (file, expected) in await ExpectedDefinesAsync())
            {
                var path = RootDirectory / "bindings" / file;
                var actual = path.FileExists() ? File.ReadAllLines(path).Where(l => l.Trim().Length > 0).ToHashSet() : [];
                problems.AddRange(expected.Except(actual).Select(d => $"missing in {file}: {d}"));
                problems.AddRange(actual.Except(expected).Select(d => $"extra in {file}: {d}"));
            }
            if (problems.Count > 0)
            {
                foreach (var p in problems) Log.Error(p);
                throw new Exception("The defines differ from the pinned Skia archives; run ./build.sh BumpSkia --tag <tag> to rewrite them");
            }
            Log.Information("Defines match {Tag}", SkiaFetcher.ReadLock(RootDirectory).Tag);
        });
}
