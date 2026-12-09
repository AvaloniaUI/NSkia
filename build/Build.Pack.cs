using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;
using System.Threading.Tasks;
using NuGet.Frameworks;
using NuGet.Packaging;
using NuGet.Packaging.Core;
using NuGet.Packaging.Licenses;
using NuGet.Versioning;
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

    [Parameter("Patch part of the package version: the lock's 158.3.0 is packed as 158.3.<revision> (default 0)")]
    readonly int Revision;

    AbsolutePath PackagesDirectory => ArtifactsDirectory / "packages";

    /// <summary>The native packages (Avalonia.NSkia.Native.&lt;id&gt;), the native targets each one carries, and its description.</summary>
    static readonly (string Id, string[] Targets, string Description)[] NativePackages =
    [
        ("linux-x64", ["linux-x64"], "libnskia.so for linux-x64 (glibc 2.31 or newer, needs libfontconfig.so.1)."),
        ("linux-arm64", ["linux-arm64"], "libnskia.so for linux-arm64 (glibc 2.31 or newer, needs libfontconfig.so.1)."),
        ("win-x64", ["win-x64"], "libnskia.dll for win-x64."),
        ("win-arm64", ["win-arm64"], "libnskia.dll for win-arm64."),
        ("osx-x64", ["osx-x64"], "libnskia.dylib for osx-x64 (macOS 11 or newer)."),
        ("osx-arm64", ["osx-arm64"], "libnskia.dylib for osx-arm64 (macOS 11 or newer)."),
        ("android-arm64", ["android-arm64"], "libnskia.so for android-arm64 (API level 24 or newer)."),
        ("android-x64", ["android-x64"], "libnskia.so for android-x64 (API level 24 or newer)."),
        ("ios", ["ios"], "libnskia.framework for iOS devices and simulators (iOS 15 or newer)."),
        ("tvos", ["tvos"], "libnskia.framework for tvOS devices and simulators (tvOS 15 or newer)."),
        ("maccatalyst", ["maccatalyst"], "libnskia.framework for Mac Catalyst arm64 and x64 (15 or newer)."),
        ("browser-wasm", ["browser-wasm-emscripten-3.1.56", "browser-wasm-emscripten-6.0.3"],
            "Static libraries for browser-wasm on .NET 10 and .NET 11 (needs the wasm-tools workload)."),
    ];

    const string ManagedPackage = "Avalonia.NSkia";
    const string NativeMetaPackage = "Avalonia.NSkia.Native";

    Target Pack => _ => _
        .Description("Build Avalonia.NSkia, Avalonia.NSkia.Native and the Avalonia.NSkia.Native.<target> packages (version <lock major>.<lock minor>.<revision>) from native/out/<target>/ into artifacts/packages")
        .Executes(() =>
        {
            var lockFile = SkiaFetcher.ReadLock(RootDirectory);
            var pinned = NuGetVersion.Parse(lockFile.Version);
            var version = new NuGetVersion(pinned.Major, pinned.Minor, Revision);
            var missing = NativePackages.SelectMany(p => p.Targets)
                .SelectMany(t => NativeFiles(t).Select(f => NativeOutDir(t) / f)).Where(f => !f.FileExists()).ToList();
            if (missing.Count > 0)
            {
                if (!AllowMissingNatives)
                    throw new Exception($"Missing natives (build them with ./build.sh Native --rid <target> on their host): {string.Join(", ", missing)}");
                foreach (var f in missing) Log.Warning("Packing without {File}", f);
            }
            PackagesDirectory.CreateOrCleanDirectory();
            var staging = ArtifactsDirectory / "pack-staging";
            staging.CreateOrCleanDirectory();
            var commit = Capture("git", "-C", RootDirectory, "rev-parse", "HEAD").First().Trim();
            var exact = new VersionRange(version, true, version, true);

            var packed = new List<string>();
            foreach (var (id, targets, description) in NativePackages)
            {
                if (targets.Any(t => NativeFiles(t).Any(f => !(NativeOutDir(t) / f).FileExists()))) continue;
                var packageId = $"{NativeMetaPackage}.{id}";
                var builder = NewPackage(packageId, version, commit, "MIT AND BSD-3-Clause", description);
                foreach (var target in targets)
                    foreach (var (source, path) in NativePackageFiles(target))
                        AddFile(builder, source, path);
                if (id == "browser-wasm")
                    AddFile(builder, RootDirectory / "native" / "packaging" / "NSkia.Native.browser-wasm.targets", $"buildTransitive/{packageId}.targets");
                if (id.StartsWith("android-", StringComparison.Ordinal))
                    AddFile(builder, RootDirectory / "native" / "packaging" / "NSkia.Native.android.targets", $"buildTransitive/{packageId}.targets");
                AddFile(builder, WriteNotices(staging / packageId, targets), "THIRD-PARTY-NOTICES.txt");
                AddReadme(builder, staging / packageId, $"""
                    # {packageId}

                    {description} {ManagedPackage} references it through `{NativeMetaPackage}`.

                    {OriginTable(lockFile, commit)}

                    The library contains Skia (BSD-3-Clause) and its dependencies; see `THIRD-PARTY-NOTICES.txt`.
                    """);
                SavePackage(builder);
                packed.Add(packageId);
            }

            var meta = NewPackage(NativeMetaPackage, version, commit, "MIT", "The NSkia native libraries of every target.");
            meta.DependencyGroups.Add(new PackageDependencyGroup(NuGetFramework.AnyFramework, packed.Select(p => new PackageDependency(p, exact))));
            AddReadme(meta, staging / NativeMetaPackage, $"""
                # {NativeMetaPackage}

                References the NSkia native library of every target: {string.Join(", ", packed.Select(p => $"`{p}`"))}.

                {OriginTable(lockFile, commit)}
                """);
            SavePackage(meta);

            foreach (var package in packed.Append(NativeMetaPackage).Append(ManagedPackage))
                ((AbsolutePath)Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) / ".nuget" / "packages" / package.ToLowerInvariant() / version.ToNormalizedString()).DeleteDirectory();
            DotNetPack(s => s
                .SetProject(RootDirectory / "src" / "NSkia" / "NSkia.csproj")
                .SetConfiguration(Configuration.Release)
                .SetOutputDirectory(PackagesDirectory)
                .SetProperty("ContinuousIntegrationBuild", "true")
                .SetProperty("Deterministic", "true")
                .SetProperty("NSkiaPack", "true")
                .SetProperty("Version", version.ToNormalizedString())
                .SetProperty("NSkiaSkipGenerate", "true")
                .SetProperty("RestoreAdditionalProjectSources", PackagesDirectory)
                .SetProperty("RestoreNoCache", "true"));
            foreach (var p in PackagesDirectory.GlobFiles("*.nupkg"))
                Log.Information("Packed {Package} ({Size:N0} bytes)", p.Name, new FileInfo(p).Length);
        });

    /// <summary>The files of a native target and their paths in its package.</summary>
    IEnumerable<(string Source, string Path)> NativePackageFiles(string target)
    {
        var dir = NativeOutDir(target);
        if (target.StartsWith("browser-wasm-"))
            return Directory.GetFiles(dir, "*.a").Select(f => (f, $"buildTransitive/emscripten-{target["browser-wasm-emscripten-".Length..]}/{Path.GetFileName(f)}"));
        if (target is "ios" or "tvos")
            return new[] { target, target + "simulator" }.SelectMany(slice => Directory.GetFiles(dir / slice, "*", SearchOption.AllDirectories)
                .Select(f => (f, $"runtimes/{slice}/native/{Path.GetRelativePath(dir / slice, f).Replace('\\', '/')}")));
        if (target == "maccatalyst")
            return [(dir / "libnskia.framework.zip", "runtimes/maccatalyst/native/libnskia.framework.zip")];
        return NativeFiles(target).Select(f => ((string)(dir / f), $"runtimes/{target}/native/{f}"));
    }

    /// <summary>
    /// THIRD-PARTY-NOTICES.txt from the licenses/ that the native builds copy from their Skia archives, or from the
    /// archives themselves.
    /// </summary>
    AbsolutePath WriteNotices(AbsolutePath dir, string[] targets)
    {
        var lockFile = SkiaFetcher.ReadLock(RootDirectory);
        var licenses = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var target in targets)
        {
            var root = NativeOutDir(target) / "licenses";
            if (!root.DirectoryExists())
                root = (AbsolutePath)SkiaFetcher.EnsureSkiaAsync(RootDirectory, target, LogInfo).GetAwaiter().GetResult() / "licenses";
            if (!root.DirectoryExists())
            {
                if (!AllowMissingNatives) throw new Exception($"{root} does not exist: the Skia archive of {target} has no license files");
                Log.Warning("No license files for {Target}", target);
                continue;
            }
            foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                licenses[Path.GetRelativePath(root, file).Replace('\\', '/')] = File.ReadAllText(file);
        }
        var sb = new StringBuilder();
        sb.AppendLine($"The native library contains Skia ({lockFile.Skia}@{lockFile.Sha}) and the libraries below, as built by {lockFile.Repository} {lockFile.Tag}.");
        foreach (var (name, text) in licenses)
        {
            sb.AppendLine();
            sb.AppendLine($"===== {name} =====");
            sb.AppendLine(text.Trim());
        }
        dir.CreateDirectory();
        File.WriteAllText(dir / "THIRD-PARTY-NOTICES.txt", sb.ToString());
        return dir / "THIRD-PARTY-NOTICES.txt";
    }

    static string OriginTable(SkiaFetcher.LockFile lockFile, string commit) => $"""
        | | |
        |---|---|
        | Skia | [{lockFile.Skia}@{lockFile.Sha[..10]}](https://github.com/{lockFile.Skia}/commit/{lockFile.Sha}) (milestone {lockFile.Milestone}) |
        | Skia build | [{lockFile.Repository} {lockFile.Tag}](https://github.com/{lockFile.Repository}/releases/tag/{lockFile.Tag}) |
        | NSkia commit | `{commit}` |
        """;

    static PackageBuilder NewPackage(string id, NuGetVersion version, string commit, string license, string description)
    {
        var builder = new PackageBuilder
        {
            Id = id,
            Version = version,
            Description = description,
            Repository = new RepositoryMetadata { Type = "git", Commit = commit },
            LicenseMetadata = new LicenseMetadata(LicenseType.Expression, license, NuGetLicenseExpression.Parse(license), null, LicenseMetadata.EmptyVersion),
        };
        builder.Authors.Add("NSkia");
        builder.Tags.AddRange(["skia", "native"]);
        return builder;
    }

    static void AddFile(PackageBuilder builder, string source, string target) =>
        builder.Files.Add(new PhysicalPackageFile { SourcePath = source, TargetPath = target });

    static void AddReadme(PackageBuilder builder, AbsolutePath dir, string content)
    {
        dir.CreateDirectory();
        File.WriteAllText(dir / "README.md", content);
        AddFile(builder, dir / "README.md", "README.md");
        builder.Readme = "README.md";
    }

    void SavePackage(PackageBuilder builder)
    {
        using var stream = File.Create(PackagesDirectory / $"{builder.Id}.{builder.Version.ToNormalizedString()}.nupkg");
        builder.Save(stream);
    }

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
            foreach (var rid in NativeTargets)
            {
                var asset = manifest["assets"]![rid] ?? throw new Exception($"Release {Tag} has no {rid} archive");
                assets[rid] = new JsonObject
                {
                    ["name"] = asset["name"]!.GetValue<string>(),
                    ["size"] = asset["size"]!.GetValue<long>(),
                    ["sha256"] = asset["sha256"]!.GetValue<string>(),
                };
            }
            // The version changes only when the pinned archives change.
            var oldAssets = lockJson["assets"]!.AsObject();
            var unchanged = lockJson["tag"]!.GetValue<string>() == Tag && oldAssets.All(a => assets[a.Key]?["sha256"]?.GetValue<string>() == a.Value!["sha256"]!.GetValue<string>());
            var version = unchanged ? oldVersion : milestone == oldMilestone ? new Version(milestone, oldVersion.Minor + 1, 0) : new Version(milestone, 0, 0);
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
