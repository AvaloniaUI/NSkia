using NSkia.Gpu.Ganesh;
using NSkia.Gpu.Graphite;
using NSkia.Tests;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
[assembly: AssemblyFixture(typeof(NSkia.Gpu.Tests.BackendsCleanup))]

namespace NSkia.Gpu.Tests;

/// <summary>Creates each headless backend once. Without a backend, tests skip locally and fail when CI=true.</summary>
public static class Backends
{
    static readonly Lazy<(HeadlessGL? Gl, string Reason)> s_gl = new(() => (HeadlessGL.TryCreate(out var r), r));
    static readonly Lazy<(HeadlessVulkan? Vk, string Reason)> s_vk = new(() => (HeadlessVulkan.TryCreate(out var r), r));

    static void Unavailable(string backend, string reason)
    {
        if (Environment.GetEnvironmentVariable("CI") == "true") Assert.Fail($"{backend} is not available: {reason}");
        Assert.Skip($"{backend} is not available: {reason} (run ./test-headless.sh)");
    }

    public static HeadlessGL GL
    {
        get
        {
            var (gl, reason) = s_gl.Value;
            if (gl == null) Unavailable("EGL/GL", reason);
            gl!.MakeCurrent();
            return gl;
        }
    }

    public static HeadlessVulkan Vulkan
    {
        get
        {
            var (vk, reason) = s_vk.Value;
            if (vk == null) Unavailable("Vulkan", reason);
            return vk!;
        }
    }

    static GrDirectContext? s_vkGanesh;

    public static GrDirectContext VulkanGanesh => s_vkGanesh ??= GrDirectContexts.MakeVulkan(Vulkan.BackendContext) ?? throw new InvalidOperationException("GrDirectContexts::MakeVulkan failed");

    static Context? s_graphite;

    /// <summary>Releases finalized wrappers while their contexts still exist, then destroys the contexts and devices.</summary>
    public static void Shutdown()
    {
        Gc.Full();
        if (s_graphite != null)
        {
            using (var sync = new SubmitInfo(SyncToCpu.Yes)) s_graphite.Submit(sync);
            s_graphite.Dispose();
            s_graphite = null;
        }
        if (s_vkGanesh != null)
        {
            s_vkGanesh.FlushAndSubmit(GrSyncCpu.Yes);
            s_vkGanesh.Dispose();
            s_vkGanesh = null;
        }
        if (s_vk.IsValueCreated) s_vk.Value.Vk?.Dispose();
        if (s_gl.IsValueCreated && s_gl.Value.Gl is { } gl)
        {
            gl.MakeCurrent();
            Gc.Full();
            NSkia.Runtime.ReleaseQueue.Drain();
            gl.Dispose();
        }
    }

    public static Context Graphite
    {
        get
        {
            if (s_graphite != null) return s_graphite;
            using var options = new ContextOptions();
            return s_graphite = ContextFactory.MakeVulkan(Vulkan.BackendContext, options) ?? throw new InvalidOperationException("ContextFactory::MakeVulkan failed");
        }
    }
}

/// <summary>Destroys the shared backends after the last test, so no GPU resource outlives its context.</summary>
public sealed class BackendsCleanup : IDisposable
{
    public void Dispose() => Backends.Shutdown();
}

/// <summary>GPU goldens: the raster scenes and goldens, with GPU tolerances.</summary>
public class GpuGoldenTests
{
    const int Tolerance = 12;
    const double Fraction = 0.03;

    static SkImage ReadBack(SkSurface surface, int width, int height)
    {
        var info = new SkImageInfo(width, height, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var bitmap = new byte[width * height * 4];
        unsafe
        {
            fixed (byte* p = bitmap)
            {
                Assert.True(surface.ReadPixels(info, (nint)p, (nuint)(width * 4), 0, 0));
                return SkImages.RasterFromPixmapCopy(new SkPixmap(info, (nint)p, (nuint)(width * 4))) ?? throw new InvalidOperationException();
            }
        }
    }

    static void RunGanesh(GrDirectContext context, Scene scene)
    {
        var info = SkImageInfo.MakeN32Premul(scene.Width, scene.Height, SkColorSpace.SRGB);
        using var surface = SkSurfaces.RenderTarget(context, Budgeted.Yes, info) ?? throw new InvalidOperationException("RenderTarget failed");
        scene.Draw(surface.Canvas);
        context.FlushAndSubmit(surface, GrSyncCpu.Yes);
        using var image = ReadBack(surface, scene.Width, scene.Height);
        Golden.AssertMatches("raster_" + scene.Name, image, Tolerance, Fraction);
    }

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Ganesh_GL_matches_raster_golden(string name) => RunGanesh(Backends.GL.DirectContext, Scenes.Get(name));

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Ganesh_Vulkan_matches_raster_golden(string name) => RunGanesh(Backends.VulkanGanesh, Scenes.Get(name));

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Graphite_Vulkan_matches_raster_golden(string name)
    {
        var scene = Scenes.Get(name);
        var context = Backends.Graphite;
        using var recorder = context.MakeRecorder() ?? throw new InvalidOperationException("makeRecorder failed");
        var info = SkImageInfo.MakeN32Premul(scene.Width, scene.Height, SkColorSpace.SRGB);
        using var surface = SkSurfaces.RenderTarget(recorder, info) ?? throw new InvalidOperationException("RenderTarget failed");
        scene.Draw(surface.Canvas);
        using var recording = recorder.Snap() ?? throw new InvalidOperationException("snap failed");
        using var insert = new InsertRecordingInfo { Recording = recording };
        context.InsertRecording(insert);
        context.Submit();
        var readInfo = new SkImageInfo(scene.Width, scene.Height, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var pixels = new byte[scene.Width * scene.Height * 4];
        Assert.True(context.ReadPixels(surface, readInfo, pixels, (nuint)(scene.Width * 4)));
        unsafe
        {
            fixed (byte* p = pixels)
            {
                using var image = SkImages.RasterFromPixmapCopy(new SkPixmap(readInfo, (nint)p, (nuint)(scene.Width * 4)))!;
                Golden.AssertMatches("raster_" + scene.Name, image, Tolerance, Fraction);
            }
        }
    }
}

/// <summary>A Ganesh GL frame with reused objects allocates nothing.</summary>
public class GpuAllocationTests
{
    [Fact]
    public void Ganesh_GL_frame_with_reused_objects()
    {
        var gl = Backends.GL;
        var context = gl.DirectContext;
        using var surface = SkSurfaces.RenderTarget(context, Budgeted.Yes, SkImageInfo.MakeN32Premul(64, 64)) ?? throw new InvalidOperationException();
        using var paint = new SkPaint { AntiAlias = true };
        var rect = new SkRect { Left = 4, Top = 4, Right = 50, Bottom = 50 };
        void Frame()
        {
            var canvas = surface.Canvas;
            canvas.Clear(SkColor.FromRgb(255, 255, 255));
            paint.Color = SkColor.FromRgb(0, 128, 255);
            canvas.DrawRect(rect, paint);
            canvas.DrawCircle(32, 32, 12, paint);
            context.FlushAndSubmit(surface, GrSyncCpu.No);
        }
        for (var i = 0; i < 20; i++) Frame();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) Frame();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"allocated {allocated} bytes");
    }

    [Fact]
    public void Gpu_context_switches_the_release_queue_to_queuing()
    {
        _ = Backends.GL;
        Assert.False(Runtime.ReleaseQueue.IsPassThrough);
    }
}
