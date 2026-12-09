using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Avalonia.NSkia.Runtime;

namespace Avalonia.NSkia.Tests;

/// <summary>Ownership and lifetime rules.</summary>
public class LifetimeTests
{
    [Fact]
    public void Ref_count_is_shared_while_a_paint_holds_the_shader()
    {
        using var shader = SkShaders.Color(SkColor.FromRgb(10, 20, 30)) ?? throw new InvalidOperationException();
        Assert.True(shader.IsUnique);
        var paint = new SkPaint { Shader = shader };
        Assert.False(shader.IsUnique);
        paint.Dispose();
        Assert.True(shader.IsUnique);
    }

    [Fact]
    public void Each_ref_returning_call_gets_its_own_reference()
    {
        using var shader = SkShaders.Color(SkColor.FromRgb(1, 1, 1)) ?? throw new InvalidOperationException();
        using var paint = new SkPaint { Shader = shader };
        using (var again = paint.RefShader())
        {
            Assert.NotNull(again);
            Assert.NotSame(shader, again);
            Assert.Equal(shader.RawHandle, again!.RawHandle);
        }
        paint.Shader = null;
        Assert.True(shader.IsUnique);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (SkCanvas Canvas, WeakReference Surface) CanvasOfDroppedSurface()
    {
        var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(8, 8)) ?? throw new InvalidOperationException();
        return (surface.Canvas, new WeakReference(surface));
    }

    [Fact]
    public void Borrowed_wrapper_keeps_its_parent_alive()
    {
        var (canvas, surface) = CanvasOfDroppedSurface();
        Gc.Full();
        Assert.True(surface.IsAlive);
        Assert.False(canvas.Owns);
        Assert.NotNull(canvas.Parent);
        using var paint = new SkPaint { Color = SkColor.FromRgb(255, 0, 0) };
        canvas.DrawPaint(paint);
        GC.KeepAlive(canvas);
    }

    [Fact]
    public void Disposed_wrapper_throws_ObjectDisposedException()
    {
        var paint = new SkPaint();
        paint.Dispose();
        Assert.True(paint.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => paint.AntiAlias = true);
    }

    [Fact]
    public void Empty_wrapper_passes_null_or_throws()
    {
        var shader = new SkShader();
        Assert.True(shader.IsEmpty);
        using var paint = new SkPaint { Shader = shader };
        Assert.Null(paint.Shader);
        Assert.Throws<InvalidOperationException>(() => shader.IsUnique);
    }

    [Fact]
    public void Unique_ptr_argument_consumes_the_wrapper()
    {
        var bytes = File.ReadAllBytes(Path.Combine(TestAssets.FontsDir, "DejaVuSans.ttf"));
        var stream = SkMemoryStream.MakeCopy(bytes) ?? throw new InvalidOperationException();
        using var typeface = SkFontMgr.Default.MakeFromStream(stream);
        Assert.NotNull(typeface);
        Assert.True(stream.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => stream.Handle);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void DropUndisposed()
    {
        for (var i = 0; i < 16; i++)
        {
            _ = new SkPaint();
            _ = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(4, 4));
        }
    }

    [Fact]
    public void Finalizers_release_cpu_only_types_at_once_and_queue_others()
    {
        ReleaseQueue.Drain();
        ReleaseQueue.EnableQueuing();
        try
        {
            DropUndisposed();
            Gc.Full();
            Assert.True(ReleaseQueue.PendingCount >= 16, $"pending {ReleaseQueue.PendingCount}");
            var drained = ReleaseQueue.Drain();
            Assert.True(drained >= 16);
            Assert.Equal(0, ReleaseQueue.PendingCount);
        }
        finally
        {
            ReleaseQueue.DisableQueuing();
        }
    }

    [Fact]
    public void Pass_through_mode_releases_without_queuing()
    {
        ReleaseQueue.Drain();
        Assert.True(ReleaseQueue.IsPassThrough);
        DropUndisposed();
        Gc.Full();
        Assert.Equal(0, ReleaseQueue.PendingCount);
    }

    [Fact]
    public void Owned_objects_are_deleted_when_wrappers_go_away()
    {
        if (!NativeTracking.Enabled) Assert.Skip("libnskia.so was built without NSKIA_TRACK_LIVE (./build.sh Native --track-live)");
        Gc.Full();
        ReleaseQueue.Drain();
        var before = NativeTracking.Total;
        for (var i = 0; i < 10; i++)
        {
            using var paint = new SkPaint();
            using var copy = paint.Clone();
            using var builder = new SkPathBuilder();
            using var path = builder.Detach();
        }
        DropUndisposed();
        Gc.Full();
        ReleaseQueue.Drain();
        Assert.Equal(before, NativeTracking.Total);
        Assert.Equal(0, NativeTracking.Count("SkPaint"));
    }
}

/// <summary>Interned types.</summary>
public class InterningTests
{
    [Fact]
    public void Same_native_color_space_gives_the_same_wrapper()
    {
        var a = SkColorSpace.MakeSRGB();
        var b = SkColorSpace.MakeSRGB();
        Assert.Same(a, b);
        Assert.Same(SkColorSpace.SRGB, a);
        Assert.Same(SkColorSpace.SRGBLinear, SkColorSpace.MakeSRGBLinear());
    }

    [Fact]
    public void Extra_reference_is_dropped_on_a_hit()
    {
        var custom = SkColorSpace.SRGB.MakeColorSpin() ?? throw new InvalidOperationException();
        Assert.True(custom.IsUnique);
        using (var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(4, 4, custom)) ?? throw new InvalidOperationException())
        using (var image = surface.MakeImageSnapshot() ?? throw new InvalidOperationException())
        {
            Assert.Same(custom, image.ImageInfo.ColorSpace);
            Assert.Same(custom, image.ColorSpace);
        }
        Assert.True(custom.IsUnique);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static nint MakeAndDropCustom()
    {
        var cs = SkColorSpace.SRGB.MakeColorSpin() ?? throw new InvalidOperationException();
        var h = cs.RawHandle;
        Assert.True(InternTable<SkColorSpace>.ContainsLive(h));
        return h;
    }

    [Fact]
    public void Weak_entry_is_cleared_after_collection()
    {
        var h = MakeAndDropCustom();
        Gc.Full();
        Assert.False(InternTable<SkColorSpace>.ContainsLive(h));
    }

    [Fact]
    public void Dispose_on_an_interned_wrapper_does_nothing()
    {
        var cs = SkColorSpace.MakeSRGB()!;
        cs.Dispose();
        Assert.False(cs.IsDisposed);
        Assert.True(cs.IsSRGB);
    }

    [Fact]
    public void Default_font_manager_and_typeface_are_shared()
    {
        Assert.Same(SkFontMgr.Default, SkFontMgr.Default);
        Assert.Same(SkTypeface.Default, SkTypeface.Default);
        var t = SkFontMgr.Default.LegacyMakeTypeface((string?)null, new SkFontStyle());
        Assert.Same(SkTypeface.Default, t);
    }

    [Fact]
    public void Platform_font_manager_can_be_created_again()
    {
        using var fonts = SkFontMgr.CreatePlatform();
        Assert.NotSame(SkFontMgr.Default, fonts);
        Assert.NotEqual(0, fonts.CountFamilies());
        Assert.Equal(SkFontMgr.Default.CountFamilies(), fonts.CountFamilies());
        using var typeface = fonts.LegacyMakeTypeface((string?)null, new SkFontStyle());
        Assert.NotNull(typeface);
    }
}

public class ReleaseProcTests
{
    [Fact]
    public unsafe void Install_pixels_release_proc_gets_its_state_and_the_pixels()
    {
        var pixels = NativeMemory.Alloc(16 * 16 * 4);
        var state = new object();
        object? releasedState = null;
        nint releasedPixels = 0;
        using (var bitmap = new SkBitmap())
        {
            Assert.True(bitmap.InstallPixels(SkImageInfo.MakeN32Premul(16, 16), (nint)pixels, 64, state, (s, p) =>
            {
                releasedState = s;
                releasedPixels = p;
            }));
        }

        Assert.Same(state, releasedState);
        Assert.Equal((nint)pixels, releasedPixels);
        NativeMemory.Free(pixels);
    }

    [Fact]
    public unsafe void Wrap_pixels_release_proc_gets_its_state_and_the_pixels()
    {
        var pixels = NativeMemory.Alloc(16 * 16 * 4);
        var state = new object();
        object? releasedState = null;
        nint releasedPixels = 0;
        using (var surface = SkSurfaces.WrapPixels(SkImageInfo.MakeN32Premul(16, 16), (nint)pixels, 64, state,
                   (s, p) => { releasedState = s; releasedPixels = p; }, null))
            surface!.Canvas.Clear(SkColors.Red);

        Assert.Same(state, releasedState);
        Assert.Equal((nint)pixels, releasedPixels);
        NativeMemory.Free(pixels);
    }
}
