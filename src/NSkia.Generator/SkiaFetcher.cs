using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Formats.Tar;

namespace NSkia.Tooling;

/// <summary>
/// Downloads and unpacks the pinned Skia archives listed in bindings/skia.lock.json, and prepares the
/// header sysroot the generator parses with. Shared by NSkia.Generator and the NUKE build.
/// </summary>
public static class SkiaFetcher
{
    public sealed record LockAsset(string Name, long Size, string Sha256);

    /// <summary>A skia-builder release: <paramref name="Sha"/> is the Skia commit, assets are keyed by RID.</summary>
    public sealed record LockFile(string Repository, string Tag, string Skia, string Sha, int Milestone, string Version, Dictionary<string, LockAsset> Assets);

    public static LockFile ReadLock(string root)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "bindings", "skia.lock.json")));
        var r = doc.RootElement;
        var assets = new Dictionary<string, LockAsset>(StringComparer.Ordinal);
        foreach (var a in r.GetProperty("assets").EnumerateObject())
            assets[a.Name] = new LockAsset(a.Value.GetProperty("name").GetString()!, a.Value.GetProperty("size").GetInt64(), a.Value.GetProperty("sha256").GetString()!);
        return new LockFile(r.GetProperty("repository").GetString()!, r.GetProperty("tag").GetString()!,
            r.GetProperty("skia").GetString()!, r.GetProperty("sha").GetString()!,
            r.GetProperty("milestone").GetInt32(), r.GetProperty("version").GetString()!, assets);
    }

    /// <summary>The RID of the machine: linux-*, osx-* or win-*, x64 or arm64.</summary>
    public static string HostRid()
    {
        var os = OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsWindows() ? "win" : "linux";
        var arch = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64";
        return $"{os}-{arch}";
    }

    public static string SkiaDir(string root, LockFile lockFile, string rid) =>
        Path.Combine(root, "external", "skia", lockFile.Tag, rid);

    /// <summary>The directory of the static libraries in an unpacked archive: its only out/ directory.</summary>
    public static string LibDir(string skiaDir, string rid)
    {
        var outs = Directory.GetDirectories(Path.Combine(skiaDir, "out"));
        return outs.Length == 1 ? outs[0] : throw new InvalidDataException($"Expected one directory in {skiaDir}/out for {rid}, found {outs.Length}");
    }

    /// <summary>
    /// Downloads and unpacks the archive for <paramref name="rid"/> unless the unpacked tree came from the archive
    /// that bindings/skia.lock.json names (its stamp holds that archive's SHA-256).
    /// </summary>
    public static async Task<string> EnsureSkiaAsync(string root, string rid, Action<string> log)
    {
        var lockFile = ReadLock(root);
        var dir = SkiaDir(root, lockFile, rid);
        if (!lockFile.Assets.TryGetValue(rid, out var asset))
            throw new InvalidOperationException($"bindings/skia.lock.json has no asset for {rid}");
        var stamp = Path.Combine(dir, ".nskia-unpacked");
        if (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == asset.Sha256) return dir;

        var archive = Path.Combine(root, "external", "skia", lockFile.Tag, asset.Name);
        Directory.CreateDirectory(Path.GetDirectoryName(archive)!);
        if (!File.Exists(archive) || !HashMatches(archive, asset.Sha256))
        {
            var url = $"https://github.com/{lockFile.Repository}/releases/download/{lockFile.Tag}/{asset.Name}";
            log($"Downloading {url} ({asset.Size / (1024 * 1024)} MB)");
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NSkia-build");
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var file = File.Create(archive + ".part");
                await response.Content.CopyToAsync(file);
            }
            File.Move(archive + ".part", archive, overwrite: true);
            if (!HashMatches(archive, asset.Sha256))
                throw new InvalidDataException($"SHA-256 of {asset.Name} does not match bindings/skia.lock.json");
        }
        log($"Unpacking {asset.Name} to {dir}");
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        // The archive holds one top-level directory (skia-<tag>-linux-<arch>); its content becomes dir.
        var staging = dir + ".unpacking";
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        Directory.CreateDirectory(staging);
        await using (var gz = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress))
            await TarFile.ExtractToDirectoryAsync(gz, staging, overwriteFiles: true);
        var top = Directory.GetDirectories(staging);
        if (top.Length != 1) throw new InvalidDataException($"{asset.Name} should hold one top-level directory");
        Directory.Move(top[0], dir);
        Directory.Delete(staging, recursive: true);
        File.WriteAllText(stamp, asset.Sha256);
        return dir;
    }

    public static bool HashMatches(string path, string expected)
    {
        using var stream = File.OpenRead(path);
        var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
        return string.Equals(hash, expected, StringComparison.OrdinalIgnoreCase);
    }

    public static string SysrootDir(string root, string rid) => Path.Combine(root, "external", "sysroot", rid);

    /// <summary>
    /// The parse sysroot holds the gcc-11 libstdc++ and glibc headers of Ubuntu 20.04 and the clang 18 builtin
    /// headers, taken from the native build image (native/docker). libclang 18 cannot parse newer libstdc++ headers.
    /// </summary>
    public static string EnsureSysroot(string root, string rid, Action<string> log)
    {
        var dir = SysrootDir(root, rid);
        if (File.Exists(Path.Combine(dir, ".nskia-sysroot"))) return dir;
        var image = NativeImage(rid);
        EnsureImage(root, rid, log);
        Directory.CreateDirectory(dir);
        log($"Extracting the parse sysroot from {image} to {dir}");
        Run("docker", ["run", "--rm", "--platform", DockerPlatform(rid), "-v", $"{dir}:/out", image, "bash", "-c",
            $"cp -a /usr/include /out/ && mkdir -p /out/clang && cp -a /usr/lib/llvm-18/lib/clang/18/include /out/clang/ && chown -R {Environment.GetEnvironmentVariable("UID") ?? Id("-u")}:{Id("-g")} /out"], log);
        File.WriteAllText(Path.Combine(dir, ".nskia-sysroot"), image);
        return dir;
    }

    public static string NativeImage(string rid) => rid == "linux-arm64" ? "nskia-native:focal-arm64" : "nskia-native:focal";

    public static string DockerPlatform(string rid) => rid == "linux-arm64" ? "linux/arm64" : "linux/amd64";

    public static void EnsureImage(string root, string rid, Action<string> log)
    {
        var image = NativeImage(rid);
        if (TryRun("docker", ["image", "inspect", image])) return;
        log($"Building the native build image {image}");
        Run("docker", ["build", "--platform", DockerPlatform(rid), "-t", image, Path.Combine(root, "native", "docker")], log);
    }

    static string Id(string flag)
    {
        var psi = new ProcessStartInfo("id", flag) { RedirectStandardOutput = true };
        using var p = Process.Start(psi)!;
        var s = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        return s;
    }

    static bool TryRun(string file, string[] args)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    public static void Run(string file, IEnumerable<string> args, Action<string> log) => Run(file, args, log, null, null);

    /// <summary>Runs a tool with extra environment variables and a working directory.</summary>
    public static void Run(string file, IEnumerable<string> args, Action<string> log, IReadOnlyDictionary<string, string>? env, string? workingDirectory)
    {
        var psi = new ProcessStartInfo(file);
        foreach (var a in args) psi.ArgumentList.Add(a);
        if (env != null)
            foreach (var (k, v) in env) psi.Environment[k] = v;
        if (workingDirectory != null) psi.WorkingDirectory = workingDirectory;
        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"Could not start {file}");
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"{file} exited with code {p.ExitCode}");
        _ = log;
    }
}
