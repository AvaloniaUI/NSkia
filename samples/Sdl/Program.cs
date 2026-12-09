using System.Diagnostics;
using Avalonia.NSkia;
using Avalonia.NSkia.Samples.Sdl;
using SDL3;

// An SDL3 window that draws with Ganesh GL, Ganesh Vulkan or Graphite Vulkan.
//   dotnet run --project samples/Sdl -- --backend gl|vulkan|graphite [--frames N]
var backendName = "gl";
var maxFrames = long.MaxValue;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--backend") backendName = args[++i];
    else if (args[i] == "--frames") maxFrames = long.Parse(args[++i]);
}

if (!SDL.Init(SDL.InitFlags.Video)) throw new InvalidOperationException("SDL_Init: " + SDL.GetError());
IWindowBackend backend = backendName switch
{
    "gl" => new GlBackend(),
    "vulkan" => new VulkanBackend(graphite: false),
    "graphite" => new VulkanBackend(graphite: true),
    _ => throw new ArgumentException($"Unknown backend {backendName}; use gl, vulkan or graphite"),
};
var flags = SDL.WindowFlags.Resizable | (backendName == "gl" ? SDL.WindowFlags.OpenGL : SDL.WindowFlags.Vulkan);
var window = SDL.CreateWindow($"NSkia ({backend.Name})", 960, 640, flags);
if (window == 0) throw new InvalidOperationException("SDL_CreateWindow: " + SDL.GetError());
backend.Initialize(window);

var scene = new AnimatedScene();
var clock = Stopwatch.StartNew();
var last = clock.Elapsed;
var running = true;
for (long frame = 0; running && frame < maxFrames; frame++)
{
    while (SDL.PollEvent(out var e))
    {
        if ((SDL.EventType)e.Type is SDL.EventType.Quit or SDL.EventType.WindowCloseRequested) running = false;
        if ((SDL.EventType)e.Type is SDL.EventType.WindowPixelSizeChanged) backend.Resize();
    }
    var now = clock.Elapsed;
    var frameMs = (now - last).TotalMilliseconds;
    last = now;
    SDL.GetWindowSizeInPixels(window, out var w, out var h);
    if (w <= 0 || h <= 0) continue;
    backend.DrawFrame(w, h, canvas => scene.Draw(canvas, w, h, now.TotalSeconds, frameMs, backend.Name));
}

backend.Dispose();
SDL.DestroyWindow(window);
SDL.Quit();
Console.WriteLine($"{backend.Name}: done");

namespace Avalonia.NSkia.Samples.Sdl
{
    interface IWindowBackend : IDisposable
    {
        string Name { get; }
        void Initialize(nint window);
        void Resize();
        void DrawFrame(int width, int height, Action<SkCanvas> draw);
    }

    /// <summary>Animated shapes, text and a frame-time overlay. Reuses its paints and fonts across frames.</summary>
    sealed class AnimatedScene
    {
        readonly SkPaint _paint = new() { AntiAlias = true };
        readonly SkFont _font = new(SkTypeface.Default, 18);
        readonly SkFont _big = new(SkTypeface.Default, 48);
        readonly SkShader _gradient = new();
        double _smoothedMs = 16;

        public void Draw(SkCanvas canvas, int width, int height, double t, double frameMs, string backend)
        {
            canvas.Clear(SkColor.FromRgb(24, 26, 32));
            SkShaders.LinearGradientInto(_gradient, new SkPoint(), new SkPoint { X = width, Y = height },
                [SkColor.FromRgb(0x1E, 0x88, 0xE5), SkColor.FromRgb(0x8E, 0x24, 0xAA)], [], SkTileMode.Clamp);
            _paint.Shader = _gradient;
            canvas.DrawRect(new SkRect { Left = 0, Top = 0, Right = width, Bottom = 80 }, _paint);
            _paint.Shader = null;

            for (var i = 0; i < 12; i++)
            {
                var a = t * 0.8 + i * Math.PI / 6;
                var x = (float)(width / 2 + Math.Cos(a) * width * 0.3);
                var y = (float)(height / 2 + 40 + Math.Sin(a * 1.3) * height * 0.25);
                _paint.Color = SkColor.FromArgb(200, (byte)(128 + 127 * Math.Sin(a)), (byte)(128 + 127 * Math.Cos(a)), 200);
                canvas.DrawCircle(x, y, 24 + 10 * (float)Math.Sin(t * 2 + i), _paint);
            }

            _paint.Color = SkColor.FromRgb(255, 255, 255);
            canvas.DrawString("NSkia", 24, 58, _big, _paint);
            _smoothedMs = _smoothedMs * 0.95 + frameMs * 0.05;
            canvas.DrawString($"{backend}  {_smoothedMs:F2} ms  {1000 / _smoothedMs:F0} fps", 24, height - 24, _font, _paint);
        }
    }
}
