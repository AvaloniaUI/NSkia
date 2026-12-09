// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
using System.Reflection;

namespace Avalonia.NSkia.Examples;

/// <summary>Marks a static <c>void (SkCanvas)</c> method as a fiddle of the given size.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FiddleAttribute(int width, int height) : Attribute
{
    public int Width { get; } = width;
    public int Height { get; } = height;
}

/// <summary>One ported fiddle.</summary>
public sealed record Fiddle(string Name, int Width, int Height, Action<SkCanvas> Draw)
{
    static Fiddle[]? s_all;

    /// <summary>Every fiddle in this assembly, ordered by name.</summary>
    public static IReadOnlyList<Fiddle> All => s_all ??= typeof(Fiddle).Assembly.GetTypes()
        .Where(t => t.Namespace == typeof(Fiddle).Namespace)
        .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        .Select(m => (Method: m, Attribute: m.GetCustomAttribute<FiddleAttribute>()))
        .Where(x => x.Attribute != null)
        .Select(x => new Fiddle(x.Method.Name, x.Attribute!.Width, x.Attribute.Height, x.Method.CreateDelegate<Action<SkCanvas>>()))
        .OrderBy(f => f.Name, StringComparer.Ordinal)
        .ToArray();

    /// <summary>The font manager that fiddles use for text. Set it before the first fiddle draws text.</summary>
    public static SkFontMgr FontManager { get; set; } = SkFontMgr.Default;

    static SkTypeface? s_typeface;

    /// <summary>The default typeface of <see cref="FontManager"/>.</summary>
    public static SkTypeface Typeface => s_typeface ??=
        FontManager.LegacyMakeTypeface((string?)null, new SkFontStyle())
        ?? FontManager.LegacyMakeTypeface("DejaVu Sans", new SkFontStyle())
        ?? throw new InvalidOperationException("No default typeface");

    /// <summary>A font with the default typeface, like <c>SkFont()</c> in a fiddle with a default font manager.</summary>
    public static SkFont Font(float size = 12) => new(Typeface, size);

    static SkImage? s_image;
    static SkBitmap? s_source;

    /// <summary>Stands in for the fiddle <c>image</c>: a 128 x 128 picture of shapes and a gradient.</summary>
    public static SkImage Image => s_image ??= MakeImage();

    /// <summary>Stands in for the fiddle <c>source</c> bitmap; it has the pixels of <see cref="Image"/>.</summary>
    public static SkBitmap Source
    {
        get
        {
            if (s_source != null) return s_source;
            var bitmap = new SkBitmap();
            bitmap.AllocPixels(Image.ImageInfo);
            Image.ReadPixels(bitmap.Pixmap, 0, 0);
            bitmap.SetImmutable();
            return s_source = bitmap;
        }
    }

    static SkImage MakeImage()
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(128, 128)) ?? throw new InvalidOperationException();
        var canvas = surface.Canvas;
        using var paint = new SkPaint { AntiAlias = true };
        ReadOnlySpan<SkColor> colors = [SkColor.FromRgb(0x42, 0x85, 0xF4), SkColor.FromRgb(0x34, 0xA8, 0x53), SkColor.FromRgb(0xFB, 0xBC, 0x05)];
        using (var shader = SkShaders.LinearGradient(new SkPoint(), new SkPoint { X = 128, Y = 128 }, colors, default, SkTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawPaint(paint);
        }
        paint.Shader = null;
        paint.Color = SkColor.FromRgb(0xEA, 0x43, 0x35);
        canvas.DrawCircle(44, 44, 28, paint);
        paint.Color = SkColor.FromRgb(255, 255, 255);
        canvas.DrawRect(new SkRect { Left = 70, Top = 70, Right = 116, Bottom = 116 }, paint);
        return surface.MakeImageSnapshot() ?? throw new InvalidOperationException();
    }
}
