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

/// <summary>Packaging and Skia version bumps (spec sections 1 and 10).</summary>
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

    Target BumpSkia => _ => _
        .Description("Pin another Skia release (--tag): update skia.lock.json, regenerate, rebuild, print the coverage diff")
        .Requires(() => Tag)
        .Executes(async () =>
        {
            var lockPath = RootDirectory / "bindings" / "skia.lock.json";
            var lockJson = JsonNode.Parse(File.ReadAllText(lockPath))!.AsObject();
            var repo = lockJson["repository"]!.GetValue<string>();
            var oldTag = lockJson["tag"]!.GetValue<string>();
            var milestone = int.Parse(Tag.Split('-')[0].TrimStart('m'));
            var oldMilestone = lockJson["milestone"]!.GetValue<int>();
            var oldVersion = Version.Parse(lockJson["version"]!.GetValue<string>());

            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NSkia-build");
            var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            if (!string.IsNullOrEmpty(token)) http.DefaultRequestHeaders.Authorization = new("Bearer", token);

            // Stop if the Linux build arguments changed between the tags (risk table, spec section 15).
            var oldScript = await http.GetStringAsync($"https://raw.githubusercontent.com/{repo}/{oldTag}/tools/skia_release/build.py");
            var newScript = await http.GetStringAsync($"https://raw.githubusercontent.com/{repo}/{Tag}/tools/skia_release/build.py");
            if (LinuxSection(oldScript) != LinuxSection(newScript))
                throw new Exception("The Linux arguments of tools/skia_release/build.py changed; review them, update defines and LinuxGnArgs, then retry");

            var release = JsonNode.Parse(await http.GetStringAsync($"https://api.github.com/repos/{repo}/releases/tags/{Tag}"))!;
            var assets = new JsonObject();
            foreach (var (rid, arch) in new[] { ("linux-x64", "x64"), ("linux-arm64", "arm64") })
                foreach (var config in new[] { "Release", "Debug" })
                {
                    var name = $"Skia-{Tag}-linux-{config}-{arch}.zip";
                    var asset = release["assets"]!.AsArray().FirstOrDefault(a => a!["name"]!.GetValue<string>() == name)
                        ?? throw new Exception($"Release {Tag} has no asset {name}");
                    var digest = asset["digest"]?.GetValue<string>()?.Replace("sha256:", "") ?? throw new Exception($"{name} has no digest");
                    assets[$"{rid}-{config}"] = new JsonObject { ["name"] = name, ["size"] = asset["size"]!.GetValue<long>(), ["sha256"] = digest };
                }
            var version = milestone == oldMilestone ? new Version(milestone, oldVersion.Minor + 1, 0) : new Version(milestone, 0, 0);
            lockJson["tag"] = Tag;
            lockJson["milestone"] = milestone;
            lockJson["version"] = version.ToString(3);
            lockJson["assets"] = assets;
            File.WriteAllText(lockPath, lockJson.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Log.Information("Pinned {Tag} as NSkia {Version}", Tag, version.ToString(3));

            var baseline = File.ReadAllText(RootDirectory / "bindings" / "coverage-baseline.json");
            await SkiaFetcher.EnsureSkiaAsync(RootDirectory, "linux-x64", "Release", LogInfo);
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

    static string LinuxSection(string script)
    {
        var start = script.IndexOf("elif target == 'linux':", StringComparison.Ordinal);
        var end = script.IndexOf("elif target == 'windows':", start + 1, StringComparison.Ordinal);
        return start < 0 || end < 0 ? script : script.Substring(start, end - start);
    }
}
