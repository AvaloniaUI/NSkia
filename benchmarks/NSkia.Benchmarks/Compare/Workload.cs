using System.Runtime.InteropServices;
using SkiaSharp;

namespace Avalonia.NSkia.Benchmarks;

/// <summary>
/// One library's side of a scenario: a 512 x 512 raster surface, the objects the scenario set up, and the
/// operation that is measured.
/// </summary>
public abstract class Workload : IDisposable
{
    public const int Size = 512;

    readonly List<IDisposable> _owned = [];

    /// <summary>The measured operation.</summary>
    public Action Run { get; set; } = static () => { };

    /// <summary>Disposes <paramref name="value"/> with the workload.</summary>
    public T Own<T>(T value) where T : IDisposable
    {
        _owned.Add(value);
        return value;
    }

    /// <summary>Clears the surface to white.</summary>
    public abstract void Clear();

    /// <summary>The surface as RGBA 8888 premultiplied bytes.</summary>
    public abstract byte[] ReadRgba();

    public virtual void Dispose()
    {
        for (var i = _owned.Count - 1; i >= 0; i--) _owned[i].Dispose();
        _owned.Clear();
    }
}

public sealed class NSkiaWorkload : Workload
{
    public SkSurface Surface { get; } = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(Size, Size, SkColorSpace.SRGB))
                                        ?? throw new InvalidOperationException("NSkia raster surface");

    public SkCanvas Canvas => Surface.Canvas;

    public override void Clear() => Canvas.Clear(SkColors.White);

    public override byte[] ReadRgba()
    {
        var pixels = new byte[Size * Size * 4];
        var info = new SkImageInfo(Size, Size, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            if (!Surface.ReadPixels(info, handle.AddrOfPinnedObject(), Size * 4, 0, 0)) throw new InvalidOperationException("NSkia readPixels");
        }
        finally
        {
            handle.Free();
        }
        return pixels;
    }

    public override void Dispose()
    {
        base.Dispose();
        Surface.Dispose();
    }
}

public sealed class SkiaSharpWorkload : Workload
{
    // SkiaSharp initializes Skia (CPU-specific code paths) only on request; NSkia does it when it loads.
    static SkiaSharpWorkload() => SKGraphics.Init();

    public SKSurface Surface { get; } = SKSurface.Create(new SKImageInfo(Size, Size, SKImageInfo.PlatformColorType, SKAlphaType.Premul, SKColorSpace.CreateSrgb()))
                                        ?? throw new InvalidOperationException("SkiaSharp raster surface");

    public SKCanvas Canvas => Surface.Canvas;

    public override void Clear() => Canvas.Clear(SKColors.White);

    public override byte[] ReadRgba()
    {
        var pixels = new byte[Size * Size * 4];
        var info = new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            if (!Surface.ReadPixels(info, handle.AddrOfPinnedObject(), Size * 4, 0, 0)) throw new InvalidOperationException("SkiaSharp readPixels");
        }
        finally
        {
            handle.Free();
        }
        return pixels;
    }

    public override void Dispose()
    {
        base.Dispose();
        Surface.Dispose();
    }
}

/// <summary>
/// The same operation written with NSkia and with SkiaSharp. Each factory sets up its objects on the workload and
/// sets <see cref="Workload.Run"/>. <see cref="Draws"/> scenarios are compared pixel by pixel by <c>--verify</c>.
/// </summary>
public sealed record Scenario(string Name, bool Draws, Action<NSkiaWorkload> NSkia, Action<SkiaSharpWorkload> SkiaSharp)
{
    public override string ToString() => Name;
}
