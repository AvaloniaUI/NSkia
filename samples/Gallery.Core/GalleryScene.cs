using NSkia.Paragraph;
using NSkia.Skottie;
using NSkia.Svg;

namespace NSkia.Gallery;

/// <summary>
/// The gallery pages: paragraph layout with mixed scripts and font fallback, Skottie playback and SVG rendering.
/// Every head draws them with <see cref="Draw"/>. The assets and fonts are embedded resources, so the pages look
/// the same on platforms without system fonts (WebAssembly): DejaVu Sans (regular and bold), and Noto Sans subsets for the CJK,
/// Devanagari and Thai text of the paragraph page (Assets/subset-fonts.sh).
/// </summary>
public sealed class GalleryScene : IDisposable
{
    public const int PageCount = 3;
    static readonly string[] s_fontFiles = ["DejaVuSans.ttf", "DejaVuSans-Bold.ttf", "NotoSansCJKjp-Gallery.otf", "NotoSansDevanagari-Gallery.ttf", "NotoSansThai-Gallery.ttf"];
    static readonly string[] s_families = ["DejaVu Sans", "Noto Sans CJK JP", "Noto Sans Devanagari", "Noto Sans Thai"];
    public static readonly string[] PageNames = ["paragraph", "skottie", "svg"];

    readonly FontCollection _fonts = FontCollection.Create();
    readonly TypefaceFontProvider _bundled = TypefaceFontProvider.Create();
    readonly NSkia.Unicode.SkUnicode _unicode = NSkia.Unicode.SkUnicodes.ICU.Make() ?? throw new InvalidOperationException("ICU");
    readonly Animation[] _animations;
    readonly SkSVGDOM _svg;
    readonly SkTypeface _typeface;
    readonly SkPaint _paint = new() { AntiAlias = true };
    readonly SkFont _title;
    readonly NSkia.Paragraph.Paragraph _paragraph = new();
    int _paragraphWidth = -1;

    public GalleryScene()
    {
        foreach (var file in s_fontFiles)
        {
            using var data = SkData.FromSpan(Resource(file));
            using var typeface = SkFontMgr.Default.MakeFromData(data) ?? throw new InvalidOperationException(file);
            _bundled.RegisterTypeface(typeface);
        }
        _typeface = _bundled.LegacyMakeTypeface("DejaVu Sans", new SkFontStyle()) ?? throw new InvalidOperationException("DejaVu Sans");
        _fonts.SetAssetFontManager(_bundled);
        _fonts.SetDefaultFontManager(SkFontMgr.Default, "DejaVu Sans");
        _fonts.EnableFontFallback();
        _title = new SkFont(_typeface, 28);
        _animations = new[] { "ring.json", "square.json" }
            .Select(name => Animation.Make(Resource(name)) ?? throw new InvalidOperationException(name)).ToArray();
        using var svg = SkMemoryStream.MakeCopy(Resource("badge.svg")) ?? throw new InvalidOperationException("badge.svg");
        _svg = SkSVGDOM.MakeFromStream(svg) ?? throw new InvalidOperationException("badge.svg");
    }

    static byte[] Resource(string name)
    {
        using var stream = typeof(GalleryScene).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    public static int Next(int page) => (page + 1) % PageCount;

    public static int Previous(int page) => (page + PageCount - 1) % PageCount;

    public void Draw(SkCanvas canvas, int page, int width, int height, double seconds)
    {
        canvas.Clear(SkColor.FromRgb(250, 250, 248));
        _paint.Color = SkColor.FromRgb(33, 33, 33);
        canvas.DrawString($"{page + 1}/{PageCount}  {PageNames[page]}", 24, 44, _title, _paint);
        canvas.Save();
        canvas.Translate(24, 72);
        switch (page)
        {
            case 0: DrawParagraph(canvas, width - 48); break;
            case 1: DrawSkottie(canvas, width - 48, height - 96, seconds); break;
            default: DrawSvg(canvas, width - 48, height - 96); break;
        }
        canvas.Restore();
    }

    void DrawParagraph(SkCanvas canvas, int width)
    {
        if (_paragraphWidth != width)
        {
            using var style = new ParagraphStyle();
            using var text = new TextStyle { FontSize = 26, Color = SkColor.FromRgb(33, 33, 33) };
            text.SetFontFamilies(s_families);
            style.SetTextStyle(text);
            using var builder = ParagraphBuilder.Make(style, _fonts, _unicode) ?? throw new InvalidOperationException();
            builder.AddText("Skia lays out text with HarfBuzz and ICU. ");
            using var bold = new TextStyle { FontSize = 26, Color = SkColor.FromRgb(0x1E, 0x88, 0xE5) };
            bold.SetFontFamilies(s_families);
            bold.FontStyle = new SkFontStyle(700, 5, SkFontStyle.Slant.Upright);
            builder.PushStyle(bold);
            builder.AddText("Mixed scripts fall back to other fonts: ");
            builder.Pop();
            builder.AddText("Ελληνικά, Русский, עברית, العربية, 日本語, 한국어, हिन्दी, ไทย. ");
            builder.AddText("Lines wrap at the window width and bidirectional runs keep their order.");
            builder.BuildInto(_paragraph);
            _paragraph.Layout(width);
            _paragraphWidth = width;
        }
        _paragraph.Paint(canvas, 0, 0);
    }

    void DrawSkottie(SkCanvas canvas, int width, int height, double seconds)
    {
        var cell = Math.Min(width / _animations.Length, height);
        for (var i = 0; i < _animations.Length; i++)
        {
            var a = _animations[i];
            a.Seek((float)(seconds / a.Duration % 1.0));
            a.Render(canvas, new SkRect { Left = i * cell, Top = 0, Right = (i + 1) * cell - 16, Bottom = cell - 16 });
        }
    }

    void DrawSvg(SkCanvas canvas, int width, int height)
    {
        var scale = Math.Min(width / 120f, height / 80f) * 0.9f;
        canvas.Scale(scale, scale);
        _svg.Render(canvas);
    }

    public void Dispose()
    {
        _paragraph.Dispose();
        foreach (var a in _animations) a.Dispose();
        _svg.Dispose();
        _title.Dispose();
        _paint.Dispose();
        _fonts.Dispose();
        _bundled.Dispose();
        _unicode.Dispose();
    }
}
