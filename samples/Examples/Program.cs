using System.Diagnostics;
using Avalonia.NSkia;
using Avalonia.NSkia.Examples;
using Avalonia.NSkia.Gpu;
using Avalonia.NSkia.Gpu.Ganesh;
using SDL3;

// Examples from Skia's docs/examples, ported to NSkia.
//   dotnet run --project samples/Examples                          SDL3 window (Left/Right, Home/End)
//   dotnet run --project samples/Examples -- --headless DIR [REGEX]  writes one PNG per example
//   dotnet run --project samples/Examples -- --list
var fiddles = Fiddle.All;
if (args.Contains("--list"))
{
    foreach (var f in fiddles) Console.WriteLine($"{f.Name} {f.Width}x{f.Height}");
    return;
}
if (args.Contains("--headless"))
{
    var rest = args.SkipWhile(a => a != "--headless").Skip(1).ToArray();
    var outDir = rest.FirstOrDefault() ?? "examples";
    var filter = rest.Length > 1 ? new System.Text.RegularExpressions.Regex(rest[1]) : null;
    Directory.CreateDirectory(outDir);
    var failed = 0;
    var selected = fiddles.Where(f => filter?.IsMatch(f.Name) ?? true).ToList();
    foreach (var f in selected)
    {
        try
        {
            using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(f.Width, f.Height, SkColorSpace.SRGB))!;
            surface.Canvas.Clear(SkColors.White);
            f.Draw(surface.Canvas);
            using var image = surface.MakeImageSnapshot()!;
            using var options = new SkPngEncoder.Options();
            using var png = SkPngEncoder.Encode(null, image, options)!;
            File.WriteAllBytes(Path.Combine(outDir, f.Name + ".png"), png.ByteSpan);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"{f.Name}: {e.Message}");
            failed++;
        }
    }
    Console.WriteLine($"Wrote {selected.Count - failed} examples to {outDir}" + (failed > 0 ? $"; {failed} failed" : ""));
    Environment.ExitCode = failed > 0 ? 1 : 0;
    return;
}

if (!SDL.Init(SDL.InitFlags.Video)) throw new InvalidOperationException(SDL.GetError());
SDL.GLSetAttribute(SDL.GLAttr.StencilSize, 8);
var window = SDL.CreateWindow("NSkia Examples", 960, 640, SDL.WindowFlags.OpenGL | SDL.WindowFlags.Resizable);
var gl = SDL.GLCreateContext(window);
SDL.GLMakeCurrent(window, gl);
SDL.GLSetSwapInterval(1);
using var glInterface = GrGLInterface.Create(name => SDL.GLGetProcAddress(name))!;
using var context = GrDirectContexts.MakeGL(glInterface)!;
using var title = Fiddle.Font(20);
using var paint = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(33, 33, 33) };
using var frame = new SkPaint { Color = SkColor.FromRgb(200, 200, 200) };
frame.SetStyle(SkPaint.Style.Stroke);
SkSurface? surfaceGl = null;
var (sw, sh) = (0, 0);
var current = 0;
var running = true;
while (running)
{
    while (SDL.PollEvent(out var e))
    {
        var type = (SDL.EventType)e.Type;
        if (type is SDL.EventType.Quit or SDL.EventType.WindowCloseRequested) running = false;
        if (type != SDL.EventType.KeyDown) continue;
        switch (e.Key.Key)
        {
            case SDL.Keycode.Right: current = (current + 1) % fiddles.Count; break;
            case SDL.Keycode.Left: current = (current + fiddles.Count - 1) % fiddles.Count; break;
            case SDL.Keycode.Home: current = 0; break;
            case SDL.Keycode.End: current = fiddles.Count - 1; break;
            case SDL.Keycode.Escape: running = false; break;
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
    var canvas = surfaceGl.Canvas;
    var fiddle = fiddles[current];
    canvas.Clear(SkColor.FromRgb(240, 240, 238));
    canvas.DrawString($"{current + 1}/{fiddles.Count}  {fiddle.Name}", 16, 32, title, paint);
    var area = new SkRect { Left = 16, Top = 48, Right = w - 16, Bottom = h - 16 };
    var scale = Math.Min(1f, Math.Min(area.Width / fiddle.Width, area.Height / fiddle.Height));
    canvas.Save();
    canvas.Translate(area.Left, area.Top);
    canvas.Scale(scale, scale);
    var page = new SkRect { Right = fiddle.Width, Bottom = fiddle.Height };
    canvas.ClipRect(page);
    canvas.Clear(SkColors.White);
    fiddle.Draw(canvas);
    canvas.Restore();
    canvas.DrawRect(new SkRect { Left = area.Left - 1, Top = area.Top - 1, Right = area.Left + fiddle.Width * scale + 1, Bottom = area.Top + fiddle.Height * scale + 1 }, frame);
    context.FlushAndSubmit(surfaceGl, GrSyncCpu.No);
    SDL.GLSwapWindow(window);
}
surfaceGl?.Dispose();
SDL.GLDestroyContext(gl);
SDL.DestroyWindow(window);
SDL.Quit();
