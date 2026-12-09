using System.Runtime.InteropServices;
using Avalonia.NSkia.Gpu.Ganesh;

namespace Avalonia.NSkia.Gpu.Tests;

/// <summary>
/// A GL context without a window: EGL with the Mesa surfaceless platform. test-headless.sh selects llvmpipe.
/// Desktop GL on x64, GLES on arm64 (the arm64 Skia build only accepts GLES).
/// </summary>
public sealed unsafe partial class HeadlessGL : IDisposable
{
    const string Egl = "libEGL.so.1";
    const int EGL_PLATFORM_SURFACELESS_MESA = 0x31DD;
    const int EGL_NONE = 0x3038;
    const int EGL_RENDERABLE_TYPE = 0x3040;
    const int EGL_OPENGL_BIT = 0x0008;
    const int EGL_OPENGL_ES3_BIT = 0x0040;
    const int EGL_SURFACE_TYPE = 0x3033;
    const int EGL_PBUFFER_BIT = 0x0001;
    const int EGL_OPENGL_API = 0x30A2;
    const int EGL_OPENGL_ES_API = 0x30A0;
    const int EGL_CONTEXT_MAJOR_VERSION = 0x3098;

    [LibraryImport(Egl)] private static partial nint eglGetPlatformDisplay(int platform, nint nativeDisplay, nint* attribs);
    [LibraryImport(Egl)] private static partial int eglInitialize(nint display, int* major, int* minor);
    [LibraryImport(Egl)] private static partial int eglBindAPI(int api);
    [LibraryImport(Egl)] private static partial int eglChooseConfig(nint display, int* attribs, nint* configs, int size, int* count);
    [LibraryImport(Egl)] private static partial nint eglCreateContext(nint display, nint config, nint share, int* attribs);
    [LibraryImport(Egl)] private static partial int eglMakeCurrent(nint display, nint draw, nint read, nint context);
    [LibraryImport(Egl)] private static partial int eglDestroyContext(nint display, nint context);
    [LibraryImport(Egl)] private static partial int eglTerminate(nint display);
    [LibraryImport(Egl)] private static partial nint eglGetProcAddress(byte* name);
    [LibraryImport(Egl)] private static partial int eglGetError();

    readonly nint _display;
    readonly nint _context;

    public bool IsGles { get; }
    public GrDirectContext DirectContext { get; }

    HeadlessGL(nint display, nint context, bool gles, GrDirectContext direct)
    {
        _display = display;
        _context = context;
        IsGles = gles;
        DirectContext = direct;
    }

    public static HeadlessGL? TryCreate(out string reason)
    {
        try
        {
            var display = eglGetPlatformDisplay(EGL_PLATFORM_SURFACELESS_MESA, 0, null);
            if (display == 0) { reason = "no surfaceless EGL display"; return null; }
            int major, minor;
            if (eglInitialize(display, &major, &minor) == 0) { reason = $"eglInitialize failed 0x{eglGetError():X}"; return null; }
            var gles = RuntimeInformation.OSArchitecture == Architecture.Arm64;
            eglBindAPI(gles ? EGL_OPENGL_ES_API : EGL_OPENGL_API);
            var attribs = stackalloc int[] { EGL_SURFACE_TYPE, EGL_PBUFFER_BIT, EGL_RENDERABLE_TYPE, gles ? EGL_OPENGL_ES3_BIT : EGL_OPENGL_BIT, EGL_NONE };
            nint config;
            int count;
            if (eglChooseConfig(display, attribs, &config, 1, &count) == 0 || count == 0) { reason = "no EGL config"; return null; }
            var ctxAttribs = stackalloc int[] { EGL_CONTEXT_MAJOR_VERSION, 3, EGL_NONE };
            var context = eglCreateContext(display, config, 0, gles ? ctxAttribs : null);
            if (context == 0) { reason = $"eglCreateContext failed 0x{eglGetError():X}"; return null; }
            if (eglMakeCurrent(display, 0, 0, context) == 0) { reason = $"eglMakeCurrent failed 0x{eglGetError():X}"; return null; }

            using var glInterface = GrGLInterface.Create(static name =>
            {
                var bytes = System.Text.Encoding.ASCII.GetBytes(name + "\0");
                fixed (byte* p = bytes) return eglGetProcAddress(p);
            });
            if (glInterface == null) { reason = "GrGLMakeAssembledInterface failed"; return null; }
            var direct = GrDirectContexts.MakeGL(glInterface);
            if (direct == null) { reason = "GrDirectContexts::MakeGL failed"; return null; }
            reason = "";
            return new HeadlessGL(display, context, gles, direct);
        }
        catch (DllNotFoundException e)
        {
            reason = e.Message;
            return null;
        }
    }

    public void MakeCurrent() => eglMakeCurrent(_display, 0, 0, _context);

    public void Dispose()
    {
        MakeCurrent();
        DirectContext.Dispose();
        eglMakeCurrent(_display, 0, 0, 0);
        eglDestroyContext(_display, _context);
        eglTerminate(_display);
    }
}
