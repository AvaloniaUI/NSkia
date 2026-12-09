using Avalonia.NSkia.Gpu;
using Avalonia.NSkia.Gpu.Ganesh;
using SDL3;

namespace Avalonia.NSkia.Samples.Sdl;

/// <summary>Ganesh GL: an SDL GL context, an interface from SDL_GL_GetProcAddress, and the window's framebuffer 0.</summary>
sealed class GlBackend : IWindowBackend
{
    nint _window;
    nint _glContext;
    GrDirectContext? _context;
    SkSurface? _surface;
    int _width, _height;

    public string Name => "Ganesh GL";

    public void Initialize(nint window)
    {
        _window = window;
        SDL.GLSetAttribute(SDL.GLAttr.StencilSize, 8);
        _glContext = SDL.GLCreateContext(window);
        if (_glContext == 0) throw new InvalidOperationException("SDL_GL_CreateContext: " + SDL.GetError());
        SDL.GLMakeCurrent(window, _glContext);
        SDL.GLSetSwapInterval(1);
        using var glInterface = GrGLInterface.Create(name => SDL.GLGetProcAddress(name)) ?? throw new InvalidOperationException("GrGLInterface");
        _context = GrDirectContexts.MakeGL(glInterface) ?? throw new InvalidOperationException("GrDirectContexts.MakeGL");
    }

    public void Resize()
    {
        _surface?.Dispose();
        _surface = null;
    }

    public void DrawFrame(int width, int height, Action<SkCanvas> draw)
    {
        if (_surface == null || width != _width || height != _height)
        {
            _surface?.Dispose();
            var info = new GrGLFramebufferInfo { FBOID = 0, Format = 0x8058 };
            using var target = GrBackendRenderTargets.MakeGL(width, height, 0, 8, info);
            _surface = SkSurfaces.WrapBackendRenderTarget(_context, target, GrSurfaceOrigin.BottomLeft, SkColorType.RGBA_8888, null, null)
                       ?? throw new InvalidOperationException("WrapBackendRenderTarget");
            (_width, _height) = (width, height);
        }
        draw(_surface.Canvas);
        _context!.FlushAndSubmit(_surface, GrSyncCpu.No);
        SDL.GLSwapWindow(_window);
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _context?.Dispose();
        SDL.GLDestroyContext(_glContext);
    }
}
