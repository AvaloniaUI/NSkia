using System.Runtime.InteropServices;

namespace Avalonia.NSkia.Gpu.Tests;

/// <summary>The system Metal device and a command queue, through the Objective-C runtime (macOS only).</summary>
public sealed unsafe partial class HeadlessMetal : IDisposable
{
    const string MetalLib = "/System/Library/Frameworks/Metal.framework/Metal";
    const string ObjCLib = "/usr/lib/libobjc.A.dylib";

    public const uint PixelFormatBgra8Unorm = 80;
    const nuint TextureUsageShaderRead = 1;
    const nuint TextureUsageRenderTarget = 4;

    [LibraryImport(MetalLib)]
    private static partial nint MTLCreateSystemDefaultDevice();

    [LibraryImport(ObjCLib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjCLib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    static nint s_msgSendExport;
    static nint s_msgSend => s_msgSendExport != 0 ? s_msgSendExport : s_msgSendExport = NativeLibrary.GetExport(NativeLibrary.Load(ObjCLib), "objc_msgSend");

    static nint Send(nint receiver, string selector) => ((delegate* unmanaged<nint, nint, nint>)s_msgSend)(receiver, sel_registerName(selector));

    public nint Device { get; }
    public nint Queue { get; }

    HeadlessMetal(nint device, nint queue)
    {
        Device = device;
        Queue = queue;
    }

    public static HeadlessMetal? TryCreate(out string reason)
    {
        if (!OperatingSystem.IsMacOS())
        {
            reason = "Metal is tested on macOS";
            return null;
        }
        var device = MTLCreateSystemDefaultDevice();
        if (device == 0)
        {
            reason = "MTLCreateSystemDefaultDevice returned nil";
            return null;
        }
        var queue = Send(device, "newCommandQueue");
        reason = queue == 0 ? "newCommandQueue returned nil" : "";
        return queue == 0 ? null : new HeadlessMetal(device, queue);
    }

    /// <summary>A new BGRA8 texture usable as a render target (<c>newTextureWithDescriptor:</c>), with one reference.</summary>
    public nint NewRenderTexture(int width, int height)
    {
        var descriptor = ((delegate* unmanaged<nint, nint, nuint, nuint, nuint, byte, nint>)s_msgSend)(
            objc_getClass("MTLTextureDescriptor"), sel_registerName("texture2DDescriptorWithPixelFormat:width:height:mipmapped:"),
            PixelFormatBgra8Unorm, (nuint)width, (nuint)height, 0);
        ((delegate* unmanaged<nint, nint, nuint, void>)s_msgSend)(
            descriptor, sel_registerName("setUsage:"), TextureUsageRenderTarget | TextureUsageShaderRead);
        return ((delegate* unmanaged<nint, nint, nint, nint>)s_msgSend)(Device, sel_registerName("newTextureWithDescriptor:"), descriptor);
    }

    public static void Release(nint obj)
    {
        if (obj != 0) Send(obj, "release");
    }

    public void Dispose()
    {
        Release(Queue);
        Release(Device);
    }
}
