using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Avalonia.NSkia.Benchmarks;

/// <summary>
/// A stopwatch run of the scenarios: about half a second per library after a warm-up. For a quick look while
/// working on a scenario; <see cref="Compare"/> gives the numbers to report.
/// </summary>
public static class Quick
{
    public static int Run(string? pattern)
    {
        var filter = pattern == null ? null : new Regex(pattern, RegexOptions.IgnoreCase);
        Console.WriteLine($"{"Scenario",-24} {"SkiaSharp",14} {"NSkia",14} {"Ratio",8}");
        foreach (var scenario in Scenarios.All.Where(s => filter?.IsMatch(s.Name) ?? true))
        {
            double skiaSharp, nskia;
            using (var w = new SkiaSharpWorkload())
            {
                scenario.SkiaSharp(w);
                skiaSharp = Time(w.Run);
            }
            using (var w = new NSkiaWorkload())
            {
                scenario.NSkia(w);
                nskia = Time(w.Run);
            }
            Console.WriteLine($"{scenario.Name,-24} {Format(skiaSharp),14} {Format(nskia),14} {nskia / skiaSharp,8:F2}");
        }
        return 0;
    }

    /// <summary>Runs one side of a scenario for <paramref name="seconds"/>, for a profiler (perf record -- ... --profile).</summary>
    public static int Profile(string name, string library, double seconds)
    {
        var scenario = Scenarios.All.FirstOrDefault(s => s.Name == name) ?? throw new ArgumentException($"No scenario {name}");
        using Workload w = library.ToLowerInvariant() switch
        {
            "nskia" => new NSkiaWorkload(),
            "skiasharp" => new SkiaSharpWorkload(),
            _ => throw new ArgumentException("The library is nskia or skiasharp"),
        };
        if (w is NSkiaWorkload n) scenario.NSkia(n);
        else scenario.SkiaSharp((SkiaSharpWorkload)w);
        var watch = Stopwatch.StartNew();
        var count = 0;
        while (watch.Elapsed.TotalSeconds < seconds) { w.Run(); count++; }
        Console.WriteLine($"{name} {library}: {count} runs, {Format(watch.Elapsed.TotalNanoseconds / count)} each");
        return 0;
    }

    static double Time(Action run)
    {
        var watch = Stopwatch.StartNew();
        var n = 0;
        while (watch.ElapsedMilliseconds < 200) { run(); n++; }
        var best = double.MaxValue;
        for (var round = 0; round < 5; round++)
        {
            watch.Restart();
            for (var i = 0; i < n; i++) run();
            best = Math.Min(best, watch.Elapsed.TotalNanoseconds / n);
        }
        return best;
    }

    static string Format(double ns) => ns switch
    {
        >= 1_000_000 => $"{ns / 1_000_000:F2} ms",
        >= 1_000 => $"{ns / 1_000:F2} us",
        _ => $"{ns:F1} ns",
    };
}
