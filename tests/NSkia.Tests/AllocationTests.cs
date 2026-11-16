using NSkia.Paragraph;

namespace NSkia.Tests;

/// <summary>
/// Zero managed allocation on warmed-up paths (spec section 7.6): each path runs once to warm up, then in a loop,
/// and <see cref="GC.GetAllocatedBytesForCurrentThread"/> must not change.
/// </summary>
public class AllocationTests
{
    /// <summary>A check that does not allocate (xUnit assertions can box or allocate messages).</summary>
    static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("check failed");
    }

    static void AssertNoAllocations(Action body, int iterations = 200)
    {
        for (var i = 0; i < 20; i++) body();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++) body();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"allocated {allocated} bytes in {iterations} iterations");
    }

    [Fact]
    public void Drawing_with_reused_objects()
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64)) ?? throw new InvalidOperationException();
        using var paint = new SkPaint { AntiAlias = true };
        using var builder = new SkPathBuilder();
        builder.MoveTo(0, 0).LineTo(60, 10).LineTo(30, 60).Close();
        using var path = builder.Detach();
        using var image = surface.MakeImageSnapshot() ?? throw new InvalidOperationException();
        using var font = new SkFont(TestAssets.TestTypeface, 12);
        var rect = new SkRect { Left = 4, Top = 4, Right = 40, Bottom = 40 };
        AssertNoAllocations(() =>
        {
            var canvas = surface.Canvas;
            canvas.Save();
            canvas.Translate(1, 1);
            canvas.Clear(SkColor.FromRgb(255, 255, 255));
            paint.Color = SkColor.FromRgb(255, 0, 0);
            canvas.DrawRect(rect, paint);
            canvas.DrawCircle(32, 32, 10, paint);
            canvas.DrawPath(path, paint);
            canvas.DrawImage(image, 2, 2);
            canvas.DrawString("abc", 5, 30, font, paint);
            canvas.Restore();
        });
    }

    [Fact]
    public void Mirror_structs_and_interned_types()
    {
        var info = SkImageInfo.MakeN32Premul(16, 16, SkColorSpace.SRGB);
        using var surface = SkSurfaces.Raster(info) ?? throw new InvalidOperationException();
        using var target = SkSurface.CreateEmpty();
        using var image = surface.MakeImageSnapshot() ?? throw new InvalidOperationException();
        var pixels = new byte[16 * 16 * 4];
        AssertNoAllocations(() =>
        {
            SkSurfaces.RasterInto(target, info);
            var ii = image.ImageInfo;
            Check(ReferenceEquals(SkColorSpace.SRGB, ii.ColorSpace));
            Check(surface.PeekPixels(out var pixmap));
            Check(16 == pixmap.Width);
            unsafe
            {
                fixed (byte* p = pixels)
                    Check(image.ReadPixels(ii, (nint)p, 64, 0, 0));
            }
            Check(ReferenceEquals(SkColorSpace.SRGB, SkColorSpace.MakeSRGB()));
            Check(ReferenceEquals(SkTypeface.Default, SkTypeface.Default));
        });
    }

    [Fact]
    public void Paint_properties()
    {
        using var paint = new SkPaint();
        AssertNoAllocations(() =>
        {
            paint.AntiAlias = !paint.AntiAlias;
            paint.Color = SkColor.FromRgb(1, 2, 3);
            paint.StrokeWidth = paint.StrokeWidth + 1;
            paint.SetStyle(SkPaint.Style.Stroke);
            _ = paint.GetStyle();
            _ = paint.Shader;
        });
    }

    [Fact]
    public void Into_methods_reuse_wrappers()
    {
        using var shader = new SkShader();
        using var blur = new SkImageFilter();
        using var blob = new SkTextBlob();
        using var font = new SkFont(TestAssets.TestTypeface, 14);
        using var pathBuilder = new SkPathBuilder();
        using var path = new SkPath();
        ReadOnlySpan<SkColor> colors = [SkColor.FromRgb(255, 0, 0), SkColor.FromRgb(0, 0, 255)];
        var colorArray = colors.ToArray();
        AssertNoAllocations(() =>
        {
            Check(SkShaders.LinearGradientInto(shader, new SkPoint(), new SkPoint { X = 10 }, colorArray, [], SkTileMode.Clamp));
            Check(SkImageFilters.BlurInto(blur, 2, 2, null));
            Check(SkTextBlob.MakeFromStringInto(blob, "hello", font));
            pathBuilder.MoveTo(0, 0).LineTo(5, 5);
            pathBuilder.DetachInto(path);
        });
    }

    [Fact]
    public void Paragraph_build_into_layout_and_line_metrics()
    {
        using var fonts = FontCollection.Create();
        fonts.SetDefaultFontManager(TestAssets.TestFonts, "DejaVu Sans");
        using var style = new ParagraphStyle();
        using var unicode = NSkia.Unicode.SkUnicodes.ICU.Make() ?? throw new InvalidOperationException();
        using var builder = ParagraphBuilder.Make(style, fonts, unicode) ?? throw new InvalidOperationException();
        using var paragraph = new NSkia.Paragraph.Paragraph();
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(200, 100)) ?? throw new InvalidOperationException();
        Span<LineMetricsData> lines = stackalloc LineMetricsData[8];
        var count = 0;
        AssertNoAllocations(() =>
        {
            builder.Reset();
            builder.AddText("Zero allocation paragraph text that wraps");
            Check(builder.BuildInto(paragraph));
            paragraph.Layout(120);
            paragraph.Paint(surface.Canvas, 0, 0);
            count = paragraph.GetLineMetrics(stackalloc LineMetricsData[8]);
        }, iterations: 50);
        Assert.True(count > 1);
        _ = lines;
    }

    [Fact]
    public void Members_annotated_none_do_not_allocate()
    {
        using var paint = new SkPaint();
        var m = SkMatrix.Scale(2, 2);
        var r = new SkRect { Right = 10, Bottom = 10 };
        using var data = SkData.FromSpan([1, 2, 3]);
        AssertNoAllocations(() =>
        {
            _ = m.IsIdentity;
            _ = m.MapRect(in r);
            _ = SkMatrix.Concat(m, m);
            _ = r.Width;
            _ = data.Size;
            _ = data.AsSpan();
            _ = paint.Alphaf;
            _ = SkColorSpace.SRGB.IsSRGB;
        });
    }
}
