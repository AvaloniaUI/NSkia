using Avalonia.NSkia.Gpu.Ganesh;
using Avalonia.NSkia.Gpu.Graphite;
using Avalonia.NSkia.Tests;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
[assembly: AssemblyFixture(typeof(Avalonia.NSkia.Gpu.Tests.BackendsCleanup))]

namespace Avalonia.NSkia.Gpu.Tests;

/// <summary>Creates each headless backend once. Without a backend, tests skip locally and fail when CI=true.</summary>
public static class Backends
{
    static readonly Lazy<(HeadlessGL? Gl, string Reason)> s_gl = new(() => (HeadlessGL.TryCreate(out var r), r));
    static readonly Lazy<(HeadlessVulkan? Vk, string Reason)> s_vk = new(() => (HeadlessVulkan.TryCreate(out var r), r));
    static readonly Lazy<(HeadlessMetal? Mtl, string Reason)> s_mtl = new(() => (HeadlessMetal.TryCreate(out var r), r));
    static readonly Lazy<(HeadlessD3D? D3D, string Reason)> s_d3d = new(() => (HeadlessD3D.TryCreate(out var r), r));

    /// <summary>A Direct3D 12 device on WARP. Off Windows the Direct3D tests skip, also when CI=true.</summary>
    public static HeadlessD3D D3D
    {
        get
        {
            var (d3d, reason) = s_d3d.Value;
            if (!OperatingSystem.IsWindows()) Assert.Skip(reason);
            if (d3d == null) Unavailable("Direct3D 12", reason);
            return d3d!;
        }
    }

    static GrDirectContext? s_d3dGanesh;

    public static GrDirectContext D3DGanesh
    {
        get
        {
            if (s_d3dGanesh != null) return s_d3dGanesh;
            var d3d = D3D;
            using var backend = new GrD3DBackendContext { Adapter = d3d.Adapter, Device = d3d.Device, Queue = d3d.Queue };
            return s_d3dGanesh = GrDirectContexts.MakeD3D(backend) ?? throw new InvalidOperationException("GrDirectContexts::MakeD3D failed");
        }
    }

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

    /// <summary>The Metal device and queue. Off macOS the Metal tests skip, also when CI=true.</summary>
    public static HeadlessMetal Metal
    {
        get
        {
            var (mtl, reason) = s_mtl.Value;
            if (!OperatingSystem.IsMacOS()) Assert.Skip(reason);
            if (mtl == null) Unavailable("Metal", reason);
            return mtl!;
        }
    }

    static GrDirectContext? s_mtlGanesh;

    public static GrDirectContext MetalGanesh => s_mtlGanesh ??= GrDirectContexts.MakeMetal(Metal.Device, Metal.Queue) ?? throw new InvalidOperationException("GrDirectContexts::MakeMetal failed");

    static Context? s_mtlGraphite;

    public static Context MetalGraphite
    {
        get
        {
            if (s_mtlGraphite != null) return s_mtlGraphite;
            using var options = new ContextOptions();
            return s_mtlGraphite = ContextFactory.MakeMetal(Metal.Device, Metal.Queue, options) ?? throw new InvalidOperationException("ContextFactory::MakeMetal failed");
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
        if (s_mtlGraphite != null)
        {
            using (var sync = new SubmitInfo(SyncToCpu.Yes)) s_mtlGraphite.Submit(sync);
            s_mtlGraphite.Dispose();
            s_mtlGraphite = null;
        }
        if (s_mtlGanesh != null)
        {
            s_mtlGanesh.FlushAndSubmit(GrSyncCpu.Yes);
            s_mtlGanesh.Dispose();
            s_mtlGanesh = null;
        }
        if (s_mtl.IsValueCreated) s_mtl.Value.Mtl?.Dispose();
        if (s_d3dGanesh != null)
        {
            s_d3dGanesh.FlushAndSubmit(GrSyncCpu.Yes);
            s_d3dGanesh.Dispose();
            s_d3dGanesh = null;
        }
        if (s_d3d.IsValueCreated) s_d3d.Value.D3D?.Dispose();
        if (s_vk.IsValueCreated) s_vk.Value.Vk?.Dispose();
        if (s_gl.IsValueCreated && s_gl.Value.Gl is { } gl)
        {
            gl.MakeCurrent();
            Gc.Full();
            Avalonia.NSkia.Runtime.ReleaseQueue.Drain();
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
    public void Ganesh_Metal_matches_raster_golden(string name) => RunGanesh(Backends.MetalGanesh, Scenes.Get(name));

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Ganesh_Direct3D_matches_raster_golden(string name) => RunGanesh(Backends.D3DGanesh, Scenes.Get(name));

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Graphite_Vulkan_matches_raster_golden(string name) => RunGraphite(Backends.Graphite, Scenes.Get(name));

    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Graphite_Metal_matches_raster_golden(string name) => RunGraphite(Backends.MetalGraphite, Scenes.Get(name));

    static void RunGraphite(Context context, Scene scene)
    {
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

/// <summary>Resource cleanup with TimeSpan durations, and asynchronous readback through a callback.</summary>
public class GpuResourceTests
{
    [Fact]
    public void Ganesh_cleanup_takes_time_spans()
    {
        var context = Backends.GL.DirectContext;
        context.PerformDeferredCleanup(TimeSpan.FromMilliseconds(5));
        context.PurgeResourcesNotUsedInMs(TimeSpan.Zero);
    }

    sealed class UploadingImageProvider : ManagedImageProvider
    {
        public int Calls;

        protected override SkImage? FindOrCreate(Recorder? recorder, SkImage? image, SkImage.RequiredProperties requiredProperties)
        {
            Calls++;
            return SkImages.TextureFromImage(recorder, image, requiredProperties);
        }
    }

    [Fact]
    public void Graphite_draws_raster_images_through_a_csharp_image_provider()
    {
        var context = Backends.Graphite;
        var provider = new UploadingImageProvider();
        using var options = new RecorderOptions { ImageProvider = provider.Native };
        using var recorder = context.MakeRecorder(options) ?? throw new InvalidOperationException();
        provider.Dispose();
        using var raster = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(8, 8)) ?? throw new InvalidOperationException();
        raster.Canvas.Clear(SkColor.FromRgb(0, 0, 255));
        using var image = raster.MakeImageSnapshot() ?? throw new InvalidOperationException();
        var info = SkImageInfo.MakeN32Premul(8, 8, SkColorSpace.SRGB);
        using var surface = SkSurfaces.RenderTarget(recorder, info) ?? throw new InvalidOperationException();
        surface.Canvas.DrawImage(image, 0, 0);
        using var recording = recorder.Snap() ?? throw new InvalidOperationException();
        using var insert = new InsertRecordingInfo { Recording = recording };
        context.InsertRecording(insert);
        var readInfo = new SkImageInfo(8, 8, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var pixels = new byte[8 * 8 * 4];
        Assert.True(context.ReadPixels(surface, readInfo, pixels, 32));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixels[..4]);
        Assert.Equal(1, provider.Calls);
    }

    [Fact]
    public unsafe void Graphite_lcd_text_matches_ganesh()
    {
        const int w = 400, h = 120;
        using var face = SkFontMgr.Default.MakeFromData(SkData.MakeFromFileName(Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", "DejaVuSans.ttf"))!)!;
        void Draw(SkCanvas canvas)
        {
            canvas.Clear(SkColor.FromRgb(255, 255, 255));
            using var paint = new SkPaint { Color = SkColor.FromRgb(0x5c, 0x5c, 0x5c), AntiAlias = true };
            var y = 14.37f;
            foreach (var size in new[] { 11f, 12f, 13f, 14f })
            {
                using var font = new SkFont(face, size) { Subpixel = true, Hinting = SkFontHinting.Full };
                font.SetEdging(SkFont.Edging.SubpixelAntiAlias);
                const string text = "check boxes, items, a drop-down list of options";
                var glyphs = new ushort[text.Length];
                font.TextToGlyphs(System.Text.Encoding.UTF8.GetBytes(text), SkTextEncoding.UTF8, glyphs);
                var widths = new float[glyphs.Length];
                font.GetWidths(glyphs, widths);
                var pos = new SkPoint[glyphs.Length];
                for (float x = 0, g = 0; g < glyphs.Length; x += widths[(int)g], g++)
                    pos[(int)g] = new SkPoint { X = x };
                using var blob = SkTextBlob.MakeFromPosGlyphs(glyphs, pos, font)!;
                canvas.DrawTextBlob(blob, 3.3f, y, paint);
                y += size + 3.41f;
            }
        }

        var props = new SkSurfaceProps(0, SkPixelGeometry.RGB_H);
        var info = new SkImageInfo(w, h, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var ganesh = Backends.VulkanGanesh;
        using var gs = SkSurfaces.RenderTarget(ganesh, Budgeted.No, info, 0, props)!;
        Draw(gs.Canvas);
        ganesh.FlushAndSubmit(gs, GrSyncCpu.Yes);
        var expected = new byte[w * h * 4];
        fixed (byte* p = expected) Assert.True(gs.ReadPixels(info, (nint)p, w * 4, 0, 0));

        var graphite = Backends.Graphite;
        using var recorder = graphite.MakeRecorder()!;
        using var ts = SkSurfaces.RenderTarget(recorder, info, Mipmapped.No, props)!;
        Draw(ts.Canvas);
        using (var recording = recorder.Snap()!)
        using (var insert = new InsertRecordingInfo { Recording = recording })
            graphite.InsertRecording(insert);
        var actual = new byte[w * h * 4];
        Assert.True(graphite.ReadPixels(ts, info, actual, w * 4));

        // Without dual-source blending, Graphite reads the destination and drops ink at glyph edges on some GPUs.
        var missing = 0;
        for (var i = 0; i < expected.Length; i += 4)
            if (expected[i] + expected[i + 1] + expected[i + 2] < 510 && actual[i] + actual[i + 1] + actual[i + 2] > 705)
                missing++;
        Assert.Equal(0, missing);
    }

    [Fact]
    public unsafe void Vulkan_extensions_keep_the_supported_requested_ones()
    {
        var vulkan = Backends.Vulkan;
        var backend = vulkan.BackendContext;
        using var extensions = new Avalonia.NSkia.Gpu.Vulkan.VulkanExtensions();
        extensions.Init(vulkan.ProcAddr, static (procs, name, instance, device) => device != 0
                ? ((delegate* unmanaged<nint, nint, nint>)procs.Device)(device, name)
                : ((delegate* unmanaged<nint, nint, nint>)procs.Instance)(instance, name),
            backend.Instance, backend.PhysicalDevice, [], ["VK_KHR_maintenance1", "VK_NSKIA_not_an_extension"]);
        Assert.True(extensions.HasExtension("VK_KHR_maintenance1", 1));
        Assert.False(extensions.HasExtension("VK_NSKIA_not_an_extension", 1));
    }

    [Fact]
    public void Graphite_cleanup_takes_time_spans()
    {
        var context = Backends.Graphite;
        context.PerformDeferredCleanup(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(2));
        context.PerformDeferredCleanup(TimeSpan.Zero);
    }

    [Fact]
    public void Graphite_precompiles_pipelines_for_paint_options()
    {
        var context = Backends.Graphite;
        using var precompile = context.MakePrecompileContext() ?? throw new InvalidOperationException("makePrecompileContext failed");
        using var options = new PaintOptions();
        using var color = PrecompileShaders.Color() ?? throw new InvalidOperationException();
        options.SetShaders([color]);
        Assert.Single(options.GetShaders());
        using var pass = new RenderPassProperties();
        Precompile.Pipelines(precompile, options, DrawTypeFlags.SimpleShape, [pass]);
    }

    sealed class OneTexture(BackendTexture texture) : PromiseTextureSource
    {
        public int Fulfilled, TexturesReleased, ImagesReleased;

        protected override BackendTexture? Fulfill(int plane)
        {
            Fulfilled++;
            return texture;
        }

        protected override void TextureReleased(BackendTexture released) => TexturesReleased++;

        protected override void ImageReleased() => ImagesReleased++;
    }

    [Fact]
    public unsafe void Graphite_promise_image_fulfills_from_csharp()
    {
        var context = Backends.Graphite;
        using var recorder = context.MakeRecorder() ?? throw new InvalidOperationException();
        // VK_FORMAT_R8G8B8A8_UNORM, optimal tiling, sampled and transfer usage, exclusive sharing, color aspect.
        using var vk = new VulkanTextureInfo(1, Mipmapped.No, 0, 37, 0, 0x7, 0, 1, new Avalonia.NSkia.Gpu.Vulkan.VulkanYcbcrConversionInfo());
        using var info = TextureInfos.MakeVulkan(vk);
        using var texture = recorder.CreateBackendTexture(new SkISize { Width = 8, Height = 8 }, info);
        Assert.True(texture.IsValid);
        var red = new uint[64];
        Array.Fill(red, 0xFF0000FFu);
        fixed (uint* p = red)
        {
            var pixmap = new SkPixmap(new SkImageInfo(8, 8, SkColorType.RGBA_8888, SkAlphaType.Premul, null), (nint)p, 32);
            Assert.True(recorder.UpdateBackendTexture(texture, pixmap, 1));
        }
        var source = new OneTexture(texture);
        using (var image = SkImages.PromiseTextureFrom(recorder, new SkISize { Width = 8, Height = 8 }, info,
                   new SkColorInfo(SkColorType.RGBA_8888, SkAlphaType.Premul, null), Origin.TopLeft, Avalonia.NSkia.Gpu.Graphite.Volatile.No, source)
               ?? throw new InvalidOperationException("PromiseTextureFrom failed"))
        {
            var target = SkImageInfo.MakeN32Premul(8, 8);
            using var surface = SkSurfaces.RenderTarget(recorder, target) ?? throw new InvalidOperationException();
            surface.Canvas.DrawImage(image, 0, 0);
            using var recording = recorder.Snap() ?? throw new InvalidOperationException();
            using var insert = new InsertRecordingInfo { Recording = recording };
            context.InsertRecording(insert);
            using (var sync = new SubmitInfo(SyncToCpu.Yes)) context.Submit(sync);
            var readInfo = new SkImageInfo(8, 8, SkColorType.RGBA_8888, SkAlphaType.Premul, null);
            var pixels = new byte[256];
            Assert.True(context.ReadPixels(surface, readInfo, pixels, 32));
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixels[..4]);
        }
        Gc.Full();
        using (var sync = new SubmitInfo(SyncToCpu.Yes)) context.Submit(sync);
        Assert.Equal(1, source.Fulfilled);
        Assert.Equal(1, source.ImagesReleased);
        context.DeleteBackendTexture(texture);
    }

    [Fact]
    public void Ganesh_async_readback_calls_back_after_submit()
    {
        var context = Backends.GL.DirectContext;
        using var surface = SkSurfaces.RenderTarget(context, Budgeted.Yes, SkImageInfo.MakeN32Premul(16, 16)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(255, 0, 0));
        var info = new SkImageInfo(16, 16, SkColorType.RGBA_8888, SkAlphaType.Premul, null);
        byte[]? pixel = null;
        surface.AsyncRescaleAndReadPixels(info, new SkIRect { Right = 16, Bottom = 16 }, SkImage.RescaleGamma.Src, SkImage.RescaleMode.Nearest, 0,
            (_, result) =>
            {
                using (result)
                {
                    if (result == null) return;
                    unsafe { pixel = new ReadOnlySpan<byte>((void*)result.Data(0), 4).ToArray(); }
                }
            });
        context.Submit(GrSyncCpu.Yes);
        context.CheckAsyncWorkCompletion();
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixel);
    }
}

/// <summary>Surfaces on Metal textures that the application owns, as a windowing layer draws into its drawables.</summary>
public class MetalTextureTests
{
    const int Size = 64;

    static void AssertBlueSquare(SkSurface surface, Action submit)
    {
        using var paint = new SkPaint { Color = SkColor.FromRgb(0, 0, 255) };
        surface.Canvas.Clear(SkColor.FromRgb(255, 255, 255));
        surface.Canvas.DrawRect(new SkRect { Left = 16, Top = 16, Right = 48, Bottom = 48 }, paint);
        submit();
        var info = new SkImageInfo(Size, Size, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var pixels = new byte[Size * Size * 4];
        unsafe
        {
            fixed (byte* p = pixels) Assert.True(surface.ReadPixels(info, (nint)p, Size * 4, 0, 0));
        }
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, pixels[..4]);
        var center = (32 * Size + 32) * 4;
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixels[center..(center + 4)]);
    }

    [Fact]
    public void Ganesh_wraps_a_Metal_texture_as_a_render_target()
    {
        var metal = Backends.Metal;
        var context = Backends.MetalGanesh;
        var texture = metal.NewRenderTexture(Size, Size);
        Assert.NotEqual(0, texture);
        try
        {
            using var target = GrBackendRenderTargets.MakeMtl(Size, Size, texture);
            Assert.True(target.IsValid);
            using var surface = SkSurfaces.WrapBackendRenderTarget(context, target, GrSurfaceOrigin.TopLeft, SkColorType.BGRA_8888, null, null)
                ?? throw new InvalidOperationException("WrapBackendRenderTarget failed");
            AssertBlueSquare(surface, () => context.FlushAndSubmit(surface, GrSyncCpu.Yes));
        }
        finally
        {
            HeadlessMetal.Release(texture);
        }
    }

    [Fact]
    public void Generated_Metal_backend_context_makes_a_context()
    {
        var metal = Backends.Metal;
        using var backend = new GrMtlBackendContext { Device = metal.Device, Queue = metal.Queue };
        Assert.Equal(metal.Device, backend.Device);
        using var context = GrDirectContexts.MakeMetal(backend) ?? throw new InvalidOperationException();
        using var surface = SkSurfaces.RenderTarget(context, Budgeted.No, SkImageInfo.MakeN32Premul(4, 4)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(0, 255, 0));
        context.FlushAndSubmit(surface, GrSyncCpu.Yes);
        var pixels = new byte[64];
        unsafe
        {
            fixed (byte* p = pixels)
                Assert.True(surface.ReadPixels(new SkImageInfo(4, 4, SkColorType.RGBA_8888, SkAlphaType.Premul, null), (nint)p, 16, 0, 0));
        }
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, pixels[..4]);
    }

    [Fact]
    public void Ganesh_wraps_a_Metal_texture_as_a_backend_texture()
    {
        var metal = Backends.Metal;
        var context = Backends.MetalGanesh;
        var texture = metal.NewRenderTexture(Size, Size);
        try
        {
            using var backend = GrBackendTextures.MakeMtl(Size, Size, Mipmapped.No, texture);
            Assert.True(backend.IsValid);
            using var format = GrBackendFormats.MakeMtl(HeadlessMetal.PixelFormatBgra8Unorm);
            Assert.True(format.IsValid);
            using var surface = SkSurfaces.WrapBackendTexture(context, backend, GrSurfaceOrigin.TopLeft, 1, SkColorType.BGRA_8888, null, null)
                ?? throw new InvalidOperationException("WrapBackendTexture failed");
            AssertBlueSquare(surface, () => context.FlushAndSubmit(surface, GrSyncCpu.Yes));
        }
        finally
        {
            HeadlessMetal.Release(texture);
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
