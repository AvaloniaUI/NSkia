using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Nuke.Common;
using Nuke.Common.IO;
using Nuke.Common.Tools.DotNet;
using NSkia.Tooling;
using Serilog;
using static Nuke.Common.Tools.DotNet.DotNetTasks;

/// <summary>Packaging and Skia version bumps.</summary>
partial class Build
{
    [Parameter("Skia release tag for BumpSkia, for example m159-0123456789")]
    readonly string Tag;

    [Parameter("Pack even if a native library is missing (local experiments)")]
    readonly bool AllowMissingNatives;

    AbsolutePath PackagesDirectory => ArtifactsDirectory / "packages";

    Target Pack => _ => _
        .Description("Build NSkia and NSkia.NativeAssets.Linux (linux-x64 and linux-arm64) into artifacts/packages")
        .Executes(() =>
        {
            foreach (var rid in new[] { "linux-x64", "linux-arm64" })
            {
                if (NativeOut(rid).FileExists()) CheckNative(rid);
                else if (!AllowMissingNatives) throw new Exception($"{NativeOut(rid)} is missing: run ./build.sh Native --rid {rid}");
                else Log.Warning("Packing without {Rid}", rid);
            }
            PackagesDirectory.CreateOrCleanDirectory();
            var version = SkiaFetcher.ReadLock(RootDirectory).Version;
            var cached = (AbsolutePath)Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) / ".nuget" / "packages" / "nskia.nativeassets.linux" / version;
            cached.DeleteDirectory();
            // The native package first; NSkia then references it as a package so the nuspec gets the dependency.
            foreach (var project in new[] { "NSkia.NativeAssets.Linux", "NSkia" })
                DotNetPack(s => s
                    .SetProject(RootDirectory / "src" / project / $"{project}.csproj")
                    .SetConfiguration(Configuration.Release)
                    .SetOutputDirectory(PackagesDirectory)
                    .SetProperty("ContinuousIntegrationBuild", "true")
                    .SetProperty("Deterministic", "true")
                    .SetProperty("NSkiaPack", "true")
                    .SetProperty("NSkiaSkipGenerate", "true")
                    .SetProperty("RestoreAdditionalProjectSources", PackagesDirectory)
                    .SetProperty("RestoreNoCache", "true"));
            foreach (var p in PackagesDirectory.GlobFiles("*.nupkg"))
                Log.Information("Packed {Package}", p.Name);
        });

    [Parameter("GitHub repository of the Skia releases for BumpSkia (default: the one in skia.lock.json)")]
    readonly string SkiaReleases;

    Target BumpSkia => _ => _
        .Description("Pin another skia-builder release (--tag): update skia.lock.json and the defines, regenerate, print the coverage diff")
        .Requires(() => Tag)
        .Executes(async () =>
        {
            var lockPath = RootDirectory / "bindings" / "skia.lock.json";
            var lockJson = JsonNode.Parse(File.ReadAllText(lockPath))!.AsObject();
            var repo = SkiaReleases ?? lockJson["repository"]!.GetValue<string>();
            var oldMilestone = lockJson["milestone"]!.GetValue<int>();
            var oldVersion = Version.Parse(lockJson["version"]!.GetValue<string>());

            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NSkia-build");
            var manifest = JsonNode.Parse(await http.GetStringAsync($"https://github.com/{repo}/releases/download/{Tag}/manifest.json"))!;
            var milestone = manifest["milestone"]!.GetValue<int>();
            var assets = new JsonObject();
            foreach (var rid in Rids)
            {
                var asset = manifest["assets"]![rid] ?? throw new Exception($"Release {Tag} has no {rid} archive");
                assets[rid] = new JsonObject
                {
                    ["name"] = asset["name"]!.GetValue<string>(),
                    ["size"] = asset["size"]!.GetValue<long>(),
                    ["sha256"] = asset["sha256"]!.GetValue<string>(),
                };
            }
            var version = milestone == oldMilestone ? new Version(milestone, oldVersion.Minor + 1, 0) : new Version(milestone, 0, 0);
            var pinned = new JsonObject
            {
                ["repository"] = repo,
                ["tag"] = Tag,
                ["skia"] = manifest["repository"]!.GetValue<string>(),
                ["sha"] = manifest["sha"]!.GetValue<string>(),
                ["milestone"] = milestone,
                ["version"] = version.ToString(3),
                ["assets"] = assets,
            };
            File.WriteAllText(lockPath, pinned.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Log.Information("Pinned {Repo} {Tag} as NSkia {Version}", repo, Tag, version.ToString(3));

            await WriteDefinesAsync();
            var baseline = File.ReadAllText(RootDirectory / "bindings" / "coverage-baseline.json");
            try
            {
                RunGenerator(false);
            }
            finally
            {
                var coverage = JsonNode.Parse(File.ReadAllText(ArtifactsDirectory / "coverage" / "coverage.json"))!["modules"]!.AsObject();
                var before = JsonNode.Parse(baseline)!.AsObject();
                foreach (var (module, node) in coverage)
                {
                    var now = node!["bound"]!.GetValue<int>() + node["manual"]!.GetValue<int>();
                    var was = before[module]?.GetValue<int>() ?? 0;
                    Log.Information("{Module,-10} {Was,5} -> {Now,5} ({Delta:+0;-0;0})", module, was, now, now - was);
                }
            }
        });
}
