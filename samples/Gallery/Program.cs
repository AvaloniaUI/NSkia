using System.Diagnostics;
using Avalonia.NSkia;
using Avalonia.NSkia.Gallery;
using Avalonia.NSkia.Gpu;
using Avalonia.NSkia.Gpu.Ganesh;
using SDL3;

// The gallery on Linux, Windows and macOS (Gallery.Core draws the pages).
//   dotnet run --project samples/Gallery                 SDL3 window with GL (Left/Right or 1-3 switch pages)
//   dotnet run --project samples/Gallery -- --headless [dir]   writes one PNG per page
var headless = args.Contains("--headless");
var outDir = args.SkipWhile(a => a != "--headless").Skip(1).FirstOrDefault() ?? ".";

using var gallery = new GalleryScene();
if (headless)
{
    Directory.CreateDirectory(outDir);
    for (var page = 0; page < GalleryScene.PageCount; page++)
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(960, 640, SkColorSpace.SRGB))!;
        gallery.Draw(surface.Canvas, page, 960, 640, seconds: 0.75);
        var path = Path.Combine(outDir, $"gallery_{page}_{GalleryScene.PageNames[page]}.png");
        using var image = surface.MakeImageSnapshot()!;
        using var options = new SkPngEncoder.Options();
        using var png = SkPngEncoder.Encode(null, image, options)!;
        File.WriteAllBytes(path, png.ByteSpan);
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
            if (key == SDL.Keycode.Right) current = GalleryScene.Next(current);
            else if (key == SDL.Keycode.Left) current = GalleryScene.Previous(current);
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
