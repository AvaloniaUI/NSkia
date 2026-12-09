using CoreAnimation;
using CoreGraphics;
using Foundation;
using Avalonia.NSkia;
using Avalonia.NSkia.Gallery;
using UIKit;

namespace GalleryApple;

/// <summary>Skia draws the page into a pixel buffer that becomes a CGImage each frame.</summary>
sealed class GalleryView : UIView
{
    readonly GalleryScene _scene = new();
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    readonly CADisplayLink _displayLink;
    readonly CGColorSpace _srgb = CGColorSpace.CreateSrgb() ?? throw new InvalidOperationException("sRGB");
    byte[] _pixels = [];
    int _page;

    public GalleryView()
    {
        // --page N starts on page N (simulators take launch arguments, not taps, from the command line).
        var args = NSProcessInfo.ProcessInfo.Arguments;
        var index = Array.IndexOf(args, "--page");
        if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var page)) _page = Math.Clamp(page, 0, GalleryScene.PageCount - 1);
        BackgroundColor = UIColor.FromRGB(250, 250, 248);
        _displayLink = CADisplayLink.Create(() =>
        {
            if (GalleryScene.PageNames[_page] == "skottie") SetNeedsDisplay();
        });
        _displayLink.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
        AddGestureRecognizer(new UITapGestureRecognizer(tap => Show(tap.LocationInView(this).X < Bounds.Width / 2 ? -1 : 1)));
        AddGestureRecognizer(new UISwipeGestureRecognizer(() => Show(1)) { Direction = UISwipeGestureRecognizerDirection.Left });
        AddGestureRecognizer(new UISwipeGestureRecognizer(() => Show(-1)) { Direction = UISwipeGestureRecognizerDirection.Right });
    }

    void Show(int step)
    {
        _page = step > 0 ? GalleryScene.Next(_page) : GalleryScene.Previous(_page);
        SetNeedsDisplay();
    }

    public override unsafe void Draw(CGRect rect)
    {
        var scale = (float)ContentScaleFactor;
        var (width, height) = ((int)(Bounds.Width * scale), (int)(Bounds.Height * scale));
        if (width <= 0 || height <= 0) return;
        var rowBytes = width * 4;
        if (_pixels.Length != rowBytes * height) _pixels = new byte[rowBytes * height];
        var insets = SafeAreaInsets;
        var info = new SkImageInfo(width, height, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        fixed (byte* p = _pixels)
        {
            using (var surface = SkSurfaces.WrapPixels(info, (nint)p, (nuint)rowBytes) ?? throw new InvalidOperationException("WrapPixels"))
            {
                var canvas = surface.Canvas;
                canvas.Clear(SkColor.FromRgb(250, 250, 248));
                canvas.Scale(scale, scale);
                canvas.Translate((float)insets.Left, (float)insets.Top);
                _scene.Draw(canvas, _page, (int)(Bounds.Width - insets.Left - insets.Right), (int)(Bounds.Height - insets.Top - insets.Bottom), _clock.Elapsed.TotalSeconds);
            }
            using var bitmap = new CGBitmapContext((nint)p, width, height, 8, rowBytes, _srgb, CGBitmapFlags.PremultipliedLast | CGBitmapFlags.ByteOrder32Big);
            using var image = bitmap.ToImage();
            if (image != null) UIImage.FromImage(image, scale, UIImageOrientation.Up).Draw(Bounds);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _displayLink.Invalidate();
            _scene.Dispose();
            _srgb.Dispose();
        }
        base.Dispose(disposing);
    }
}
