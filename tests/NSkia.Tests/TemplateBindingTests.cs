using System.Text;
using Avalonia.NSkia.Svg;

namespace Avalonia.NSkia.Tests;

public class OptionalBindingTests
{
    [Fact]
    public void Optional_bool_round_trips()
    {
        using var args = new SkFontArguments();
        Assert.Null(args.SyntheticBold);
        args.SetSyntheticBold(true);
        Assert.True(args.SyntheticBold);
        args.SetSyntheticOblique(false);
        Assert.False(args.SyntheticOblique);
        args.SetSyntheticBold(null);
        Assert.Null(args.SyntheticBold);
    }

    [Fact]
    public void Optional_svg_attributes_are_null_when_absent()
    {
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='40' height='20' viewBox='0 0 10 5'><rect width='4' height='4'/></svg>";
        using var stream = SkMemoryStream.MakeCopy(Encoding.UTF8.GetBytes(svg)) ?? throw new InvalidOperationException();
        using var dom = SkSVGDOM.MakeFromStream(stream) ?? throw new InvalidOperationException();
        var root = dom.Root ?? throw new InvalidOperationException();
        Assert.Equal(new SkRect { Left = 0, Top = 0, Right = 10, Bottom = 5 }, root.ViewBox);

        const string plain = "<svg xmlns='http://www.w3.org/2000/svg' width='40' height='20'/>";
        using var plainStream = SkMemoryStream.MakeCopy(Encoding.UTF8.GetBytes(plain)) ?? throw new InvalidOperationException();
        using var plainDom = SkSVGDOM.MakeFromStream(plainStream) ?? throw new InvalidOperationException();
        Assert.Null(plainDom.Root!.ViewBox);
    }
}

public class AsyncReadbackTests
{
    [Fact]
    public void Raster_surface_reads_back_through_the_callback()
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(8, 8)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(0, 0, 255));
        var info = new SkImageInfo(4, 4, SkColorType.RGBA_8888, SkAlphaType.Premul, null);
        byte[]? pixel = null;
        var calls = 0;
        surface.AsyncRescaleAndReadPixels(info, new SkIRect { Right = 8, Bottom = 8 }, SkImage.RescaleGamma.Src, SkImage.RescaleMode.Nearest, 0,
            (_, result) =>
            {
                calls++;
                using (result)
                {
                    Assert.NotNull(result);
                    Assert.Equal(1, result.Count());
                    Assert.Equal((nuint)16, result.RowBytes(0));
                    unsafe { pixel = new ReadOnlySpan<byte>((void*)result.Data(0), 4).ToArray(); }
                }
            });
        Assert.Equal(1, calls);
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixel);
    }
}

public class TupleAndContainerTests
{
    [Fact]
    public void Codec_get_image_returns_a_tuple()
    {
        using var data = SkData.FromSpan(File.ReadAllBytes(TestAssets.Fixture("quadrants.png")));
        using var codec = SkCodec.MakeFromData(data) ?? throw new InvalidOperationException("no codec");
        var (image, result) = codec.GetImage();
        using (image)
        {
            Assert.Equal(SkCodec.Result.Success, result);
            Assert.NotNull(image);
            Assert.Equal(32, image.Width);
        }
    }

    [Fact]
    public void Subsampling_factors_return_a_tuple()
    {
        Assert.Equal((2, 2), SkYUVAInfo.SubsamplingFactors(SkYUVAInfo.Subsampling._420));
        Assert.Equal((1, 1), SkYUVAInfo.SubsamplingFactors(SkYUVAInfo.Subsampling._444));
    }
}

public class UnionTests
{
    [Fact]
    public void Srgb_transfer_curves_are_parametric_unions()
    {
        using var profile = new skcms_ICCProfile();
        SkColorSpace.SRGB.ToProfile(profile);
        Assert.True(profile.HasTrc);
        var curve = profile.Trc[0];
        Assert.Equal(0u, curve.TableEntries);
        Assert.Equal(0u, curve.AliasOfTableEntries);
        Assert.Equal(2.4f, curve.Parametric.G, 3);
    }

    [Fact]
    public void Union_members_overlap()
    {
        var curve = new skcms_Curve { TableEntries = 256 };
        Assert.Equal(256u, curve.AliasOfTableEntries);
        Assert.Equal(sizeof(float) * 8, System.Runtime.CompilerServices.Unsafe.SizeOf<skcms_Curve>());
    }
}

public class OperatorMethodTests
{
    [Fact]
    public void Copy_assignment_copies_into_an_existing_object()
    {
        using var source = new SkPaint { Color = SkColor.FromRgb(1, 2, 3), StrokeWidth = 7 };
        using var target = new SkPaint();
        target.CopyFrom(source);
        Assert.Equal(SkColor.FromRgb(1, 2, 3), target.Color);
        Assert.Equal(7, target.StrokeWidth);
    }

    [Fact]
    public void Bbh_factory_invoke_makes_a_hierarchy_that_search_fills()
    {
        using var factory = new SkRTreeFactory();
        using var bbh = factory.Invoke() ?? throw new InvalidOperationException();
        using var recorder = new SkPictureRecorder();
        var canvas = recorder.BeginRecording(new SkRect { Right = 100, Bottom = 100 }, bbh)!;
        using var paint = new SkPaint();
        canvas.DrawRect(new SkRect { Left = 0, Top = 0, Right = 10, Bottom = 10 }, paint);
        canvas.DrawRect(new SkRect { Left = 50, Top = 50, Right = 60, Bottom = 60 }, paint);
        using var picture = recorder.FinishRecordingAsPicture();
        bbh.Search(new SkRect { Left = 45, Top = 45, Right = 70, Bottom = 70 }, out var hits);
        Assert.Single(hits);
    }
}

public class PortHeaderTests
{
    [Fact]
    public void Animated_image_steps_through_gif_frames()
    {
        using var data = SkData.FromSpan(File.ReadAllBytes(TestAssets.Fixture("two-frames.gif")));
        using var codec = SkCodec.MakeFromData(data) ?? throw new InvalidOperationException();
        using var android = SkAndroidCodec.MakeFromCodec(codec) ?? throw new InvalidOperationException();
        using var animated = SkAnimatedImage.Make(android) ?? throw new InvalidOperationException();
        Assert.Equal(2, animated.FrameCount);
        Assert.Equal(100, animated.CurrentFrameDuration());
        Assert.Equal(200, animated.DecodeNextFrame());
        using var image = animated.GetCurrentFrame() ?? throw new InvalidOperationException();
        var rgba = Golden.ReadRgba(image);
        Assert.InRange(rgba[2], 240, 255);
        Assert.InRange(rgba[0], 0, 15);
    }

    [Fact]
    public void Android_font_manager_reads_a_custom_fonts_xml()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsAndroid()) Assert.Skip("SkFontMgr_New_Android is in the Linux and Android archives");
        var dir = Directory.CreateTempSubdirectory("nskia-fonts");
        try
        {
            File.Copy(Path.Combine(TestAssets.FontsDir, "DejaVuSans.ttf"), Path.Combine(dir.FullName, "DejaVuSans.ttf"));
            var xml = Path.Combine(dir.FullName, "fonts.xml");
            File.WriteAllText(xml, "<?xml version='1.0' encoding='utf-8'?><familyset version='22'><family name='custom-sans'><font weight='400' style='normal'>DejaVuSans.ttf</font></family></familyset>");
            using var custom = new SkFontMgr_Android_CustomFonts
            {
                SystemFontUseValue = SkFontMgr_Android_CustomFonts.SystemFontUse.OnlyCustom,
                BasePath = dir.FullName + "/",
                FontsXml = xml,
            };
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Assert.Equal(xml, custom.FontsXml);
            using var scanner = SkFontScannerFreeType.FontScannerMakeFreeType();
            using var fonts = SkFontMgrAndroid.FontMgrNewAndroid(custom, scanner) ?? throw new InvalidOperationException();
            Assert.Equal(1, fonts.CountFamilies());
            using var name = new SkString();
            fonts.GetFamilyName(0, name);
            Assert.Equal("custom-sans", name.CStr());
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public void Font_config_interface_font_manager_lists_families()
    {
        if (!OperatingSystem.IsLinux()) Assert.Skip("SkFontMgr_New_FCI is in the Linux archives");
        using var fci = SkFontConfigInterface.RefGlobal() ?? throw new InvalidOperationException();
        using var scanner = SkFontScannerFreeType.FontScannerMakeFreeType();
        using var fonts = SkFontMgrFontConfigInterface.FontMgrNewFCI(fci, scanner) ?? throw new InvalidOperationException();
        using var typeface = fonts.LegacyMakeTypeface("DejaVu Sans", new SkFontStyle());
        Assert.NotNull(typeface);
    }
}

public class SvgPropertyTests
{
    [Fact]
    public void Svg_attributes_are_nullable_values()
    {
        using var rect = SkSVGRect.Make() ?? throw new InvalidOperationException();
        Assert.Null(rect.FillOpacity);
        rect.FillOpacity = 0.25f;
        Assert.Equal(0.25f, rect.FillOpacity);
        rect.FillOpacity = null;
        Assert.Null(rect.FillOpacity);
    }
}
