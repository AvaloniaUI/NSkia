namespace Avalonia.NSkia.Tests;

/// <summary>PDF and multi-picture documents.</summary>
public class DocumentTests
{
    static void DrawPage(SkCanvas canvas, SkPaint paint, int page)
    {
        paint.Color = SkColor.FromRgb((byte)(40 * page), 100, 200);
        canvas.DrawRect(new SkRect { Left = 10, Top = 10, Right = 190, Bottom = 90 }, paint);
    }

    [Fact]
    public void Pdf_document_has_pages()
    {
        using var stream = new SkDynamicMemoryWStream();
        using (var metadata = SkPDF.JPEG.MetadataWithCallbacks())
        using (var document = (metadata.Title = "NSkia test") is { } && SkPDF.MakeDocument(stream, metadata) is { } doc ? doc : throw new InvalidOperationException("SkPDF::MakeDocument failed"))
        using (var paint = new SkPaint())
        {
            for (var page = 0; page < 2; page++)
            {
                var canvas = document.BeginPage(200, 100) ?? throw new InvalidOperationException("beginPage failed");
                DrawPage(canvas, paint, page);
                document.EndPage();
            }
            document.Close();
        }
        using var data = stream.DetachAsData() ?? throw new InvalidOperationException();
        var text = System.Text.Encoding.ASCII.GetString(data.ByteSpan);
        Assert.StartsWith("%PDF-", text);
        Assert.Contains("/Count 2", text);
        Assert.Contains("%%EOF", text);
    }

    [Fact]
    public void Multi_picture_document_calls_onEndPage_and_reads_back()
    {
        using var stream = new SkDynamicMemoryWStream();
        var ended = new List<nint>();
        using (var document = SkMultiPictureDocument.Make(stream, null, ended, static (list, picture) => list.Add(picture)) ?? throw new InvalidOperationException())
        using (var paint = new SkPaint())
        {
            for (var page = 0; page < 3; page++)
            {
                DrawPage(document.BeginPage(200, 100)!, paint, page);
                document.EndPage();
            }
            document.Close();
        }
        Assert.Equal(3, ended.Count);
        Assert.All(ended, p => Assert.NotEqual(0, p));
        using var data = stream.DetachAsData()!;
        using var input = SkMemoryStream.MakeCopy(data.ByteSpan)!;
        Assert.Equal(3, SkMultiPictureDocument.ReadPageCount(input));
    }
}

/// <summary>Operators, indexers and the methods of bound specializations.</summary>
public class OperatorTests
{
    [Fact]
    public void Point_arithmetic()
    {
        var a = new SkPoint { X = 1, Y = 2 };
        var b = new SkPoint { X = 10, Y = 20 };
        Assert.Equal(new SkPoint { X = 11, Y = 22 }, a + b);
        Assert.Equal(new SkPoint { X = 9, Y = 18 }, b - a);
        Assert.Equal(new SkPoint { X = -1, Y = -2 }, -a);
        Assert.Equal(new SkPoint { X = 2, Y = 4 }, a * 2);
        Assert.True(a == new SkPoint { X = 1, Y = 2 });
    }

    [Fact]
    public void Matrix_indexer_reads_and_writes()
    {
        var m = SkMatrix.Scale(3, 4);
        Assert.Equal(3, m[0]);
        Assert.Equal(4, m[4]);
        m[2] = 7;
        Assert.Equal(7, m.MapPoint(new SkPoint()).X);
    }

    [Fact]
    public void Value_class_equality_uses_the_native_operator()
    {
        using var a = new SkPaint { Color = SkColor.FromRgb(1, 2, 3) };
        using var b = new SkPaint { Color = SkColor.FromRgb(1, 2, 3) };
        Assert.True(a == b);
        Assert.True(a.Equals(b));
        b.StrokeWidth = 5;
        Assert.True(a != b);
        Assert.False(a == null);
    }

    [Fact]
    public void Color4f_methods_and_operators()
    {
        var c = SkColor4f.FromColor(SkColor.FromArgb(255, 255, 0, 0));
        Assert.Equal(1f, c.R);
        Assert.Equal(SkColor.FromArgb(255, 255, 0, 0), c.ToSkColor());
        var half = c * 0.5f;
        Assert.Equal(0.5f, half.R);
        Assert.True(c.IsOpaque);
        Assert.Equal(1f, c[0]);
    }

    [Fact]
    public void Vulkan_struct_pointers_are_nint()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows()) Assert.Skip("This platform's Skia archive has no Vulkan");
        using var context = new Gpu.Vulkan.VulkanBackendContext();
        context.DeviceFeatures = 0x1234;
        Assert.Equal(0x1234, context.DeviceFeatures);
    }
}

/// <summary>UTF-8 overloads of (const char*, size_t) parameters.</summary>
public class Utf8SpanTests
{
    [Fact]
    public void Skottie_animation_from_utf8_bytes()
    {
        var json = File.ReadAllBytes(TestAssets.Fixture("square.json"));
        using var animation = Avalonia.NSkia.Skottie.Animation.Make(json.AsSpan()) ?? throw new InvalidOperationException("skottie");
        Assert.True(animation.Duration > 0);
    }
}

/// <summary>Spans of value-class elements: runtime effect children and uniforms.</summary>
public class RuntimeEffectSpanTests
{
    const string Swizzle = """
        uniform shader child;
        uniform float2 size;
        half4 main(float2 p) { return child.eval(p).bgra; }
        """;

    [Fact]
    public void Child_shaders_and_uniforms()
    {
        using var result = SkRuntimeEffect.MakeForShader(Swizzle);
        using var effect = result.Effect ?? throw new InvalidOperationException(result.ErrorText);
        var uniforms = effect.Uniforms();
        var size = Assert.Single(uniforms);
        Assert.Equal("size", size.Name);
        Assert.Equal(8u, size.SizeInBytes);

        using var red = SkShaders.Color(SkColor.FromRgb(255, 0, 0)) ?? throw new InvalidOperationException();
        using var child = new SkRuntimeEffect.ChildPtr(red);
        ReadOnlySpan<float> values = [4f, 4f];
        using var data = SkData.FromSpan(System.Runtime.InteropServices.MemoryMarshal.AsBytes(values));
        using var shader = effect.MakeShader(data, [child], null) ?? throw new InvalidOperationException("makeShader failed");
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(4, 4)) ?? throw new InvalidOperationException();
        using (var paint = new SkPaint { Shader = shader })
            surface.Canvas.DrawPaint(paint);
        Assert.True(surface.PeekPixels(out var pixmap));
        Assert.Equal(SkColor.FromRgb(0, 0, 255), pixmap.GetColor(1, 1));
    }
}

/// <summary>Uniform and child assignment on SkRuntimeEffectBuilder.</summary>
public class RuntimeEffectBuilderTests
{
    [Fact]
    public void Builder_sets_uniforms_and_children()
    {
        using var result = SkRuntimeEffect.MakeForShader("""
            uniform shader child;
            uniform half4 tint;
            uniform float3x3 m;
            half4 main(float2 p) { return child.eval(p) * tint * half(m[0][0]); }
            """);
        using var effect = result.Effect ?? throw new InvalidOperationException(result.ErrorText);
        using var builder = new SkRuntimeEffectBuilder(effect);
        Assert.True(builder.SetUniform("tint", new SkColor4f { R = 0, G = 1, B = 0, A = 1 }));
        Assert.True(builder.SetUniform("m", SkMatrix.Scale(1, 1)));
        Assert.False(builder.SetUniform("tint", 1f));
        Assert.False(builder.SetUniform("missing", 1f));
        using var white = SkShaders.Color(SkColors.White) ?? throw new InvalidOperationException();
        Assert.True(builder.SetChild("child", white));
        Assert.False(builder.SetChild("missing", white));
        using var shader = builder.MakeShader() ?? throw new InvalidOperationException("makeShader failed");
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(4, 4))!;
        using (var paint = new SkPaint { Shader = shader })
            surface.Canvas.DrawPaint(paint);
        Assert.True(surface.PeekPixels(out var pixmap));
        Assert.Equal(SkColor.FromRgb(0, 255, 0), pixmap.GetColor(1, 1));
    }

    [Fact]
    public void Font_measures_strings()
    {
        using var font = new SkFont(TestAssets.TestTypeface, 20);
        Assert.Equal(font.MeasureText(System.Text.Encoding.UTF8.GetBytes("NSkia"), SkTextEncoding.UTF8), font.MeasureText("NSkia"));
        Assert.True(font.MeasureText("NSkia") > 0);
    }
}
