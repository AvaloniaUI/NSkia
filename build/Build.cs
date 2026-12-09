using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nuke.Common;
using Nuke.Common.IO;
using Nuke.Common.Tools.DotNet;
using NSkia.Tooling;
using Serilog;
using static Nuke.Common.Tools.DotNet.DotNetTasks;

/// <summary>
/// NSkia build.
///   ./build.sh GenerateBindings            run NSkia.Generator (C++ thunks, C#, coverage report)
///   ./build.sh Native [--rid <target>]     build the native library of a target, then check it
///   ./build.sh Test | TestHeadless         unit, raster and GPU tests
///   ./build.sh Pack                        Avalonia.NSkia, Avalonia.NSkia.Native and the Avalonia.NSkia.Native.<target> packages
/// </summary>
partial class Build : NukeBuild
{
    public static int Main() => Execute<Build>(x => x.Compile);

    [Parameter("Configuration to build - Default is 'Debug' (local) or 'Release' (server)")]
    readonly Configuration Configuration = IsLocalBuild ? Configuration.Debug : Configuration.Release;

    [Parameter("Native target: linux-*, android-*, browser-wasm-emscripten-*, win-*, osx-*, ios, tvos or maccatalyst (default: host)")]
    readonly string Rid;

    [Parameter("Skia configuration: Release (the pinned archive, default) or Debug (a BuildSkiaLocal build, with --skia-dir)")]
    readonly string SkiaConfig = "Release";

    [Parameter("Accept a lower binding coverage and rewrite bindings/coverage-baseline.json")]
    readonly bool UpdateBaseline;

    string HostOrRid => Rid ?? SkiaFetcher.HostRid();

    AbsolutePath ArtifactsDirectory => RootDirectory / "artifacts";
    AbsolutePath Solution => RootDirectory / "NSkia.slnx";

    void LogInfo(string s) => Log.Information(s);

    Target DownloadSkia => _ => _
        .Description("Download and verify the pinned Skia archive into external/skia/<tag>/<rid>/")
        .Executes(async () =>
        {
            var dir = await SkiaFetcher.EnsureSkiaAsync(RootDirectory, HostOrRid, LogInfo);
            Log.Information("Skia {Rid} is in {Dir}", HostOrRid, dir);
        });

    Target PrepareSysroot => _ => _
        .Description("Extract the gcc-11 / clang-18 header sysroot that the generator parses with")
        .OnlyWhenStatic(() => OperatingSystem.IsLinux())
        .Executes(() => SkiaFetcher.EnsureSysroot(RootDirectory, "linux-x64", LogInfo));

    Target GenerateBindings => _ => _
        .Description("Run NSkia.Generator on Linux: native/generated, src/NSkia/Generated, artifacts/coverage")
        .OnlyWhenStatic(() => OperatingSystem.IsLinux())
        .DependsOn(PrepareSysroot)
        .Executes(async () =>
        {
            if (SkiaDir == null) await SkiaFetcher.EnsureSkiaAsync(RootDirectory, "linux-x64", LogInfo);
            RunGenerator(UpdateBaseline);
        });

    void RunGenerator(bool updateBaseline)
    {
        var args = new List<string> { "run", "--project", RootDirectory / "src" / "NSkia.Generator" / "NSkia.Generator.csproj", "-c", "Release", "--", "--root", RootDirectory };
        if (updateBaseline) args.Add("--update-baseline");
        if (SkiaDir != null)
        {
            args.Add("--skia-dir");
            args.Add(SkiaDir);
        }
        SkiaFetcher.Run("dotnet", args, LogInfo);
    }

    Target Restore => _ => _
        .Executes(() => DotNetRestore(s => s.SetProjectFile(Solution)));

    Target Compile => _ => _
        .DependsOn(Restore)
        .Executes(() => DotNetBuild(s => s
            .SetProjectFile(Solution)
            .SetConfiguration(Configuration)
            .EnableNoRestore()));

    Target Test => _ => _
        .Description("Unit, raster golden, lifetime, allocation and layout tests")
        .DependsOn(Compile)
        .Executes(() => DotNetTest(s => s
            .SetProjectFile(RootDirectory / "tests" / "NSkia.Tests" / "NSkia.Tests.csproj")
            .SetConfiguration(Configuration)
            .EnableNoBuild()));

    Target TestHeadless => _ => _
        .Description("GPU golden tests under Mesa llvmpipe (GL) and lavapipe (Vulkan), as CI runs them")
        .DependsOn(Compile)
        .Executes(() => SkiaFetcher.Run("bash", [RootDirectory / "test-headless.sh"], LogInfo));

    Target AotSmoke => _ => _
        .Description("Publish samples/Raster with NativeAOT (warnings are errors) and run it")
        .Executes(() =>
        {
            var output = ArtifactsDirectory / "aot" / HostOrRid;
            output.CreateOrCleanDirectory();
            SkiaFetcher.Run("dotnet", ["publish", RootDirectory / "samples" / "Raster", "-c", "Release", "-r", HostOrRid,
                "-p:NSkiaSkipGenerate=true", "-p:TreatWarningsAsErrors=true", "-o", output], LogInfo);
            SkiaFetcher.Run(output / "Raster", [output / "aot.png"], LogInfo);
            if (!(output / "aot.png").FileExists()) throw new Exception("The NativeAOT sample wrote no image");
        });

    Target BenchmarkGate => _ => _
        .Description("Run the ZeroAlloc benchmarks (short job) and fail if any allocates")
        .Executes(() =>
        {
            var project = RootDirectory / "benchmarks" / "NSkia.Benchmarks";
            var artifacts = ArtifactsDirectory / "benchmarks";
            artifacts.CreateOrCleanDirectory();
            SkiaFetcher.Run("dotnet", ["run", "-c", "Release", "--project", project, "--", "--anyCategories", "ZeroAlloc",
                "--job", "short", "--exporters", "json", "--artifacts", artifacts], LogInfo);
            var failures = new List<string>();
            foreach (var file in artifacts.GlobFiles("**/*-report-full-compressed.json"))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                foreach (var b in doc.RootElement.GetProperty("Benchmarks").EnumerateArray())
                {
                    var bytes = b.GetProperty("Memory").GetProperty("BytesAllocatedPerOperation").GetInt64();
                    var name = b.GetProperty("FullName").GetString();
                    Log.Information("{Name}: {Bytes} B/op", name, bytes);
                    if (bytes > 0) failures.Add($"{name} allocates {bytes} B/op");
                }
            }
            if (failures.Count > 0) throw new Exception(string.Join(Environment.NewLine, failures));
        });

    Target Clean => _ => _
        .Executes(() =>
        {
            (RootDirectory / "native" / "obj").DeleteDirectory();
            ArtifactsDirectory.DeleteDirectory();
        });
}
