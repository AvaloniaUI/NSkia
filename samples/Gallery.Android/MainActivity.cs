using Android.Content;
using Android.Graphics;
using Android.Views;
using Avalonia.NSkia;
using Avalonia.NSkia.Gallery;

namespace GalleryAndroid;

/// <summary>The gallery on Android: Skia draws into the pixels of an Android bitmap. Tap the right or left half to switch pages.</summary>
[Activity(Label = "@string/app_name", MainLauncher = true, Theme = "@android:style/Theme.Material.Light.NoActionBar")]
public class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(new GalleryView(this));
    }
}

sealed class GalleryView(Context context) : View(context)
{
    readonly GalleryScene _scene = new();
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    Bitmap? _bitmap;
    int _page;
    int _insetTop, _insetBottom;

    // Apps draw edge to edge on Android 15: keep the pages clear of the status and navigation bars.
    public override WindowInsets OnApplyWindowInsets(WindowInsets? insets)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var bars = insets!.GetInsets(WindowInsets.Type.SystemBars());
            (_insetTop, _insetBottom) = (bars.Top, bars.Bottom);
        }
        Invalidate();
        return base.OnApplyWindowInsets(insets)!;
    }

    protected override void OnDraw(Canvas canvas)
    {
        if (_bitmap == null || _bitmap.Width != Width || _bitmap.Height != Height)
        {
            _bitmap?.Recycle();
            _bitmap = Bitmap.CreateBitmap(Width, Height, Bitmap.Config.Argb8888!)!;
        }
        // ARGB_8888 bitmaps store premultiplied RGBA bytes.
        var info = new SkImageInfo(Width, Height, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
        var pixels = _bitmap.LockPixels();
        try
        {
            using var surface = SkSurfaces.WrapPixels(info, pixels, (nuint)_bitmap.RowBytes) ?? throw new InvalidOperationException("WrapPixels");
            var density = Resources!.DisplayMetrics!.Density;
            surface.Canvas.Clear(SkColor.FromRgb(250, 250, 248));
            surface.Canvas.Translate(0, _insetTop);
            surface.Canvas.Scale(density, density);
            _scene.Draw(surface.Canvas, _page, (int)(Width / density), (int)((Height - _insetTop - _insetBottom) / density), _clock.Elapsed.TotalSeconds);
        }
        finally
        {
            _bitmap.UnlockPixels();
        }
        canvas.DrawBitmap(_bitmap, 0, 0, null);
        if (GalleryScene.PageNames[_page] == "skottie") PostInvalidateOnAnimation();
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e?.Action == MotionEventActions.Up)
        {
            _page = e.GetX() < Width / 2f ? GalleryScene.Previous(_page) : GalleryScene.Next(_page);
            Invalidate();
        }
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _scene.Dispose();
            _bitmap?.Recycle();
        }
        base.Dispose(disposing);
    }
}
