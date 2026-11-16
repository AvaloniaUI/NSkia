using NSkia.Paragraph;
using NSkia.Skottie;
using NSkia.Svg;

namespace NSkia.Tests;

/// <summary>A scene that draws the same picture on any canvas (raster and GPU goldens share these).</summary>
public sealed record Scene(string Name, int Width, int Height, Action<SkCanvas> Draw);

public static class Scenes
{
    public static readonly Scene[] All =
    [
        new("shapes", 256, 256, Shapes),
        new("gradients", 256, 256, Gradients),
        new("image_filters", 256, 256, ImageFilters),
        new("runtime_effect", 256, 256, RuntimeEffect),
        new("paragraph", 320, 200, ParagraphText),
        new("skottie", 100, 100, SkottieFrame),
        new("svg", 120, 80, Svg),
    ];

    public static TheoryData<string> Names
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var s in All) data.Add(s.Name);
            return data;
        }
    }

    public static Scene Get(string name) => All.Single(s => s.Name == name);

    static SkRect R(float l, float t, float r, float b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    static void Shapes(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var paint = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(0xE5, 0x39, 0x35) };
        canvas.DrawCircle(64, 64, 48, paint);
        paint.Color = SkColor.FromRgb(0x43, 0xA0, 0x47);
        canvas.DrawRoundRect(R(136, 16, 240, 112), 16, 16, paint);
        using var builder = new SkPathBuilder();
        builder.MoveTo(64, 140).LineTo(120, 240).LineTo(8, 240).Close();
        using var path = builder.Detach();
        paint.Color = SkColor.FromRgb(0xFB, 0x8C, 0x00);
        canvas.DrawPath(path, paint);
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 8;
        paint.Color = SkColor.FromRgb(0x1E, 0x88, 0xE5);
        canvas.DrawOval(R(140, 140, 240, 240), paint);
    }

    static void Gradients(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var paint = new SkPaint { AntiAlias = true };
        using (var linear = SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 256, Y = 0 },
                   [SkColor.FromRgb(255, 0, 0), SkColor.FromRgb(0, 0, 255)], [], SkTileMode.Clamp))
        {
            paint.Shader = linear;
            canvas.DrawRect(R(0, 0, 256, 80), paint);
        }
        using (var radial = SkShaders.RadialGradient(new SkPoint { X = 64, Y = 168 }, 60,
                   [SkColor.FromRgb(255, 255, 0), SkColor.FromRgb(0, 128, 0)], [0f, 1f], SkTileMode.Clamp))
        {
            paint.Shader = radial;
            canvas.DrawCircle(64, 168, 60, paint);
        }
        ReadOnlySpan<SkColor4f> sweepColors =
        [
            new() { R = 1, G = 0, B = 0, A = 1 }, new() { R = 0, G = 1, B = 0, A = 1 },
            new() { R = 0, G = 0, B = 1, A = 1 }, new() { R = 1, G = 0, B = 0, A = 1 },
        ];
        using (var sweep = SkShaders.SweepGradient(new SkPoint { X = 192, Y = 168 }, 0, 360, sweepColors, [], SkTileMode.Clamp))
        {
            paint.Shader = sweep;
            canvas.DrawCircle(192, 168, 60, paint);
        }
        paint.Shader = null;
    }

    static void ImageFilters(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var paint = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(0x8E, 0x24, 0xAA) };
        using var blur = SkImageFilters.Blur(6, 6, null);
        paint.ImageFilter = blur;
        canvas.DrawRect(R(32, 32, 128, 128), paint);
        using var shadow = SkImageFilters.DropShadow(8, 8, 4, 4, SkColor.FromArgb(160, 0, 0, 0), null);
        paint.ImageFilter = shadow;
        paint.Color = SkColor.FromRgb(0x00, 0x89, 0x7B);
        canvas.DrawCircle(180, 180, 48, paint);
        paint.ImageFilter = null;
    }

    const string GradientSkSL = """
        uniform float2 size;
        half4 main(float2 p) {
            float2 uv = p / size;
            return half4(half(uv.x), half(uv.y), 0.5, 1.0);
        }
        """;

    static void RuntimeEffect(SkCanvas canvas)
    {
        using var result = SkRuntimeEffect.MakeForShader(GradientSkSL);
        using var effect = result.Effect ?? throw new InvalidOperationException(result.ErrorText);
        ReadOnlySpan<float> uniforms = [256f, 256f];
        using var data = SkData.FromSpan(System.Runtime.InteropServices.MemoryMarshal.AsBytes(uniforms));
        using var shader = effect.MakeShader(data, [], null) ?? throw new InvalidOperationException("makeShader failed");
        using var paint = new SkPaint { Shader = shader };
        canvas.DrawPaint(paint);
    }

    static void ParagraphText(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var fonts = FontCollection.Create();
        fonts.SetDefaultFontManager(TestAssets.TestFonts, "DejaVu Sans");
        fonts.EnableFontFallback();
        using var style = new ParagraphStyle();
        using var text = new TextStyle();
        text.Color = SkColor.FromRgb(0x21, 0x21, 0x21);
        text.FontSize = 22;
        text.SetFontFamilies(["DejaVu Sans"]);
        style.SetTextStyle(text);
        using var unicode = NSkia.Unicode.SkUnicodes.ICU.Make() ?? throw new InvalidOperationException("ICU");
        using var builder = ParagraphBuilder.Make(style, fonts, unicode) ?? throw new InvalidOperationException("ParagraphBuilder");
        builder.AddText("NSkia paragraph layout wraps this sentence across lines.");
        using var paragraph = builder.Build() ?? throw new InvalidOperationException("Build");
        paragraph.Layout(300);
        paragraph.Paint(canvas, 10, 10);
    }


    static void SkottieFrame(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var animation = Animation.MakeFromFile(TestAssets.Fixture("square.json")) ?? throw new InvalidOperationException("skottie");
        animation.Seek(0.5f);
        animation.Render(canvas);
    }

    static void Svg(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromRgb(255, 255, 255));
        using var stream = SkStream.MakeFromFile(TestAssets.Fixture("badge.svg")) ?? throw new InvalidOperationException("svg file");
        using var dom = SkSVGDOM.MakeFromStream(stream) ?? throw new InvalidOperationException("svg");
        dom.Render(canvas);
    }

    /// <summary>Renders a scene to a new raster image.</summary>
    public static SkImage RenderRaster(Scene scene)
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(scene.Width, scene.Height, SkColorSpace.SRGB)) ?? throw new InvalidOperationException("raster surface");
        scene.Draw(surface.Canvas);
        return surface.MakeImageSnapshot() ?? throw new InvalidOperationException("snapshot");
    }
}
