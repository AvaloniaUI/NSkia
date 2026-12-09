using BenchmarkDotNet.Attributes;

namespace Avalonia.NSkia.Benchmarks;

/// <summary>Every scenario in <see cref="Scenarios"/>, run with SkiaSharp (the baseline) and with NSkia.</summary>
[MemoryDiagnoser]
public class Compare
{
    NSkiaWorkload? _nskia;
    SkiaSharpWorkload? _skiaSharp;

    public static IEnumerable<Scenario> All => Scenarios.All;

    [ParamsSource(nameof(All))]
    public Scenario Scenario { get; set; } = null!;

    [GlobalSetup(Target = nameof(RunNSkia))]
    public void SetupNSkia()
    {
        _nskia = new NSkiaWorkload();
        Scenario.NSkia(_nskia);
    }

    [GlobalSetup(Target = nameof(RunSkiaSharp))]
    public void SetupSkiaSharp()
    {
        _skiaSharp = new SkiaSharpWorkload();
        Scenario.SkiaSharp(_skiaSharp);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _nskia?.Dispose();
        _skiaSharp?.Dispose();
        _nskia = null;
        _skiaSharp = null;
    }

    [Benchmark(Baseline = true, Description = "SkiaSharp")]
    public void RunSkiaSharp() => _skiaSharp!.Run();

    [Benchmark(Description = "NSkia")]
    public void RunNSkia() => _nskia!.Run();
}
