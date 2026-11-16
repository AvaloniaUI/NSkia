using System.Diagnostics;
using NSkia;
using NSkia.Gpu;
using NSkia.Gpu.Ganesh;
using NSkia.Paragraph;
using NSkia.Skottie;
using NSkia.Svg;
using SDL3;

// Paragraph layout (mixed scripts and font fallback), Skottie playback and SVG rendering.
//   dotnet run --project samples/Gallery                 SDL3 window (Left/Right or 1-3 switch pages)
//   dotnet run --project samples/Gallery -- --headless [dir]   writes one PNG per page
var headless = args.Contains("--headless");
var outDir = args.SkipWhile(a => a != "--headless").Skip(1).FirstOrDefault() ?? ".";
var assets = Path.Combine(AppContext.BaseDirectory, "Assets");

using var gallery = new Gallery(assets);
if (headless)
{
    Directory.CreateDirectory(outDir);
    for (var page = 0; page < Gallery.PageCount; page++)
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(960, 640, SkColorSpace.SRGB))!;
        gallery.Draw(surface.Canvas, page, 960, 640, seconds: 0.75);
        var path = Path.Combine(outDir, $"gallery_{page}_{Gallery.PageNames[page]}.png");
        surface.SaveAsPng(path);
        Console.WriteLine($"Wrote {path}");
    }
    return;
}

if (!SDL.Init(SDL.InitFlags.Video)) throw new InvalidOperationException(SDL.GetError());
SDL.GLSetAttribute(SDL.GLAttr.StencilSize, 8);
var window = SDL.CreateWindow("NSkia Gallery", 960, 640, SDL.WindowFlags.OpenGL | SDL.WindowFlags.Resizable);
var gl = SDL.GLCreateContext(window);
SDL.GLMakeCurrent(window, gl);
SDL.GLSetSwapInterval(1);
using var glInterface = GrGLInterface.Create(name => SDL.GLGetProcAddress(name))!;
using var context = GrDirectContexts.MakeGL(glInterface)!;
SkSurface? surfaceGl = null;
var (sw, sh) = (0, 0);
var current = 0;
var clock = Stopwatch.StartNew();
var running = true;
while (running)
{
    while (SDL.PollEvent(out var e))
    {
        var type = (SDL.EventType)e.Type;
        if (type is SDL.EventType.Quit or SDL.EventType.WindowCloseRequested) running = false;
        if (type == SDL.EventType.KeyDown)
        {
            var key = e.Key.Key;
            if (key == SDL.Keycode.Right) current = (current + 1) % Gallery.PageCount;
            else if (key == SDL.Keycode.Left) current = (current + Gallery.PageCount - 1) % Gallery.PageCount;
            else if (key is >= SDL.Keycode.Alpha1 and <= SDL.Keycode.Alpha3) current = (int)(key - SDL.Keycode.Alpha1);
            else if (key == SDL.Keycode.Escape) running = false;
        }
    }
    SDL.GetWindowSizeInPixels(window, out var w, out var h);
    if (surfaceGl == null || w != sw || h != sh)
    {
        surfaceGl?.Dispose();
        var fb = new GrGLFramebufferInfo { FBOID = 0, Format = 0x8058 };
        using var rt = GrBackendRenderTargets.MakeGL(w, h, 0, 8, fb);
        surfaceGl = SkSurfaces.WrapBackendRenderTarget(context, rt, GrSurfaceOrigin.BottomLeft, SkColorType.RGBA_8888, null, null)!;
        (sw, sh) = (w, h);
    }
    gallery.Draw(surfaceGl.Canvas, current, w, h, clock.Elapsed.TotalSeconds);
    context.FlushAndSubmit(surfaceGl, GrSyncCpu.No);
    SDL.GLSwapWindow(window);
}
surfaceGl?.Dispose();
SDL.GLDestroyContext(gl);
SDL.DestroyWindow(window);
SDL.Quit();

sealed class Gallery : IDisposable
{
    public const int PageCount = 3;
    public static readonly string[] PageNames = ["paragraph", "skottie", "svg"];

    readonly FontCollection _fonts = FontCollection.Create();
    readonly NSkia.Unicode.SkUnicode _unicode = NSkia.Unicode.SkUnicodes.ICU.Make() ?? throw new InvalidOperationException("ICU");
    readonly Animation[] _animations;
    readonly SkSVGDOM _svg;
    readonly SkPaint _paint = new() { AntiAlias = true };
    readonly SkFont _title = new(SkTypeface.Default, 28);
    readonly NSkia.Paragraph.Paragraph _paragraph = new();
    int _paragraphWidth = -1;

    public Gallery(string assets)
    {
        _fonts.SetDefaultFontManager(SkFontMgr.Default);
        _fonts.EnableFontFallback();
        _animations = Directory.GetFiles(assets, "*.json").Order().Select(f => Animation.MakeFromFile(f) ?? throw new InvalidOperationException(f)).ToArray();
        using var stream = SkStream.MakeFromFile(Path.Combine(assets, "badge.svg")) ?? throw new InvalidOperationException("badge.svg");
        _svg = SkSVGDOM.MakeFromStream(stream) ?? throw new InvalidOperationException("svg");
    }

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
            style.SetTextStyle(text);
            using var builder = ParagraphBuilder.Make(style, _fonts, _unicode) ?? throw new InvalidOperationException();
            builder.AddText("Skia lays out text with HarfBuzz and ICU. ");
            using var bold = new TextStyle { FontSize = 26, Color = SkColor.FromRgb(0x1E, 0x88, 0xE5) };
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
        _fonts.Dispose();
        _unicode.Dispose();
    }
}
