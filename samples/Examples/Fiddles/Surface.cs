// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace Avalonia.NSkia.Examples;

static class SurfaceFiddles
{
    [Fiddle(256, 48)]
    static unsafe void ImageInfo_Make(SkCanvas canvas)
    {
        byte[] storage =
        [
            0xCA, 0xDA, 0xCA, 0xC9, 0xA3,
            0xAC, 0xA8, 0x89, 0xA7, 0x87,
            0x9B, 0xB5, 0xE5, 0x95, 0x46,
            0x90, 0x81, 0xC5, 0x71, 0x33,
            0x75, 0x55, 0x44, 0x40, 0x30,
        ];
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.Gray_8, SkAlphaType.Opaque);
        fixed (byte* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, (nuint)(storage.Length / 5));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            canvas.Scale(8, 8);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 64)]
    static unsafe void ImageInfo_MakeA8(SkCanvas canvas)
    {
        byte[] pixels =
        [
            0x00, 0x00, 0x3f, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x7f, 0xff, 0x3f, 0x3f, 0x7f, 0x3f, 0x00,
            0x3f, 0xff, 0x7f, 0x00, 0x7f, 0xff, 0x7f, 0x00,
            0x00, 0x3f, 0x00, 0x00, 0x3f, 0x7f, 0x3f, 0x00,
            0x3f, 0x7f, 0x7f, 0x3f, 0x00, 0x00, 0x00, 0x00,
            0x7f, 0xff, 0xff, 0x7f, 0x00, 0x3f, 0x7f, 0x3f,
            0x7f, 0xff, 0xff, 0x7f, 0x00, 0x7f, 0xff, 0x7f,
            0x3f, 0x7f, 0x7f, 0x3f, 0x00, 0x3f, 0x7f, 0x3f,
        ];
        fixed (byte* p = pixels)
        {
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.MakeA8(8, 8), (nint)p, 8);
            using var paint = new SkPaint();
            var sampling = new SkSamplingOptions();
            using var image = bitmap.AsImage();
            canvas.Scale(4, 4);
            foreach (var color in new[] { SkColors.Red, SkColors.Blue, 0xFF007F00 })
            {
                paint.Color = color;
                canvas.DrawImage(image, 0, 0, sampling, paint);
                canvas.Translate(12, 0);
            }
        }
    }

    [Fiddle(256, 64)]
    static void ImageInfo_bounds(SkCanvas canvas)
    {
        canvas.Scale(.5f, .5f);
        var imageInfo = Fiddle.Source.Info;
        var bounds = imageInfo.Bounds;
        using var image = Fiddle.Source.AsImage();
        foreach (var x in new[] { 0, bounds.Width })
            foreach (var y in new[] { 0, bounds.Height })
                canvas.DrawImage(image, x, y);
    }

    [Fiddle(256, 144)]
    static void ImageInfo_makeWH(SkCanvas canvas)
    {
        var canvasImageInfo = canvas.ImageInfo;
        var canvasBounds = SkRect.Make(canvasImageInfo.Bounds);
        var sampling = new SkSamplingOptions();
        canvas.DrawImageRect(Fiddle.Image, SkRect.Make(Fiddle.Source.Bounds), canvasBounds, sampling,
            null, SkCanvas.SrcRectConstraint.Strict);
        var insetImageInfo = canvasImageInfo.WithDimensions((int)(canvasBounds.Width / 2), (int)(canvasBounds.Height / 2));
        using var inset = new SkBitmap();
        inset.AllocPixels(insetImageInfo);
        using (var offscreen = new SkCanvas(inset))
        {
            offscreen.DrawImageRect(Fiddle.Image, SkRect.Make(Fiddle.Source.Bounds), SkRect.Make(inset.Bounds),
                sampling, null, SkCanvas.SrcRectConstraint.Strict);
        }
        using var image = inset.AsImage();
        canvas.DrawImage(image, canvasBounds.Width / 4, canvasBounds.Height / 4);
    }

    [Fiddle(256, 128)]
    static void ImageInfo_MakeS32(SkCanvas canvas)
    {
        const int width = 256;
        const int height = 32;
        using var gradPaint = new SkPaint();
        using var shader = SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = width, Y = 0 },
            [SkColor4f.FromColor(0xFFAA0055), SkColor4f.FromColor(0xFF11CC88)], [], SkTileMode.Clamp);
        gradPaint.Shader = shader;
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32(width, height, SkAlphaType.Premul));
        using (var offScreen = new SkCanvas(bitmap))
            offScreen.DrawRect(SkRect.MakeWH(width, height), gradPaint);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        bitmap.AllocPixels(SkImageInfo.MakeS32(width, height, SkAlphaType.Premul));
        using (var sRGBOffscreen = new SkCanvas(bitmap))
            sRGBOffscreen.DrawRect(SkRect.MakeWH(width, height), gradPaint);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 48);
        using var noColorSpaceBitmap = new SkBitmap();
        noColorSpaceBitmap.InstallPixels(SkImageInfo.MakeN32(width, height, SkAlphaType.Premul), bitmap.GetAddr(0, 0), bitmap.RowBytes);
        using (var image = noColorSpaceBitmap.AsImage())
            canvas.DrawImage(image, 0, 96);
    }

    [Fiddle(256, 64)]
    static void Surface_makeImageSnapshot_2(SkCanvas canvas)
    {
        using var big = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        using var lil = big.MakeSurface(SkImageInfo.MakeN32(32, 32, SkAlphaType.Premul))!;
        big.Canvas.Clear(SkColors.Red);
        lil.Canvas.Clear(SkColors.Black);
        using var early = big.MakeImageSnapshot();
        lil.Draw(big.Canvas, 16, 16);
        using var later = big.MakeImageSnapshot(SkIRect.MakeLTRB(0, 0, 16, 16));
        canvas.DrawImage(early, 0, 0);
        canvas.DrawImage(later, 0, 0);
    }

    [Fiddle(256, 96)]
    static void Surface_makeSurface(SkCanvas canvas)
    {
        using var big = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        using var lil = big.MakeSurface(SkImageInfo.MakeN32(32, 32, SkAlphaType.Premul))!;
        big.Canvas.Clear(SkColors.Red);
        lil.Canvas.Clear(SkColors.Black);
        if (big.PeekPixels(out var pixmap))
        {
            using var bigBits = new SkBitmap();
            bigBits.InstallPixels(pixmap);
            using var image = bigBits.AsImage();
            canvas.DrawImage(image, 0, 0);
        }
        if (lil.PeekPixels(out pixmap))
        {
            using var lilBits = new SkBitmap();
            lilBits.InstallPixels(pixmap);
            using var image = lilBits.AsImage();
            canvas.DrawImage(image, 64, 64);
        }
    }

    [Fiddle(256, 64)]
    static void Surface_makeImageSnapshot(SkCanvas canvas)
    {
        using var big = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        using var lil = big.MakeSurface(SkImageInfo.MakeN32(32, 32, SkAlphaType.Premul))!;
        big.Canvas.Clear(SkColors.Red);
        lil.Canvas.Clear(SkColors.Black);
        using var early = big.MakeImageSnapshot();
        lil.Draw(big.Canvas, 16, 16);
        using var later = big.MakeImageSnapshot();
        canvas.DrawImage(early, 0, 0);
        canvas.DrawImage(later, 128, 0);
    }

    [Fiddle(256, 256)]
    static void Surface_MakeRenderTarget_2(SkCanvas canvas)
    {
        static void TestDraw(SkCanvas surfaceCanvas)
        {
            using var font = Fiddle.Font(32);
            using var paint = new SkPaint { AntiAlias = true, Color = 0xFFBBBBBB };
            surfaceCanvas.DrawRect(SkRect.MakeWH(128, 64), paint);
            paint.Color = SkColors.White;
            surfaceCanvas.DrawString("Text", 0, 25, font, paint);
        }
        var context = canvas.RecordingContext;
        var info = SkImageInfo.MakeN32(128, 64, SkAlphaType.Opaque);
        var y = 0;
        foreach (var geometry in new[] { SkPixelGeometry.RGB_H, SkPixelGeometry.BGR_H, SkPixelGeometry.RGB_V, SkPixelGeometry.BGR_V })
        {
            var props = new SkSurfaceProps(0, geometry);
            using var surface = (context != null
                ? SkSurfaces.RenderTarget(context, Gpu.Budgeted.No, info, 0, props)
                : SkSurfaces.Raster(info, props))!;
            TestDraw(surface.Canvas);
            surface.Draw(canvas, 0, y);
            using var image = surface.MakeImageSnapshot();
            canvas.Save();
            canvas.Scale(8, 8);
            canvas.DrawImage(image, 12, y / 8);
            canvas.Restore();
            y += 64;
        }
    }

    [Fiddle(256, 256)]
    static void Surface_readPixels_3(SkCanvas canvas)
    {
        using var surf = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        var surfCanvas = surf.Canvas;
        surfCanvas.Clear(SkColors.Green);
        using var paint = new SkPaint();
        surfCanvas.DrawOval(SkRect.MakeLTRB(2, 10, 58, 54), paint);
        var info = SkImageInfo.Make(64, 64, SkColorType.BGRA_8888, SkAlphaType.Premul);
        using var bitmap = new SkBitmap();
        bitmap.SetInfo(info);
        bitmap.AllocPixels();
        foreach (var x in new[] { 32, -32 })
            foreach (var y in new[] { 32, -32 })
                surf.ReadPixels(bitmap, x, y);
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 128)]
    static unsafe void ImageInfo_computeOffset(SkCanvas canvas)
    {
        const int rowBytes = 12;
        byte[] pixels =
        [
            0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00, 0x00, 0, 0, 0, 0,
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0, 0, 0, 0,
            0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0, 0, 0, 0,
            0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0, 0, 0, 0,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00, 0, 0, 0, 0,
            0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00, 0, 0, 0, 0,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00, 0, 0, 0, 0,
        ];
        var imageInfo = SkImageInfo.MakeA8(8, 8);
        using var paint = new SkPaint { Color = SkColors.Red };
        var sampling = new SkSamplingOptions();
        fixed (byte* p = pixels)
        {
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(imageInfo, (nint)p, rowBytes);
            using (var image = bitmap.AsImage())
            {
                canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), SkRect.MakeWH(32, 32), sampling, paint,
                    SkCanvas.SrcRectConstraint.Strict);
            }
            var offset = imageInfo.ComputeOffset(2, 3, rowBytes);
            pixels[offset] = 0x7F;
            offset = imageInfo.ComputeOffset(5, 3, rowBytes);
            pixels[offset] = 0x7F;
            bitmap.InstallPixels(imageInfo, (nint)p, rowBytes);
            using (var image = bitmap.AsImage())
            {
                canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), SkRect.MakeWH(128, 128), sampling, paint,
                    SkCanvas.SrcRectConstraint.Strict);
            }
            bitmap.Reset();
        }
    }

    [Fiddle(256, 64)]
    static unsafe void Surface_readPixels_2(SkCanvas canvas)
    {
        using var surf = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        var surfCanvas = surf.Canvas;
        surfCanvas.Clear(SkColors.Red);
        using var paint = new SkPaint();
        surfCanvas.DrawOval(SkRect.MakeLTRB(4, 8, 58, 54), paint);
        var info = SkImageInfo.Make(64, 64, SkColorType.BGRA_8888, SkAlphaType.Premul);
        var size = info.MinRowBytes * (nuint)info.Height;
        using var data = SkData.MakeUninitialized(size)!;
        new Span<byte>((void*)data.WritableData(), (int)size).Clear();
        foreach (var x in new[] { 32, -32 })
            foreach (var y in new[] { 32, -32 })
                surf.ReadPixels(info, data.WritableData(), info.MinRowBytes, x, y);
        using var image = SkImages.RasterFromData(info, data, info.MinRowBytes);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 64)]
    static void Surface_draw(SkCanvas canvas)
    {
        using var big = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        using var lil = big.MakeSurface(SkImageInfo.MakeN32(32, 32, SkAlphaType.Premul))!;
        big.Canvas.Clear(SkColors.Red);
        lil.Canvas.Clear(SkColors.Black);
        lil.Draw(big.Canvas, 16, 16);
        if (big.PeekPixels(out var pixmap))
        {
            using var bigBits = new SkBitmap();
            bigBits.InstallPixels(pixmap);
            using var image = bigBits.AsImage();
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 96)]
    static void Surface_writePixels_2(SkCanvas canvas)
    {
        using var surf = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64))!;
        var surfCanvas = surf.Canvas;
        surfCanvas.Clear(SkColors.Green);
        surf.WritePixels(Fiddle.Source, 25, 25);
        using var image = surf.MakeImageSnapshot();
        canvas.DrawImage(image, 0, 0);
    }
}
