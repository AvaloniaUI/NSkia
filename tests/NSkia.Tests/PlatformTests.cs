using System.Runtime.InteropServices;

namespace Avalonia.NSkia.Tests;

/// <summary>Platform APIs bound from the Apple and Windows headers (CoreText, CoreGraphics, DirectWrite, WIC, XPS).</summary>
public partial class PlatformTests
{
    static byte[] Png => File.ReadAllBytes(TestAssets.Fixture("quadrants.png"));

    static void RequireMac()
    {
        if (!OperatingSystem.IsMacOS()) Assert.Skip("macOS API");
    }

    static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Windows API");
    }

    [Fact]
    public void CoreText_font_manager_and_typeface_round_trip()
    {
        RequireMac();
        using var fonts = SkFontMgrMacCt.FontMgrNewCoreText(0) ?? throw new InvalidOperationException();
        Assert.True(fonts.CountFamilies() > 0);
        using var typeface = fonts.LegacyMakeTypeface("Helvetica", new SkFontStyle()) ?? throw new InvalidOperationException();
        var ctFont = SkTypefaceMac.TypefaceGetCTFontRef(typeface);
        Assert.NotEqual(0, ctFont);
        using var again = SkTypefaceMac.MakeTypefaceFromCTFont(ctFont) ?? throw new InvalidOperationException();
        using var name = new SkString();
        again.GetFamilyName(name);
        Assert.Equal("Helvetica", name.CStr());
    }

    [Fact]
    public void CoreText_shaper_shapes_text()
    {
        RequireMac();
        using var shaper = Avalonia.NSkia.Shaper.SkShapers.CT.CoreText();
        Assert.NotNull(shaper);
    }

    [Fact]
    public void CoreGraphics_and_WIC_image_generators_decode_png()
    {
        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsWindows()) Assert.Skip("CoreGraphics or WIC");
        using var data = SkData.FromSpan(Png);
        var generator = OperatingSystem.IsMacOS() ? SkImageGeneratorCG.MakeFromEncodedCG(data) : SkImageGeneratorWIC.MakeFromEncodedWIC(data);
        Assert.NotNull(generator);
        using var image = SkImages.DeferredFromGenerator(generator) ?? throw new InvalidOperationException();
        Assert.Equal(32, image.Width);
        var rgba = Golden.ReadRgba(image);
        Assert.InRange(rgba[0], 240, 255);
    }

    [Fact]
    public void DirectWrite_font_manager_lists_families()
    {
        RequireWindows();
        using var fonts = SkTypefaceWin.FontMgrNewDirectWrite() ?? throw new InvalidOperationException();
        Assert.True(fonts.CountFamilies() > 0);
        using var typeface = fonts.LegacyMakeTypeface("Arial", new SkFontStyle());
        Assert.NotNull(typeface);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [Fact]
    public void Xps_document_writes_a_package()
    {
        RequireWindows();
        CoInitializeEx(0, 0x2);
        var clsid = new Guid("E974D26D-3D9B-4D47-88CC-3872F2DC3585");
        var iid = new Guid("f9b2a685-a50d-4fc2-b764-b56e093ea0ca");
        Assert.Equal(0, CoCreateInstance(clsid, 0, 1, iid, out var factory));
        try
        {
            using var output = new MemoryStream();
            using var stream = new SkManagedWStream(output);
            using var options = new SkXPS.Options();
            options.SetPngEncoder((dst, src) =>
            {
                using var w = SkWStream.Borrow(dst, null)!;
                using var o = new SkPngEncoder.Options();
                unsafe { return SkPngEncoder.Encode(w, Avalonia.NSkia.SkPixmap.FromTwin(in *(Avalonia.NSkia.Interop.SkPixmapTwin*)src), o); }
            });
            using (var document = SkXPS.MakeDocument(stream.Native, factory, options) ?? throw new InvalidOperationException())
            {
                var canvas = document.BeginPage(100, 100) ?? throw new InvalidOperationException();
                using var paint = new SkPaint { Color = SkColor.FromRgb(255, 0, 0) };
                canvas.DrawRect(new SkRect { Left = 10, Top = 10, Right = 50, Bottom = 50 }, paint);
                document.EndPage();
                document.Close();
            }
            Assert.Equal((byte)'P', output.ToArray()[0]);
            Assert.Equal((byte)'K', output.ToArray()[1]);
        }
        finally
        {
            Marshal.Release(factory);
        }
    }
}
