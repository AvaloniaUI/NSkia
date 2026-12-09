using BenchmarkDotNet.Attributes;
using Avalonia.NSkia;

namespace Avalonia.NSkia.Benchmarks;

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
    SkPaint _paint = null!;
    SkPathBuilder _builder = null!;
    SkPath _path = null!;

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
        _paint = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(200, 30, 30) };
        _builder = new SkPathBuilder();
        _path = new SkPath();
    }

    [Benchmark]
    public void DrawRect1000()
    {
        var canvas = _surface.Canvas;
        var r = new SkRect { Left = 1, Top = 1, Right = 9, Bottom = 9 };
        for (var i = 0; i < 1000; i++) canvas.DrawRect(r, _paint);
    }

    [Benchmark]
    public void BuildPath()
    {
        for (var i = 0; i < 100; i++) _builder.LineTo(i, i * 2).QuadTo(i, 0, i + 1, i);
        _builder.DetachInto(_path);
    }

    [Benchmark]
    public void PaintSetters()
    {
        for (var i = 0; i < 100; i++)
        {
            _paint.Color = new SkColor((uint)i | 0xFF000000);
            _paint.StrokeWidth = i;
            _paint.AntiAlias = (i & 1) == 0;
        }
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
