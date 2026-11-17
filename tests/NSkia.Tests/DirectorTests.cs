using System.Text;
using NSkia.Resources;
using NSkia.Skottie;
using NSkia.Svg;

namespace NSkia.Tests;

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
