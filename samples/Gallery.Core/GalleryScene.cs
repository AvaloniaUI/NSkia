using Avalonia.NSkia.Skottie;
using Avalonia.NSkia.Svg;

namespace Avalonia.NSkia.Gallery;

/// <summary>
/// The gallery pages: Skottie playback and SVG rendering. Every head draws them with <see cref="Draw"/>. The assets
/// and the title font (DejaVu Sans) are embedded resources, so the pages look the same on platforms without system
/// fonts (WebAssembly).
/// </summary>
public sealed class GalleryScene : IDisposable
{
    public const int PageCount = 2;
    public static readonly string[] PageNames = ["skottie", "svg"];

    readonly Animation[] _animations;
    readonly SkSVGDOM _svg;
    readonly SkTypeface _typeface;
    readonly SkPaint _paint = new() { AntiAlias = true };
    readonly SkFont _title;

    public GalleryScene()
    {
        using (var data = SkData.MakeWithCopy(Resource("DejaVuSans.ttf"))!)
            _typeface = SkFontMgr.Default.MakeFromData(data) ?? throw new InvalidOperationException("DejaVuSans.ttf");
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
            case 0: DrawSkottie(canvas, width - 48, height - 96, seconds); break;
            default: DrawSvg(canvas, width - 48, height - 96); break;
        }
        canvas.Restore();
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
        foreach (var a in _animations) a.Dispose();
        _svg.Dispose();
        _title.Dispose();
        _paint.Dispose();
    }
}
