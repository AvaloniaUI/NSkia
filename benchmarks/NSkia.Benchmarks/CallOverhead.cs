using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using Avalonia.NSkia;

namespace Avalonia.NSkia.Benchmarks;

static unsafe partial class Raw
{
    [LibraryImport("libnskia", EntryPoint = "nskia_bench_noop")]
    public static partial void Noop(nint p);

    [LibraryImport("libnskia", EntryPoint = "nskia_bench_noop")]
    [SuppressGCTransition]
    public static partial void NoopFast(nint p);

    // The same thunk as NSkia's SkPaint.AntiAlias setter, without [SuppressGCTransition].
    [LibraryImport("libnskia", EntryPoint = "nskia_SkPaint_setAntiAlias")]
    public static partial void SetAntiAliasSlow(nint paint, byte aa);
}

/// <summary>Cost of a thunk call, with and without [SuppressGCTransition], against an empty export.</summary>
[MemoryDiagnoser]
public class CallOverhead
{
    SkPaint _paint = null!;
    nint _handle;

    [GlobalSetup]
    public void Setup()
    {
        _paint = new SkPaint();
        _handle = _paint.Handle;
    }

    [GlobalCleanup]
    public void Cleanup() => _paint.Dispose();

    [Benchmark(Baseline = true)]
    public void EmptyExport() => Raw.Noop(_handle);

    [Benchmark]
    public void EmptyExportSuppressGCTransition() => Raw.NoopFast(_handle);

    [Benchmark]
    public void PaintSetAntiAliasSuppressGCTransition() => _paint.AntiAlias = true;

    [Benchmark]
    public void PaintSetAntiAliasWithTransition() => Raw.SetAntiAliasSlow(_handle, 1);

    [Benchmark]
    public SkColor PaintGetColor() => _paint.Color;
}
