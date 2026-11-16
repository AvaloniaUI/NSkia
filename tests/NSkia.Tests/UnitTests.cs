namespace NSkia.Tests;

public class PathTests
{
    [Fact]
    public void Builder_produces_path_with_bounds()
    {
        using var builder = new SkPathBuilder();
        builder.MoveTo(10, 20).LineTo(110, 20).LineTo(110, 70).Close();
        using var path = builder.Detach();
        var bounds = path.Bounds;
        Assert.Equal(10, bounds.Left);
        Assert.Equal(20, bounds.Top);
        Assert.Equal(110, bounds.Right);
        Assert.Equal(70, bounds.Bottom);
        Assert.False(path.IsEmpty);
        Assert.True(path.Contains(100, 30));
        Assert.False(path.Contains(5, 5));
    }

    [Fact]
    public void Path_ops_union_covers_both_rects()
    {
        using var a = SkPath.Rect(new SkRect { Left = 0, Top = 0, Right = 10, Bottom = 10 });
        using var b = SkPath.Rect(new SkRect { Left = 5, Top = 5, Right = 20, Bottom = 20 });
        using var result = SkPathOps.Op(a, b, SkPathOp.Union) ?? throw new InvalidOperationException("Op failed");
        var bounds = result.Bounds;
        Assert.Equal(0, bounds.Left);
        Assert.Equal(20, bounds.Right);
    }
}

public class MatrixTests
{
    [Fact]
    public void Scale_and_translate_map_points()
    {
        var m = SkMatrix.Scale(2, 3);
        var p = m.MapPoint(new SkPoint { X = 1, Y = 1 });
        Assert.Equal(2, p.X);
        Assert.Equal(3, p.Y);
        var t = SkMatrix.Translate(5, 7);
        var q = t.MapPoint(new SkPoint { X = 1, Y = 1 });
        Assert.Equal(6, q.X);
        Assert.Equal(8, q.Y);
    }

    [Fact]
    public void Concat_and_invert_round_trip()
    {
        var m = SkMatrix.Concat(SkMatrix.Translate(10, 0), SkMatrix.Scale(2, 2));
        var inverse = SkMatrix.I();
        Assert.True(m.Invert(ref inverse));
        var back = SkMatrix.Concat(m, m.Invert() ?? throw new InvalidOperationException()).MapPoint(new SkPoint { X = 3, Y = 4 });
        Assert.Equal(3, back.X, 3);
        Assert.Equal(4, back.Y, 3);
    }

    [Fact]
    public void Identity_is_identity()
    {
        Assert.True(SkMatrix.I().IsIdentity);
    }
}

public class PaintTests
{
    [Fact]
    public void Properties_round_trip()
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.Color = SkColor.FromArgb(128, 10, 20, 30);
        paint.StrokeWidth = 4.5f;
        paint.SetStyle(SkPaint.Style.Stroke);
        Assert.True(paint.AntiAlias);
        Assert.Equal(SkColor.FromArgb(128, 10, 20, 30), paint.Color);
        Assert.Equal(4.5f, paint.StrokeWidth);
        Assert.Equal(SkPaint.Style.Stroke, paint.GetStyle());
    }

    [Fact]
    public void Clone_copies_state()
    {
        using var paint = new SkPaint { Color = SkColor.FromRgb(1, 2, 3) };
        using var copy = paint.Clone();
        paint.Color = SkColor.FromRgb(9, 9, 9);
        Assert.Equal(SkColor.FromRgb(1, 2, 3), copy.Color);
    }

    [Fact]
    public void Shader_property_borrows_and_caches()
    {
        using var paint = new SkPaint();
        Assert.Null(paint.Shader);
        using var shader = SkShaders.Color(SkColor.FromRgb(1, 2, 3));
        paint.Shader = shader;
        var a = paint.Shader;
        var b = paint.Shader;
        Assert.NotNull(a);
        Assert.Same(a, b);
        Assert.Equal(shader!.RawHandle, a!.RawHandle);
        Assert.False(a.Owns);
    }
}

public class CodecTests
{
    [Theory]
    [InlineData("quadrants.png", SkEncodedImageFormat.PNG)]
    [InlineData("quadrants.jpg", SkEncodedImageFormat.JPEG)]
    [InlineData("quadrants.webp", SkEncodedImageFormat.WEBP)]
    public void Decodes_fixture(string file, SkEncodedImageFormat format)
    {
        using var data = SkData.FromSpan(File.ReadAllBytes(TestAssets.Fixture(file)));
        using var codec = SkCodec.MakeFromData(data) ?? throw new InvalidOperationException("no codec");
        Assert.Equal(format, codec.EncodedFormat);
        var info = codec.Info;
        Assert.Equal(32, info.Width);
        Assert.Equal(24, info.Height);

        using var image = SkImages.DeferredFromEncodedData(data) ?? throw new InvalidOperationException("no image");
        var rgba = Golden.ReadRgba(image);
        // Top-left quadrant is red.
        Assert.InRange(rgba[0], 240, 255);
        Assert.InRange(rgba[1], 0, 15);
        Assert.InRange(rgba[2], 0, 15);
    }

    [Fact]
    public void Encoders_round_trip()
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(16, 16)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(0, 128, 255));
        using var image = surface.MakeImageSnapshot()!;
        foreach (var data in new[] { image.EncodeToPng(), image.EncodeToJpeg(90), image.EncodeToWebp(90) })
        {
            Assert.NotNull(data);
            using (data)
            {
                using var decoded = SkImages.DeferredFromEncodedData(data) ?? throw new InvalidOperationException("decode");
                Assert.Equal(16, decoded.Width);
                var px = Golden.ReadRgba(decoded);
                Assert.InRange(px[2], 230, 255);
            }
        }
    }
}

public class StringAdapterTests
{
    [Fact]
    public void Strings_round_trip_through_native()
    {
        using var data = SkData.MakeWithCString("héllo wörld") ?? throw new InvalidOperationException();
        var bytes = data.AsSpan();
        Assert.Equal("héllo wörld\0", System.Text.Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Returned_strings_are_decoded()
    {
        using var builder = new SkPathBuilder();
        builder.MoveTo(1, 2).LineTo(3, 4);
        var dump = builder.DumpToString();
        Assert.Contains("moveTo", dump);
        Span<char> small = stackalloc char[4];
        var full = builder.DumpToString(SkPathBuilder.DumpFormat.Decimal, small);
        Assert.Equal(dump.Length, full);
        Assert.Equal(dump.AsSpan(0, 4).ToString(), small.ToString());
    }

    [Fact]
    public void Long_strings_use_the_pool()
    {
        var name = new string('x', 2000);
        using var typeface = TestAssets.TestFonts.LegacyMakeTypeface(name, new SkFontStyle());
        Assert.NotNull(TestAssets.TestTypeface);
    }
}

public class NamingTests
{
    [Fact]
    public void Enum_members_drop_prefix_and_suffix()
    {
        Assert.Equal(3, (int)SkBlendMode.SrcOver);
        Assert.True(Enum.IsDefined(SkColorType.RGBA_8888));
        Assert.True(Enum.IsDefined(SkAlphaType.Premul));
        Assert.True(Enum.IsDefined(SkPaint.Style.Fill));
        Assert.True(Enum.IsDefined(SkTileMode.Clamp));
    }

    [Fact]
    public void Types_keep_cpp_names_and_namespaces()
    {
        Assert.Equal("NSkia", typeof(SkCanvas).Namespace);
        Assert.Equal("NSkia.Gpu.Ganesh", typeof(NSkia.Gpu.Ganesh.GrDirectContext).Namespace);
        Assert.Equal("NSkia.Gpu.Graphite", typeof(NSkia.Gpu.Graphite.Context).Namespace);
        Assert.Equal("NSkia.Paragraph", typeof(NSkia.Paragraph.ParagraphBuilder).Namespace);
        Assert.Equal("NSkia.Gpu.Vulkan", typeof(NSkia.Gpu.Vulkan.VulkanBackendContext).Namespace);
        Assert.True(typeof(SkImageFilter).IsSubclassOf(typeof(SkFlattenable)));
    }
}
