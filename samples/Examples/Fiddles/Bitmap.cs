// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace Avalonia.NSkia.Examples;

static unsafe class BitmapFiddles
{
    [Fiddle(256, 128)]
    static void Bitmap_allocPixelsFlags(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixelsFlags(SkImageInfo.MakeN32(44, 16, SkAlphaType.Premul),
                                SkBitmap.AllocFlags.ZeroPixels);
        using var offscreen = new SkCanvas(bitmap);
        using var paint = new SkPaint();
        using var font = Fiddle.Font();
        offscreen.DrawString("!@#$%", 0, 12, font, paint);
        canvas.Scale(6, 6);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
        canvas.DrawImage(image, 8, 8);
    }

    [Fiddle(256, 80)]
    static void Bitmap_eraseARGB(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32(1, 1, SkAlphaType.Premul));
        bitmap.EraseARGB(0x7f, 0xff, 0x7f, 0x3f);
        canvas.Scale(50, 50);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
        canvas.DrawImage(image, .5f, .5f);
    }

    [Fiddle(256, 160)]
    static void Bitmap_getBounds(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var bounds = new SkRect();
        source.GetBounds(ref bounds);
        bounds.Offset(100, 100);
        using var paint = new SkPaint { Color = SkColors.Gray };
        canvas.Scale(.25f, .25f);
        canvas.DrawRect(bounds, paint);
        using var image = source.AsImage();
        canvas.DrawImage(image, 40, 40);
    }

    [Fiddle(256, 70)]
    static void Bitmap_erase(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32(2, 2, SkAlphaType.Premul));
        bitmap.Erase(0x7fff7f3f, SkIRect.MakeWH(1, 1));
        bitmap.Erase(0x7f7f3fff, SkIRect.MakeXYWH(0, 1, 1, 1));
        bitmap.Erase(0x7f3fff7f, SkIRect.MakeXYWH(1, 0, 1, 1));
        bitmap.Erase(0x7f1fbf5f, SkIRect.MakeXYWH(1, 1, 1, 1));
        canvas.Scale(25, 25);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
        canvas.DrawImage(image, .5f, .5f);
    }

    [Fiddle(256, 160)]
    static void Bitmap_extractAlpha_2(SkCanvas canvas)
    {
        static float RadiusToSigma(float radius) => radius > 0 ? 0.57735f * radius + 0.5f : 0.0f;
        using SkBitmap alpha = new(), bitmap = new();
        bitmap.AllocN32Pixels(100, 100);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(0);
        using var paint = new SkPaint { AntiAlias = true, Color = SkColors.Blue, StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        offscreen.DrawCircle(50, 50, 39, paint);
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, RadiusToSigma(25));
        paint.MaskFilter = blur;
        var offset = new SkIPoint();
        bitmap.ExtractAlpha(alpha, paint, ref offset);
        paint.Color = SkColors.Red;
        var sampling = new SkSamplingOptions();
        using var bitmapImage = bitmap.AsImage();
        using var alphaImage = alpha.AsImage();
        canvas.DrawImage(bitmapImage, 0, -offset.Y, sampling, paint);
        canvas.DrawImage(alphaImage, 100 + offset.X, 0, sampling, paint);
    }

    [Fiddle(256, 160)]
    static void Bitmap_readyToDraw(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        if (source.ReadyToDraw())
        {
            using var image = source.AsImage();
            canvas.DrawImage(image, 10, 10);
        }
    }

    [Fiddle(256, 256)]
    static void Bitmap_allocN32Pixels(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocN32Pixels(64, 64);
        bitmap.EraseColor(SkColors.Transparent);
        var rng = new Random(1);
        uint RandUint(uint min, uint max) => (uint)rng.NextInt64(min, (long)max + 1);
        for (var y = 0; y < 256; y += 64)
        {
            for (var x = 0; x < 256; x += 64)
            {
                SkColor color = RandUint(0, uint.MaxValue);
                var w = RandUint(4, 32);
                var cx = RandUint(0, 64 - w);
                var h = RandUint(4, 32);
                var cy = RandUint(0, 64 - h);
                bitmap.Erase(color, SkIRect.MakeXYWH((int)cx, (int)cy, (int)w, (int)h));
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, x, y);
            }
        }
    }

    [Fiddle(256, 128)]
    static void Bitmap_extractAlpha_3(SkCanvas canvas)
    {
        using SkBitmap alpha = new(), bitmap = new();
        bitmap.AllocN32Pixels(100, 100);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(0);
        using var paint = new SkPaint { AntiAlias = true, Color = SkColors.Blue, StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        offscreen.DrawCircle(50, 50, 39, paint);
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Outer, 3);
        paint.MaskFilter = blur;
        var offset = new SkIPoint();
        bitmap.ExtractAlpha(alpha, paint, null, ref offset);
        paint.Color = SkColors.Red;
        var sampling = new SkSamplingOptions();
        using var bitmapImage = bitmap.AsImage();
        using var alphaImage = alpha.AsImage();
        canvas.DrawImage(bitmapImage, 0, -offset.Y, sampling, paint);
        canvas.DrawImage(alphaImage, 100 + offset.X, 0, sampling, paint);
    }

    [Fiddle(256, 160)]
    static void Bitmap_tryAllocN32Pixels(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        if (bitmap.TryAllocN32Pixels(80, 80))
        {
            bitmap.EraseColor(SkColors.Transparent);
            bitmap.Erase(0x7f3f7fff, SkIRect.MakeWH(50, 30));
            bitmap.Erase(0x3f7fff3f, SkIRect.MakeXYWH(20, 10, 50, 30));
            bitmap.Erase(0x5fff3f7f, SkIRect.MakeXYWH(40, 20, 50, 30));
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 0);
            foreach (var x in new[] { 0, 30, 60, 90 })
            {
                canvas.DrawImage(image, x, 70);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Bitmap_allocPixels(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        var info = SkImageInfo.Make(256, 64, SkColorType.Gray_8, SkAlphaType.Opaque);
        bitmap.AllocPixels(info, (nuint)(info.Width * info.BytesPerPixel + 64));
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Scale(.5f, .5f);
        using var sourceImage = Fiddle.Source.AsImage();
        foreach (var y in new[] { 0, 64, 128, 192 })
        {
            offscreen.DrawImage(sourceImage, 0, -y);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, y);
        }
    }

    [Fiddle(256, 50)]
    static void Bitmap_tryAllocPixels_3(SkCanvas canvas)
    {
        var set1 = new byte[] { 0xCA, 0xDA, 0xCA, 0xC9, 0xA3 };
        fixed (byte* p1 = set1)
        {
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.Make(5, 1, SkColorType.Gray_8, SkAlphaType.Opaque), (nint)p1, 5);
            canvas.Scale(10, 50);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            if (bitmap.TryAllocPixels())
            {
                bitmap.EraseColor(SkColors.Black);
                using (var image = bitmap.AsImage()) canvas.DrawImage(image, 8, 0);
                bitmap.Pixels = (nint)p1;
                using (var image = bitmap.AsImage()) canvas.DrawImage(image, 16, 0);
            }
        }
    }

    [Fiddle(256, 20)]
    static void Bitmap_notifyPixelsChanged(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.SetInfo(SkImageInfo.Make(1, 1, SkColorType.RGBA_8888, SkAlphaType.Opaque));
        bitmap.AllocPixels();
        bitmap.EraseColor(SkColors.Red);
        canvas.Scale(16, 16);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        *(uint*)bitmap.Pixels = SkColors.PreMultiplyColor(SkColors.Blue);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 2, 0);
        bitmap.NotifyPixelsChanged();
        *(uint*)bitmap.Pixels = SkColors.PreMultiplyColor(SkColors.Green);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 4, 0);
    }

    [Fiddle(256, 256)]
    static void Bitmap_getBounds_2(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var bounds = new SkIRect();
        source.GetBounds(ref bounds);
        bounds.Inset(100, 100);
        using var bitmap = new SkBitmap();
        source.ExtractSubset(bitmap, bounds);
        canvas.Scale(.5f, .5f);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 10, 10);
    }

    [Fiddle(256, 256)]
    static void Bitmap_tryAllocPixels(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        var info = SkImageInfo.Make(64, 256, SkColorType.Gray_8, SkAlphaType.Opaque);
        if (bitmap.TryAllocPixels(info, 0))
        {
            using var offscreen = new SkCanvas(bitmap);
            offscreen.Scale(.5f, .5f);
            using var sourceImage = Fiddle.Source.AsImage();
            foreach (var x in new[] { 0, 64, 128, 192 })
            {
                offscreen.DrawImage(sourceImage, -x, 0);
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, x, 0);
            }
        }
    }

    [Fiddle(256, 128)]
    static void Bitmap_readPixels(SkCanvas canvas)
    {
        const int width = 256;
        const int height = 64;
        var srcInfo = SkImageInfo.MakeN32Premul(width, height);
        ReadOnlySpan<SkColor4f> colors = [SkColors4f.Red, SkColors4f.Blue.WithAlpha(0.5f)];
        using var paint = new SkPaint();
        using var shader = SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 256, Y = 0 }, colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(srcInfo);
        using var srcCanvas = new SkCanvas(bitmap);
        srcCanvas.DrawRect(SkRect.MakeWH(width, height), paint);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        var dstInfo = srcInfo.WithColorType(SkColorType.ARGB_4444);
        var dstPixels = new short[height * width];
        fixed (short* dst = dstPixels)
        {
            bitmap.ReadPixels(dstInfo, (nint)dst, width * 2, 0, 0);
            var dstPixmap = new SkPixmap(dstInfo, (nint)dst, width * 2);
            bitmap.InstallPixels(dstPixmap);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 64);
        }
    }

    [Fiddle(256, 100)]
    static void Bitmap_extractAlpha(SkCanvas canvas)
    {
        using SkBitmap alpha = new(), bitmap = new();
        bitmap.AllocN32Pixels(100, 100);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(0);
        using var paint = new SkPaint { AntiAlias = true, Color = SkColors.Blue, StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        offscreen.DrawCircle(50, 50, 39, paint);
        bitmap.ExtractAlpha(alpha);
        paint.Color = SkColors.Red;
        var sampling = new SkSamplingOptions();
        using var bitmapImage = bitmap.AsImage();
        using var alphaImage = alpha.AsImage();
        canvas.DrawImage(bitmapImage, 0, 0, sampling, paint);
        canvas.DrawImage(alphaImage, 100, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void Bitmap_installPixels_2(SkCanvas canvas)
    {
        var rng = new Random(1);
        using var bitmap = new SkBitmap();
        const int width = 8;
        const int height = 8;
        var pixels = new uint[width * height];
        for (var x = 0; x < width * height; ++x)
        {
            pixels[x] = (uint)rng.NextInt64(0, (long)uint.MaxValue + 1);
        }
        var info = SkImageInfo.MakeN32(width, height, SkAlphaType.Unpremul);
        fixed (uint* p = pixels)
        {
            if (bitmap.InstallPixels(info, (nint)p, info.MinRowBytes))
            {
                canvas.Scale(32, 32);
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 0, 0);
            }
        }
    }

    [Fiddle(256, 128)]
    static void Bitmap_readPixels_3(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var srcPixels = new int[source.Height * source.Width * 8];
        fixed (int* front = srcPixels)
        {
            for (var i = 0; i < 2; ++i)
            {
                var pixmap = new SkPixmap(SkImageInfo.Make(source.Width * 2, source.Height,
                                          i != 0 ? SkColorType.RGBA_8888 : SkColorType.BGRA_8888, SkAlphaType.Premul),
                                          (nint)(front + i * source.Width), source.RowBytes * 2);
                source.ReadPixels(pixmap);
            }
            canvas.Scale(.25f, .25f);
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.MakeN32Premul(source.Width * 2, source.Height),
                                 (nint)front, source.RowBytes * 2);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 96)]
    static void Bitmap_setInfo(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.SetInfo(SkImageInfo.MakeN32(44, 16, SkAlphaType.Opaque));
        bitmap.AllocPixels();
        bitmap.EraseColor(SkColors.Green);
        using var offscreen = new SkCanvas(bitmap);
        using var paint = new SkPaint();
        using var font = Fiddle.Font();
        offscreen.DrawString("!@#$%", 0, 12, font, paint);
        canvas.Scale(6, 6);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 140)]
    static void Bitmap_setPixelRef(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        using var bitmap = new SkBitmap();
        bitmap.SetInfo(SkImageInfo.Make(source.Width - 5, source.Height - 5,
                       SkColorType.Gray_8, SkAlphaType.Opaque), source.RowBytes);
        bitmap.SetPixelRef(source.PixelRef, 5, 5);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 10, 10);
    }

    [Fiddle(256, 256)]
    static void Bitmap_writePixels(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var width = image.Width;
        var height = image.Height;
        var srcPixels = new int[height * width * 4];
        fixed (int* front = srcPixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(width, height), (nint)front, (nuint)(width * 4));
            image.ReadPixels(null, pixmap, 0, 0);
            canvas.Scale(.5f, .5f);
            width /= 4;
            height /= 4;
            for (var y = 0; y < 4; ++y)
            {
                for (var x = 0; x < 4; ++x)
                {
                    using var bitmap = new SkBitmap();
                    bitmap.AllocPixels(SkImageInfo.MakeN32Premul(width, height));
                    bitmap.WritePixels(pixmap, -y * width, -x * height);
                    using var tile = bitmap.AsImage();
                    canvas.DrawImage(tile, x * width, y * height);
                }
            }
        }
    }

    [Fiddle(256, 80)]
    static void Bitmap_writePixels_2(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32Premul(2, 2));
        bitmap.EraseColor(SkColors.Green);
        uint color = 0xFF5599BB;
        var src = new SkPixmap(SkImageInfo.MakeN32Premul(1, 1), (nint)(&color), 4);
        bitmap.WritePixels(src);
        canvas.Scale(40, 40);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 64)]
    static void Bitmap_installPixels_3(SkCanvas canvas)
    {
        var storage = new byte[,] {{ 0xCA, 0xDA, 0xCA, 0xC9, 0xA3 },
                                   { 0xAC, 0xA8, 0x89, 0x47, 0x87 },
                                   { 0x4B, 0x25, 0x25, 0x25, 0x46 },
                                   { 0x90, 0x81, 0x25, 0x41, 0x33 },
                                   { 0x75, 0x55, 0x44, 0x20, 0x00 }};
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.Gray_8, SkAlphaType.Opaque);
        fixed (byte* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, (nuint)(storage.Length / 5));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            canvas.Scale(10, 10);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            *(byte*)pixmap.WritableAddr(2, 2) = 0xFF;
            bitmap.InstallPixels(pixmap);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 10, 0);
        }
    }

    [Fiddle(256, 64)]
    static void Bitmap_bounds(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        canvas.Scale(.5f, .5f);
        var bounds = source.Bounds;
        using var image = source.AsImage();
        foreach (var x in new[] { 0, bounds.Width })
        {
            foreach (var y in new[] { 0, bounds.Height })
            {
                canvas.DrawImage(image, x, y);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Bitmap_readPixels_2(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var srcPixels = new int[source.Height * (int)source.RowBytes];
        fixed (int* front = srcPixels)
        {
            for (var y = 0; y < 4; ++y)
            {
                for (var x = 0; x < 4; ++x)
                {
                    var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(source.Width / 4, source.Height / 4),
                            (nint)(front + x * source.Height * source.Width / 4 +
                            y * source.Width / 4), source.RowBytes);
                    source.ReadPixels(pixmap, x * source.Width / 4, y * source.Height / 4);
                }
            }
            canvas.Scale(.5f, .5f);
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.MakeN32Premul(source.Width, source.Height),
                                 (nint)front, source.RowBytes);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 20)]
    static void Bitmap_eraseColor(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32(1, 1, SkAlphaType.Opaque));
        bitmap.EraseColor(SkColors.Red);
        canvas.Scale(16, 16);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 50)]
    static void Bitmap_setPixels(SkCanvas canvas)
    {
        var set1 = new byte[] { 0xCA, 0xDA, 0xCA, 0xC9, 0xA3 };
        var set2 = new byte[] { 0xAC, 0xA8, 0x89, 0x47, 0x87 };
        fixed (byte* p1 = set1, p2 = set2)
        {
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.Make(5, 1, SkColorType.Gray_8, SkAlphaType.Opaque), (nint)p1, 5);
            canvas.Scale(10, 50);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            bitmap.Pixels = (nint)p2;
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 10, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Bitmap_tryAllocPixels_2(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        if (bitmap.TryAllocPixels(SkImageInfo.Make(64, 64, SkColorType.Gray_8, SkAlphaType.Opaque)))
        {
            using var offscreen = new SkCanvas(bitmap);
            offscreen.Scale(.25f, .5f);
            using var sourceImage = Fiddle.Source.AsImage();
            foreach (var y in new[] { 0, 64, 128, 192 })
            {
                offscreen.DrawImage(sourceImage, -y, -y);
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, y, y);
            }
        }
    }
}
