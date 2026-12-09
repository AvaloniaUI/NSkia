using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Avalonia.NSkia;
using Avalonia.NSkia.Gallery;

// The gallery in a browser: Skia draws into a pixel buffer that main.js copies into a canvas each frame.
// Click the right or left half of the canvas to switch pages.
//   dotnet publish samples/Gallery.Browser -c Release, then serve bin/Release/net10.0/publish/wwwroot
[assembly: SupportedOSPlatform("browser")]

return;

static partial class GalleryInterop
{
    static readonly GalleryScene s_scene = new();
    static byte[] s_pixels = [];
    static int s_page;

    [JSExport]
    internal static unsafe void Frame(int width, int height, double seconds)
    {
        if (s_pixels.Length != width * height * 4) s_pixels = new byte[width * height * 4];
        var info = new SkImageInfo(width, height, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        fixed (byte* p = s_pixels)
        {
            using var surface = SkSurfaces.WrapPixels(info, (nint)p, (nuint)(width * 4)) ?? throw new InvalidOperationException("WrapPixels");
            s_scene.Draw(surface.Canvas, s_page, width, height, seconds);
        }
        Present(s_pixels, width, height);
    }

    [JSExport]
    internal static void Click(bool right) => s_page = right ? GalleryScene.Next(s_page) : GalleryScene.Previous(s_page);

    [JSImport("present", "main.js")]
    static partial void Present([JSMarshalAs<JSType.MemoryView>] Span<byte> pixels, int width, int height);
}
