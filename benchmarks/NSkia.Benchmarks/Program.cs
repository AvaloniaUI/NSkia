using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using NSkia;

// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --filter '*'
// The ZeroAlloc category is the CI gate (./build.sh BenchmarkGate).
BenchmarkSwitcher.FromAssembly(typeof(CallOverhead).Assembly).Run(args, DefaultConfig.Instance.WithOptions(ConfigOptions.JoinSummary));

static unsafe partial class Raw
{
    [LibraryImport("nskia", EntryPoint = "nskia_bench_noop")]
    public static partial void Noop(nint p);

    [LibraryImport("nskia", EntryPoint = "nskia_bench_noop")]
    [SuppressGCTransition]
    public static partial void NoopFast(nint p);

    // The same thunk as NSkia's SkPaint.AntiAlias setter, without [SuppressGCTransition].
    [LibraryImport("nskia", EntryPoint = "nskia_SkPaint_setAntiAlias")]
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

/// <summary>Hot drawing paths, compared with SkiaSharp. The NSkia methods are in the ZeroAlloc gate.</summary>
[MemoryDiagnoser]
public class Drawing
{
    SkSurface _surface = null!;
    SkPaint _paint = null!;
    SkPathBuilder _builder = null!;
    SkPath _path = null!;
    SkiaSharp.SKSurface _skSurface = null!;
    SkiaSharp.SKPaint _skPaint = null!;
    SkiaSharp.SKPath _skPath = null!;

    [GlobalSetup]
    public void Setup()
    {
        _surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(512, 512))!;
        _paint = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(200, 30, 30) };
        _builder = new SkPathBuilder();
        _path = new SkPath();
        _skSurface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(512, 512));
        _skPaint = new SkiaSharp.SKPaint { IsAntialias = true, Color = new SkiaSharp.SKColor(200, 30, 30) };
        _skPath = new SkiaSharp.SKPath();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _surface.Dispose();
        _paint.Dispose();
        _builder.Dispose();
        _path.Dispose();
        _skSurface.Dispose();
        _skPaint.Dispose();
        _skPath.Dispose();
    }

    [Benchmark]
    [BenchmarkCategory("ZeroAlloc")]
    public void NSkia_DrawRect1000()
    {
        var canvas = _surface.Canvas;
        var r = new SkRect { Left = 1, Top = 1, Right = 9, Bottom = 9 };
        for (var i = 0; i < 1000; i++) canvas.DrawRect(r, _paint);
    }

    [Benchmark]
    public void SkiaSharp_DrawRect1000()
    {
        var canvas = _skSurface.Canvas;
        var r = new SkiaSharp.SKRect(1, 1, 9, 9);
        for (var i = 0; i < 1000; i++) canvas.DrawRect(r, _skPaint);
    }

    [Benchmark]
    [BenchmarkCategory("ZeroAlloc")]
    public void NSkia_BuildPath()
    {
        for (var i = 0; i < 100; i++) _builder.LineTo(i, i * 2).QuadTo(i, 0, i + 1, i);
        _builder.DetachInto(_path);
    }

    [Benchmark]
    public void SkiaSharp_BuildPath()
    {
        _skPath.Reset();
#pragma warning disable CS0618
        for (var i = 0; i < 100; i++)
        {
            _skPath.LineTo(i, i * 2);
            _skPath.QuadTo(i, 0, i + 1, i);
        }
#pragma warning restore CS0618
    }

    [Benchmark]
    [BenchmarkCategory("ZeroAlloc")]
    public void NSkia_PaintSetters()
    {
        for (var i = 0; i < 100; i++)
        {
            _paint.Color = new SkColor((uint)i | 0xFF000000);
            _paint.StrokeWidth = i;
            _paint.AntiAlias = (i & 1) == 0;
        }
    }

    [Benchmark]
    public void SkiaSharp_PaintSetters()
    {
        for (var i = 0; i < 100; i++)
        {
            _skPaint.Color = new SkiaSharp.SKColor((uint)i | 0xFF000000);
            _skPaint.StrokeWidth = i;
            _skPaint.IsAntialias = (i & 1) == 0;
        }
    }
}

/// <summary>Zero-allocation paths (mirrors tests/NSkia.Tests/AllocationTests.cs).</summary>
[MemoryDiagnoser]
[BenchmarkCategory("ZeroAlloc")]
public class ZeroAlloc
{
    SkSurface _surface = null!;
    SkSurface _target = null!;
    SkShader _shader = null!;
    SkImageFilter _blur = null!;
    SkTextBlob _blob = null!;
    SkFont _font = null!;
    SkImage _image = null!;
    SkColor[] _colors = [SkColor.FromRgb(255, 0, 0), SkColor.FromRgb(0, 0, 255)];
    SkImageInfo _info;

    [GlobalSetup]
    public void Setup()
    {
        _info = SkImageInfo.MakeN32Premul(64, 64, SkColorSpace.SRGB);
        _surface = SkSurfaces.Raster(_info)!;
        _target = SkSurface.CreateEmpty();
        _shader = new SkShader();
        _blur = new SkImageFilter();
        _blob = new SkTextBlob();
        _font = new SkFont(SkTypeface.Default, 14);
        _image = _surface.MakeImageSnapshot()!;
    }

    [Benchmark]
    public void SurfaceCanvasAndDraw()
    {
        var canvas = _surface.Canvas;
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        canvas.DrawImage(_image, 0, 0);
    }

    [Benchmark]
    public void MirrorStructsAndInterning()
    {
        SkSurfaces.RasterInto(_target, _info);
        _ = _image.ImageInfo;
        _surface.PeekPixels(out _);
        _ = SkColorSpace.MakeSRGB();
    }

    [Benchmark]
    public void IntoMethods()
    {
        SkShaders.LinearGradientInto(_shader, new SkPoint(), new SkPoint { X = 10 }, _colors, [], SkTileMode.Clamp);
        SkImageFilters.BlurInto(_blur, 2, 2, null);
        SkTextBlob.MakeFromStringInto(_blob, "hello", _font);
    }
}
