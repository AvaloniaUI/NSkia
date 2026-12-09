using System.Text;
using Avalonia.NSkia.Resources;
using Avalonia.NSkia.Skottie;
using Avalonia.NSkia.Svg;

namespace Avalonia.NSkia.Tests;

public class DirectorTests
{
    static string SquareJson => File.ReadAllText(TestAssets.Fixture("square.json"));

    sealed class ColorObserver : ManagedPropertyObserver
    {
        public readonly List<string> Nodes = new();
        public ColorPropertyHandle? Handle;

        protected override void OnColorProperty(string? nodeName, LazyColorPropertyHandle handle)
        {
            Nodes.Add(nodeName ?? "");
            Handle ??= handle.Get();
        }
    }

    [Fact]
    public void Property_observer_changes_a_lottie_color()
    {
        using var observer = new ColorObserver();
        using var builder = new Animation.Builder(0u);
        builder.SetPropertyObserver(observer.Native);
        using var animation = builder.Make(SquareJson) ?? throw new InvalidOperationException();
        Assert.Contains("f", observer.Nodes);
        using var handle = observer.Handle ?? throw new InvalidOperationException();
        animation.Seek(0);
        handle.Set(0xFF00FF00);
        Assert.Equal(0xFF00FF00, handle.Get);
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(100, 100)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(255, 255, 255));
        animation.Render(surface.Canvas);
        using var image = surface.MakeImageSnapshot()!;
        var rgba = Golden.ReadRgba(image);
        var center = (50 * 100 + 25) * 4;
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, rgba[center..(center + 4)]);
    }

    sealed class Markers : ManagedMarkerObserver
    {
        public readonly List<(string, float, float)> Seen = new();
        protected override void OnMarker(string? name, float t0, float t1) => Seen.Add((name ?? "", t0, t1));
    }

    sealed class Recorder : ManagedLogger
    {
        public readonly List<(Logger.Level, string)> Messages = new();
        protected override void Log(Logger.Level level, string? message, string? json) => Messages.Add((level, message ?? ""));
    }

    [Fact]
    public void Marker_observer_and_logger_receive_calls()
    {
        using var markers = new Markers();
        using var log = new Recorder();
        using var builder = new Animation.Builder(0u);
        builder.SetMarkerObserver(markers.Native);
        var json = SquareJson.TrimEnd().TrimEnd('}') + ", \"markers\": [{\"cm\": \"intro\", \"tm\": 0, \"dr\": 15}]}";
        using (var animation = builder.Make(json)) Assert.NotNull(animation);
        var marker = Assert.Single(markers.Seen);
        Assert.Equal("intro", marker.Item1);
        Assert.Equal(0.5f, marker.Item3, 3);
        // make() moves the observers and the logger out of its builder, so the failing parse gets a builder of its own.
        using var failing = new Animation.Builder(0u);
        failing.SetLogger(log.Native);
        using (var broken = failing.Make("{ not json")) Assert.Null(broken);
        Assert.True(log.Messages.Any(m => m.Item1 == Logger.Level.Error), string.Join(" | ", log.Messages));
    }

    sealed class Assets(byte[] png) : ManagedResourceProvider
    {
        public readonly List<string> Requests = new();

        protected override ImageAsset? LoadImageAsset(string? resourcePath, string? resourceName, string? resourceId)
        {
            Requests.Add(resourceName ?? "");
            using var data = Load(resourcePath, resourceName);
            return data == null ? base.LoadImageAsset(resourcePath, resourceName, resourceId) : MultiFrameImageAsset.Make(data);
        }

        protected override SkData? Load(string? resourcePath, string? resourceName)
        {
            return resourceName == "pic.png" ? SkData.FromSpan(png) : null;
        }
    }

    [Fact]
    public void Resource_provider_supplies_svg_images()
    {
        using var assets = new Assets(File.ReadAllBytes(TestAssets.Fixture("quadrants.png")));
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='32' height='24'><image xlink:href='pic.png' width='32' height='24'/></svg>";
        using var stream = SkMemoryStream.MakeCopy(Encoding.UTF8.GetBytes(svg)) ?? throw new InvalidOperationException();
        using var builder = new SkSVGDOM.Builder();
        builder.SetResourceProvider(assets.Native);
        using var dom = builder.Make(stream) ?? throw new InvalidOperationException();
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(32, 24)) ?? throw new InvalidOperationException();
        dom.Render(surface.Canvas);
        Assert.Contains("pic.png", assets.Requests);
        using var image = surface.MakeImageSnapshot()!;
        var rgba = Golden.ReadRgba(image);
        Assert.InRange(rgba[0], 240, 255);
    }

    sealed class Square : ManagedSkDrawable
    {
        public int Draws;

        protected override SkRect OnGetBounds() => new() { Left = 0, Top = 0, Right = 10, Bottom = 10 };

        protected override void OnDraw(SkCanvas? canvas)
        {
            Draws++;
            using var paint = new SkPaint { Color = SkColor.FromRgb(255, 0, 0) };
            canvas!.DrawRect(OnGetBounds(), paint);
        }

        protected override nuint OnApproximateBytesUsed() => base.OnApproximateBytesUsed() + 1000;
    }

    [Fact]
    public void Drawable_draws_through_the_canvas_and_calls_its_base()
    {
        using var square = new Square();
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(16, 16)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(255, 255, 255));
        surface.Canvas.DrawDrawable(square.Native, 2, 2);
        Assert.Equal(1, square.Draws);
        Assert.Equal(new SkRect { Left = 0, Top = 0, Right = 10, Bottom = 10 }, square.Native.GetBounds());
        Assert.True(square.Native.ApproximateBytesUsed() >= 1000);
        using var image = surface.MakeImageSnapshot()!;
        var rgba = Golden.ReadRgba(image);
        var inside = (5 * 16 + 5) * 4;
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, rgba[inside..(inside + 4)]);
    }

    [Fact]
    public void Managed_stream_feeds_a_codec_from_a_dotnet_stream()
    {
        using var file = File.OpenRead(TestAssets.Fixture("quadrants.png"));
        using var stream = new SkManagedStream(file);
        using var codec = SkAndroidCodec.MakeFromStream(stream.Native) ?? throw new InvalidOperationException();
        Assert.Equal(32, codec.Info.Width);
        Assert.Equal(24, codec.Info.Height);
    }

    [Fact]
    public void Managed_stream_reads_lottie_and_managed_write_stream_receives_a_png()
    {
        using var json = new MemoryStream(Encoding.UTF8.GetBytes(SquareJson));
        using var input = new SkManagedStream(json);
        using var animation = Animation.Make(input.Native) ?? throw new InvalidOperationException();
        Assert.Equal(100, animation.Size.Width);

        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(8, 8)) ?? throw new InvalidOperationException();
        surface.Canvas.Clear(SkColor.FromRgb(0, 128, 255));
        Assert.True(surface.PeekPixels(out var pixmap));
        using var output = new MemoryStream();
        using var writer = new SkManagedWStream(output);
        using var options = new SkPngEncoder.Options();
        Assert.True(SkPngEncoder.Encode(writer.Native, pixmap, options));
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, output.ToArray()[..4]);
        Assert.Equal((nuint)output.Length, writer.Native.BytesWritten);
    }
}

public class TypefaceRegisterTests
{
    static uint Tag(string s) => (uint)(s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]);

    [Fact]
    public void Registered_csharp_factory_decodes_an_unknown_typeface_id()
    {
        using var data = SkData.FromSpan(File.ReadAllBytes(Path.Combine(TestAssets.FontsDir, "DejaVuSans.ttf")));
        using var original = SkFontMgr.Default.MakeFromData(data) ?? throw new InvalidOperationException();
        using var serialized = original.Serialize(SkTypeface.SerializeBehavior.DoIncludeData) ?? throw new InvalidOperationException();
        var bytes = serialized.ByteSpan.ToArray();

        // Replace the platform's factory id with one that no platform decodes.
        var patched = false;
        foreach (var known in new[] { "free", "ctxt", "dwrt", "font" })
        {
            var tag = BitConverter.GetBytes(Tag(known));
            var at = bytes.AsSpan().IndexOf(tag);
            if (at < 0) continue;
            BitConverter.GetBytes(Tag("nskt")).CopyTo(bytes, at);
            patched = true;
            break;
        }
        Assert.True(patched);

        var calls = 0;
        SkTypeface.Register(Tag("nskt"), (stream, arguments) =>
        {
            calls++;
            using var args = SkFontArguments.Borrow(arguments, null)!;
            return SkFontMgr.Default.MakeFromStream(stream, args);
        });
        using var input = SkMemoryStream.MakeCopy(bytes) ?? throw new InvalidOperationException();
        using var typeface = SkTypeface.MakeDeserialize(input, null, 0);
        Assert.Equal(1, calls);
        Assert.NotNull(typeface);
        using var name = new SkString();
        typeface.GetFamilyName(name);
        Assert.Equal("DejaVu Sans", name.CStr());
    }
}

public unsafe class PluginTests
{
    static void Fill(SkImageInfo info, nint pixels, nuint rowBytes, byte r, byte g, byte b)
    {
        var bgra = info.ColorType == SkColorType.BGRA_8888;
        for (var y = 0; y < info.Height; y++)
        {
            var row = (byte*)pixels + (nuint)y * rowBytes;
            for (var x = 0; x < info.Width; x++)
            {
                row[x * 4 + 0] = bgra ? b : r;
                row[x * 4 + 1] = g;
                row[x * 4 + 2] = bgra ? r : b;
                row[x * 4 + 3] = 255;
            }
        }
    }

    sealed class BlueGenerator() : ManagedSkImageGenerator(new SkImageInfo(4, 4, SkColorType.RGBA_8888, SkAlphaType.Premul, null), 0)
    {
        public int Calls;

        protected override bool OnGetPixels(SkImageInfo info, nint pixels, nuint rowBytes)
        {
            Calls++;
            Fill(info, pixels, rowBytes, 0, 0, 255);
            return true;
        }
    }

    [Fact]
    public void Image_generator_supplies_pixels()
    {
        var generator = new BlueGenerator();
        using var image = SkImages.DeferredFromGenerator(generator.Native) ?? throw new InvalidOperationException();
        var rgba = Golden.ReadRgba(image);
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, rgba[..4]);
        Assert.True(generator.Calls > 0);
    }

    [Fact]
    public void Encoded_data_factory_makes_images_from_custom_data()
    {
        var magic = "NSKIAGEN"u8.ToArray();
        SkGraphics.SetImageGeneratorFromEncodedDataFactory(data =>
            data != null && data.ByteSpan.StartsWith(magic) ? new BlueGenerator().Native : null);
        try
        {
            using var data = SkData.FromSpan(magic);
            using var image = SkImages.DeferredFromEncodedData(data) ?? throw new InvalidOperationException();
            Assert.Equal(4, image.Width);
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, Golden.ReadRgba(image)[..4]);
        }
        finally
        {
            SkGraphics.SetImageGeneratorFromEncodedDataFactory((Func<SkData?, SkImageGenerator?>?)null);
        }
    }

    sealed class GreenCodec(SkStream? stream)
        : ManagedSkCodec(SkEncodedInfo.Make(3, 2, SkEncodedInfo.Color.RGBA, SkEncodedInfo.Alpha.Unpremul, 8), skcms_PixelFormat.skcms_PixelFormat_RGBA_8888, stream)
    {
        protected override SkEncodedImageFormat OnGetEncodedFormat() => SkEncodedImageFormat.PNG;

        protected override SkCodec.Result OnGetPixels(SkImageInfo info, nint pixels, nuint rowBytes, SkCodec.Options arg3, nint arg4)
        {
            Fill(info, pixels, rowBytes, 0, 255, 0);
            return SkCodec.Result.Success;
        }
    }

    [Fact]
    public void Registered_csharp_codec_decodes_its_format()
    {
        using var decoder = new SkCodecs.Decoder { Id = "nskia-test" };
        decoder.SetIsFormat((data, length) => length >= 7 && new ReadOnlySpan<byte>((void*)data, 7).SequenceEqual("NSKCDC1"u8));
        decoder.SetMakeFromStream((stream, result, _) =>
        {
            *(SkCodec.Result*)result = SkCodec.Result.Success;
            return new GreenCodec(stream).Native;
        });
        Assert.Equal("nskia-test", decoder.Id);
        SkCodecs.Register(decoder);
        using var data = SkData.FromSpan("NSKCDC1 payload"u8);
        using var codec = SkCodec.MakeFromData(data) ?? throw new InvalidOperationException();
        Assert.Equal(3, codec.Info.Width);
        var (image, result) = codec.GetImage();
        using (image)
        {
            Assert.Equal(SkCodec.Result.Success, result);
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, Golden.ReadRgba(image!)[..4]);
        }
    }

    [Fact]
    public void Open_type_svg_decoder_factory_round_trips()
    {
        var previous = SkGraphics.GetOpenTypeSVGDecoderFactory();
        SkGraphics.SetOpenTypeSVGDecoderFactory((data, length) => null);
        Assert.NotEqual(0, SkGraphics.GetOpenTypeSVGDecoderFactory());
        SkGraphics.SetOpenTypeSVGDecoderFactory((delegate* unmanaged<nint, nuint, nint>)previous);
        Assert.Equal(previous, SkGraphics.GetOpenTypeSVGDecoderFactory());
    }
}

public class LargerShapeTests
{
    [Fact]
    public void Alternate_images_round_trip_as_wrappers()
    {
        using var toneMap = new Avalonia.NSkia.Hdr.AdaptiveGlobalToneMap.HeadroomAdaptiveToneMap();
        using var a = new Avalonia.NSkia.Hdr.AdaptiveGlobalToneMap.AlternateImage { HdrHeadroom = 1.5f };
        using var b = new Avalonia.NSkia.Hdr.AdaptiveGlobalToneMap.AlternateImage { HdrHeadroom = 3f };
        toneMap.AlternateImages = [a, b];
        var images = toneMap.AlternateImages;
        Assert.Equal(2, images.Length);
        Assert.Equal(3f, images[1].HdrHeadroom);
    }

    [Fact]
    public void Precompile_takes_spans_of_child_options_and_color_space_pairs()
    {
        using var result = SkRuntimeEffect.MakeForShader("uniform shader child; half4 main(float2 p) { return child.eval(p); }");
        var effect = result.Effect ?? throw new InvalidOperationException();
        using (var color = Avalonia.NSkia.Gpu.Graphite.PrecompileShaders.Color() ?? throw new InvalidOperationException())
        {
            using var shader = Avalonia.NSkia.Gpu.Graphite.PrecompileRuntimeEffects.MakePrecompileShader(effect, [[color]]);
            Assert.NotNull(shader);
            using var explicitSpace = Avalonia.NSkia.Gpu.Graphite.PrecompileShaders.WorkingColorSpaceExplicit([color], [(SkColorSpace.SRGB, SkColorSpace.SRGB)]);
            Assert.NotNull(explicitSpace);
        }
    }

    [Fact]
    public void Device_lost_proc_installs_a_trampoline_and_its_context()
    {
        if (OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || OperatingSystem.IsBrowser()) Assert.Skip("no Vulkan in this archive");
        using var context = new Avalonia.NSkia.Gpu.Vulkan.VulkanBackendContext();
        context.SetDeviceLostProc(0, (_, description, addresses, vendors, data) => { });
        Assert.NotEqual(0, context.GetDeviceLostProc());
        Assert.NotEqual(0, context.DeviceLostContext);
    }
}
