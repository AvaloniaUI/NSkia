// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace Avalonia.NSkia.Examples;

static unsafe class PixmapFiddles
{
    [Fiddle(256, 256)]
    static void Pixmap_readPixels_4(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var info = SkImageInfo.MakeN32Premul(image.Width, image.Height);
        var rowBytes = image.Width * 4;
        var srcPixels = new int[image.Height * rowBytes];
        fixed (int* src = srcPixels)
        {
            var pixmap = new SkPixmap(info, (nint)src, (nuint)rowBytes);
            image.ReadPixels(null, pixmap, 0, 0);
            for (var index = 0; index < 3; ++index)
            {
                var dstPixels = new int[image.Height * rowBytes];
                fixed (int* dst = dstPixels)
                {
                    var dstmap = new SkPixmap(info, (nint)dst, (nuint)rowBytes);
                    pixmap.ReadPixels(dstmap);
                    using var bitmap = new SkBitmap();
                    bitmap.InstallPixels(dstmap);
                    canvas.Translate(32, 32);
                    using var result = bitmap.AsImage();
                    canvas.DrawImage(result, 0, 0);
                }
            }
        }
    }

    [Fiddle(256, 256)]
    static void Pixmap_readPixels_3(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var info = SkImageInfo.MakeN32Premul(image.Width, image.Height);
        var rowBytes = image.Width * 4;
        var srcPixels = new int[image.Height * rowBytes];
        fixed (int* src = srcPixels)
        {
            var pixmap = new SkPixmap(info, (nint)src, (nuint)rowBytes);
            image.ReadPixels(null, pixmap, 0, 0);
            foreach (var offset in new[] { 32, 64, 96 })
            {
                var dstPixels = new int[image.Height * rowBytes];
                fixed (int* dst = dstPixels)
                {
                    var dstmap = new SkPixmap(info, (nint)dst, (nuint)rowBytes);
                    pixmap.ReadPixels(dstmap, offset, 0);
                    using var bitmap = new SkBitmap();
                    bitmap.InstallPixels(dstmap);
                    canvas.Translate(32, 32);
                    using var result = bitmap.AsImage();
                    canvas.DrawImage(result, 0, 0);
                }
            }
        }
    }

    [Fiddle(256, 40)]
    static void Pixmap_writable_addr64(SkCanvas canvas)
    {
        var info = SkImageInfo.Make(3, 3, SkColorType.RGBA_F16, SkAlphaType.Premul);
        var storage = stackalloc ulong[9];
        var pixmap = new SkPixmap(info, (nint)storage, 3 * sizeof(ulong));
        var c4 = new SkColor4f { R = 1, G = 0.45f, B = 0.25f, A = 0.65f };
        pixmap.Erase(c4);
        using var bitmap = new SkBitmap();
        canvas.Scale(10, 10);
        bitmap.InstallPixels(pixmap);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        *(ulong*)pixmap.WritableAddr(1, 1) |= 0x00ff000000000000UL;
        bitmap.InstallPixels(pixmap);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 10, 0);
    }

    [Fiddle(256, 72)]
    static void Pixmap_writable_addr32(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var pixels = new int[image.Height * image.Width * 4];
        fixed (int* front = pixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.Make(image.Width, image.Height, SkColorType.N32,
                    image.AlphaType), (nint)front, (nuint)(image.Width * 4));
            image.ReadPixels(null, pixmap, 0, 0);
            for (var y = 0; y < pixmap.Height / 2; ++y)
            {
                for (var x = 0; x < pixmap.Width; ++x)
                {
                    if ((x & 4) == (y & 4))
                    {
                        *(uint*)pixmap.WritableAddr(x, y) =
                                *(uint*)pixmap.WritableAddr(pixmap.Width - x - 1, pixmap.Height - y - 1);
                    }
                }
            }
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            using var result = bitmap.AsImage();
            canvas.DrawImage(result, 0, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Pixmap_readPixels(SkCanvas canvas)
    {
        const int width = 256;
        const int height = 64;
        var pixels = new int[height * width * 4];
        var srcInfo = SkImageInfo.MakeN32Premul(width, height);
        fixed (int* front = pixels)
        {
            var srcPixmap = new SkPixmap(srcInfo, (nint)front, width * 4);
            ReadOnlySpan<SkColor4f> gradColors = [SkColor4f.FromColor(0xFFAA3300), SkColor4f.FromColor(0x7F881122)];
            using var paint = new SkPaint();
            using var shader = SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 256, Y = 0 },
                                                        gradColors, default, SkTileMode.Clamp);
            paint.Shader = shader;
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(srcPixmap);
            using var srcCanvas = new SkCanvas(bitmap);
            srcCanvas.DrawRect(SkRect.MakeWH(width, height), paint);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            var dstPixels = new int[height * width * 2];
            fixed (int* dst = dstPixels)
            {
                var dstInfo = srcInfo.WithColorType(SkColorType.ARGB_4444);
                srcPixmap.ReadPixels(dstInfo, (nint)dst, width * 2);
                var dstPixmap = new SkPixmap(dstInfo, (nint)dst, width * 2);
                bitmap.InstallPixels(dstPixmap);
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 0, 128);
            }
        }
    }

    [Fiddle(256, 64)]
    static void Pixmap_writable_addr8(SkCanvas canvas)
    {
        var storage = new byte[,] {{ 0,   0,  64,   0,  0},
                                   { 0, 128, 255, 128,  0},
                                   {64, 255, 255, 255, 64},
                                   { 0, 128, 255, 128,  0},
                                   { 0,   0,  64,   0,  0}};
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.Gray_8, SkAlphaType.Premul);
        fixed (byte* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, 5);
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            canvas.Scale(10, 10);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            *(byte*)pixmap.WritableAddr(2, 2) = 0;
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 10, 0);
        }
    }

    [Fiddle(256, 50)]
    static void Pixmap_erase(SkCanvas canvas)
    {
        var storage = stackalloc uint[2];
        var info = SkImageInfo.MakeN32Premul(1, 2);
        var pixmap = new SkPixmap(info, (nint)storage, info.MinRowBytes);
        pixmap.Erase(SkColors.Blue, new SkIRect { Left = 0, Top = 0, Right = 1, Bottom = 1 });
        pixmap.Erase(SkColors.Red, new SkIRect { Left = 0, Top = 1, Right = 1, Bottom = 2 });
        using var bitmap = new SkBitmap();
        canvas.Scale(20, 20);
        bitmap.InstallPixels(pixmap);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 50)]
    static void Pixmap_erase_3(SkCanvas canvas)
    {
        var storage = stackalloc uint[2];
        var info = SkImageInfo.MakeN32Premul(1, 2);
        var pixmap = new SkPixmap(info, (nint)storage, info.MinRowBytes);
        var topPixelBounds = new SkIRect { Left = 0, Top = 0, Right = 1, Bottom = 1 };
        pixmap.Erase(new SkColor4f { R = 0.65f, G = 0.45f, B = 0.25f, A = 1 }, topPixelBounds);
        var bottomPixelBounds = new SkIRect { Left = 0, Top = 1, Right = 1, Bottom = 2 };
        pixmap.Erase(new SkColor4f { R = 0.25f, G = 0.65f, B = 0.45f, A = 1 }, bottomPixelBounds);
        using var bitmap = new SkBitmap();
        canvas.Scale(20, 20);
        bitmap.InstallPixels(pixmap);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 64)]
    static void Pixmap_writable_addrF16(SkCanvas canvas)
    {
        var info = SkImageInfo.Make(1, 2, SkColorType.RGBA_F16, SkAlphaType.Premul);
        var storage = stackalloc ushort[2 * 4];
        var pixmap = new SkPixmap(info, (nint)storage, sizeof(ulong));
        var topPixelBounds = new SkIRect { Left = 0, Top = 0, Right = 1, Bottom = 1 };
        pixmap.Erase(new SkColor4f { R = 0.65f, G = 0.45f, B = 0.25f, A = 1 }, topPixelBounds);
        var bottomPixelBounds = new SkIRect { Left = 0, Top = 1, Right = 1, Bottom = 2 };
        pixmap.Erase(new SkColor4f { R = 0.25f, G = 0.65f, B = 0.45f, A = 1 }, bottomPixelBounds);
        using var bitmap = new SkBitmap();
        canvas.Scale(20, 20);
        bitmap.InstallPixels(pixmap);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        var pixel2 = (ushort*)pixmap.WritableAddr(0, 1);
        for (var i = 0; i < 4; ++i)
        {
            pixel2[i] = storage[i];
        }
        bitmap.InstallPixels(pixmap);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 4, 0);
    }

    [Fiddle(256, 256)]
    static void Pixmap_readPixels_2(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var info = SkImageInfo.MakeN32Premul(image.Width, image.Height);
        var rowBytes = image.Width * 4;
        var srcPixels = new int[image.Height * rowBytes];
        fixed (int* src = srcPixels)
        {
            var pixmap = new SkPixmap(info, (nint)src, (nuint)rowBytes);
            image.ReadPixels(null, pixmap, 0, 0);
            foreach (var offset in new[] { 32, 64, 96 })
            {
                var dstPixels = new int[image.Height * rowBytes];
                fixed (int* dst = dstPixels)
                {
                    pixmap.ReadPixels(info, (nint)dst, (nuint)rowBytes, offset, 0);
                    using var bitmap = new SkBitmap();
                    var dstmap = new SkPixmap(info, (nint)dst, (nuint)rowBytes);
                    bitmap.InstallPixels(dstmap);
                    canvas.Translate(32, 32);
                    using var result = bitmap.AsImage();
                    canvas.DrawImage(result, 0, 0);
                }
            }
        }
    }

    [Fiddle(256, 256)]
    static void Pixmap_scalePixels(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var info = SkImageInfo.MakeN32Premul(image.Width, image.Height);
        var rowBytes = image.Width * 4;
        var srcPixels = new int[image.Height * rowBytes];
        fixed (int* src = srcPixels)
        {
            var pixmap = new SkPixmap(info, (nint)src, (nuint)rowBytes);
            image.ReadPixels(null, pixmap, 0, 0);
            var sampling = new SkSamplingOptions(SkFilterMode.Linear, SkMipmapMode.Nearest);
            foreach (var offset in new[] { 32, 64, 96 })
            {
                info = SkImageInfo.MakeN32Premul(image.Width + offset, image.Height);
                rowBytes = info.Width * 4;
                var dstPixels = new int[image.Height * rowBytes];
                fixed (int* dst = dstPixels)
                {
                    var dstmap = new SkPixmap(info, (nint)dst, (nuint)rowBytes);
                    pixmap.ScalePixels(dstmap, sampling);
                    using var bitmap = new SkBitmap();
                    bitmap.InstallPixels(dstmap);
                    canvas.Translate(32, 32);
                    using var result = bitmap.AsImage();
                    canvas.DrawImage(result, 0, 0);
                }
            }
        }
    }

    [Fiddle(256, 128)]
    static void Pixmap_extractSubset(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var pixels = new int[image.Height * image.Width * 4];
        fixed (int* front = pixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.Make(image.Width, image.Height, SkColorType.N32,
                    image.AlphaType), (nint)front, (nuint)(image.Width * 4));
            image.ReadPixels(null, pixmap, 0, 0);
            if (pixmap.ExtractSubset(out var inset, new SkIRect { Left = 128, Top = 128, Right = 512, Bottom = 512 }))
            {
                using var bitmap = new SkBitmap();
                bitmap.InstallPixels(inset);
                using var result = bitmap.AsImage();
                canvas.DrawImage(result, 0, 0);
            }
        }
    }

    [Fiddle(256, 64)]
    static void Pixmap_writable_addr16(SkCanvas canvas)
    {
        var storage = new ushort[,] {{ 0xCABF, 0xDABE, 0xCA9D, 0xC96C, 0xA39B },
                                     { 0xACEE, 0xA87C, 0x893A, 0x4779, 0x8708 },
                                     { 0x4B7C, 0x255B, 0x2559, 0x2557, 0x4656 },
                                     { 0x9099, 0x8128, 0x2557, 0x4124, 0x3323 },
                                     { 0x7547, 0x5505, 0x4434, 0x2012, 0x0000 }};
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.ARGB_4444, SkAlphaType.Premul);
        fixed (ushort* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, (nuint)(storage.Length * sizeof(ushort) / 5));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            canvas.Scale(10, 10);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
            *(ushort*)pixmap.WritableAddr(2, 2) = 0x000F;
            bitmap.InstallPixels(pixmap);
            using (var image = bitmap.AsImage()) canvas.DrawImage(image, 10, 0);
        }
    }

    [Fiddle(256, 64)]
    static void Pixmap_reset_2(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var pixels = new int[image.Height * image.Width * 4];
        fixed (int* front = pixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.Make(image.Width, image.Height, SkColorType.N32,
                    image.AlphaType), (nint)front, (nuint)(image.Width * 4));
            image.ReadPixels(null, pixmap, 0, 0);
            var x = 0;
            foreach (var colorType in new[] { SkColorType.RGBA_8888, SkColorType.BGRA_8888 })
            {
                // SkPixmap is an immutable struct: reset(info, addr, rowBytes) is a new value.
                pixmap = new SkPixmap(SkImageInfo.Make(image.Width, image.Height, colorType,
                        image.AlphaType), (nint)front, (nuint)(image.Width * 4));
                using var bitmap = new SkBitmap();
                bitmap.InstallPixels(pixmap);
                using var result = bitmap.AsImage();
                canvas.DrawImage(result, x, 0);
                x += 128;
            }
        }
    }

    [Fiddle(256, 50)]
    static void Pixmap_erase_2(SkCanvas canvas)
    {
        var storage = stackalloc uint[2];
        var info = SkImageInfo.MakeN32Premul(1, 2);
        var pixmap = new SkPixmap(info, (nint)storage, info.MinRowBytes);
        pixmap.Erase(SkColors.Blue);
        using var bitmap = new SkBitmap();
        canvas.Scale(20, 20);
        bitmap.InstallPixels(pixmap);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }
}
