// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace Avalonia.NSkia.Examples;

static unsafe class ImageFiddles
{
    [Fiddle(256, 256)]
    static void alphaimage_shader_colorfilter(SkCanvas canvas)
    {
        static SkImage? AlphaImage()
        {
            using var s = SkSurfaces.Raster(SkImageInfo.MakeA8(64, 64));
            s!.Canvas.Clear(SkColor.FromArgb(0x80, 0x00, 0x00, 0x00));
            return s.MakeImageSnapshot();
        }
        static SkShader? LinearGradient()
        {
            ReadOnlySpan<SkColor4f> gc = [SkColors4f.Red, SkColors4f.Green, SkColors4f.Magenta];
            return SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 64, Y = 64 }, gc, default, (SkTileMode)0);
        }
        static SkColorFilter? ColorFilter()
        {
            ReadOnlySpan<float> colorMatrix = [
                1, 0, 0, 0, 0,
                0, 0, 1, 0, 0,
                0, 1, 0, 0, 0,
                0, 0, 0, 1, 0];
            return SkColorFilters.Matrix(colorMatrix);
        }
        using var p = new SkPaint();
        using var shader = LinearGradient();
        using var filter = ColorFilter();
        p.Shader = shader;
        p.ColorFilter = filter;
        using var i = AlphaImage();
        canvas.Scale(2, 2);
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(i, 32, 32, sampling, p);
    }

    [Fiddle(256, 96)]
    static void Image_colorType(SkCanvas canvas)
    {
        string[] colors = [
            "Unknown", "Alpha_8", "RGB_565", "ARGB_4444", "RGBA_8888", "RGB_888x",
            "BGRA_8888", "RGBA_1010102", "RGB_101010x", "Gray_8", "RGBA_F16Norm",
            "RGBA_F16"
        ];
        var image = Fiddle.Image;
        var colorType = image.ColorType;
        canvas.DrawImage(image, 16, 0);
        using var defaultFont = Fiddle.Font();
        using var paint = new SkPaint();
        canvas.DrawString(colors[(int)colorType], 20, image.Height + 20, defaultFont, paint);
    }

    [Fiddle(256, 256)]
    static void Image_readPixels(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        canvas.Scale(.5f, .5f);
        const int width = 32;
        const int height = 32;
        var dstPixels = new int[height * width * 4];
        var info = SkImageInfo.MakeN32Premul(width, height);
        fixed (int* front = dstPixels)
        {
            for (var y = 0; y < 512; y += height)
            {
                for (var x = 0; x < 512; x += width)
                {
                    if (image.ReadPixels(null, info, (nint)front, width * 4, x, y))
                    {
                        var dstPixmap = new SkPixmap(info, (nint)front, width * 4);
                        using var bitmap = new SkBitmap();
                        bitmap.InstallPixels(dstPixmap);
                        using var tile = bitmap.AsImage();
                        canvas.DrawImage(tile, 0, 0);
                    }
                    canvas.Translate(48, 0);
                }
                canvas.Translate(-16 * 48, 48);
            }
        }
    }

    [Fiddle(256, 50)]
    static void Image_RasterFromPixmapCopy(SkCanvas canvas)
    {
        var storage = new byte[,] {{ 0xCA, 0xDA, 0xCA, 0xC9, 0xA3 },
                                   { 0xAC, 0xA8, 0x89, 0xA7, 0x87 },
                                   { 0x9B, 0xB5, 0xE5, 0x95, 0x46 },
                                   { 0x90, 0x81, 0xC5, 0x71, 0x33 },
                                   { 0x75, 0x55, 0x44, 0x40, 0x30 }};
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.Gray_8, SkAlphaType.Opaque);
        fixed (byte* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, (nuint)(storage.Length / 5));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            using var image = SkImages.RasterFromPixmapCopy(pixmap);
            *(byte*)pixmap.WritableAddr(2, 2) = 0x00;
            canvas.Scale(10, 10);
            using var bitmapImage = bitmap.AsImage();
            canvas.DrawImage(bitmapImage, 0, 0);
            canvas.DrawImage(image, 10, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Image_encodeToData_2(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        canvas.Scale(4, 4);
        var subset = new SkIRect { Left = 136, Top = 32, Right = 200, Bottom = 96 };
        var data = image.RefEncodedData();
        if (data == null)
        {
            using var options = new SkPngEncoder.Options();
            data = SkPngEncoder.Encode(null, image, options);
        }
        using (data)
        {
            using var decoded = SkImages.DeferredFromEncodedData(data);
            using var eye = decoded!.MakeSubset(null, subset, default);
            canvas.DrawImage(eye, 0, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Image_DeferredFromEncodedData(SkCanvas canvas)
    {
        var x = 0;
        foreach (var quality in new[] { 100, 50, 10, 1 })
        {
            using var options = new SkJpegEncoder.Options { Quality = quality };
            using var data = SkJpegEncoder.Encode(null, Fiddle.Image, options);
            using var image = SkImages.DeferredFromEncodedData(data);
            canvas.DrawImage(image, x, 0);
            x += 64;
        }
    }

    [Fiddle(256, 256)]
    static void Image_makeShader(SkCanvas canvas)
    {
        var matrix = new SkMatrix();
        matrix.SetRotate(45);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        using var shader = Fiddle.Image.MakeShader(SkTileMode.Repeat, SkTileMode.Mirror, sampling, matrix);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 50)]
    static void Image_FromBitmap(SkCanvas canvas)
    {
        var storage = new byte[,] {{0xCA, 0xDA, 0xCA, 0xC9, 0xA3},
                                   {0xAC, 0xA8, 0x89, 0xA7, 0x87},
                                   {0x9B, 0xB5, 0xE5, 0x95, 0x46},
                                   {0x90, 0x81, 0xC5, 0x71, 0x33},
                                   {0x75, 0x55, 0x44, 0x40, 0x30}};
        var imageInfo = SkImageInfo.Make(5, 5, SkColorType.Gray_8, SkAlphaType.Opaque);
        fixed (byte* p = storage)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, (nuint)(storage.Length / 5));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            using var image1 = bitmap.AsImage();
            bitmap.SetImmutable();
            using var image2 = bitmap.AsImage();
            *(byte*)pixmap.WritableAddr(2, 2) = 0x00;
            canvas.Scale(10, 10);
            canvas.DrawImage(image1, 0, 0);
            canvas.DrawImage(image2, 10, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Image_bounds(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var bounds = image.Bounds;
        foreach (var x in new[] { 0, bounds.Width })
        {
            foreach (var y in new[] { 0, bounds.Height })
            {
                canvas.DrawImage(image, x, y);
            }
        }
    }

    [Fiddle(256, 256)]
    static void makeRasterImage_fail(SkCanvas canvas)
    {
        using var raster = Fiddle.Image.MakeRasterImage(null);
        canvas.DrawImage(raster, 0, 0);
    }

    [Fiddle(256, 128)]
    static void Image_scalePixels(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var quarterWidth = image.Width / 16;
        var rowBytes = quarterWidth * 4;
        var quarterHeight = image.Height / 16;
        var srcPixels = new int[quarterHeight * rowBytes];
        fixed (int* front = srcPixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(quarterWidth, quarterHeight), (nint)front, (nuint)rowBytes);
            canvas.Scale(4, 4);
            SkSamplingOptions[] samplings = [
                new SkSamplingOptions(),
                new SkSamplingOptions(SkFilterMode.Linear),
                new SkSamplingOptions(SkFilterMode.Linear, SkMipmapMode.Linear),
                new SkSamplingOptions(new SkCubicResampler { B = 1.0f / 3, C = 1.0f / 3 }),
            ];
            for (var index = 0; index < samplings.Length; ++index)
            {
                image.ScalePixels(pixmap, samplings[index]);
                using var filtered = SkImages.RasterFromPixmap(pixmap, null, 0);
                canvas.DrawImage(filtered, 16 * index, 0);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Image_makeShader_2(SkCanvas canvas)
    {
        var matrix = new SkMatrix();
        matrix.SetRotate(45);
        matrix.PostTranslate(125, 30);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        using var shader = Fiddle.Image.MakeShader(sampling, matrix);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Image_RasterFromData(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var rowBytes = (nuint)(image.Width * SkImageInfoFunctions.ColorTypeBytesPerPixel(SkColorType.RGBA_8888));
        using var data = SkData.MakeUninitialized(rowBytes * (nuint)image.Height);
        var dstInfo = SkImageInfo.MakeN32(image.Width, image.Height, SkAlphaType.Premul);
        image.ReadPixels(null, dstInfo, data!.WritableData(), rowBytes, 0, 0, SkImage.CachingHint.Allow);
        var ii = dstInfo.WithColorType(SkColorType.RGBA_8888);
        using var raw = SkImages.RasterFromData(ii, data, rowBytes);
        canvas.DrawImage(image, 0, 0);
        canvas.DrawImage(raw, 128, 0);
    }

    [Fiddle(256, 256)]
    static void Image_readPixels_2(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var rowBytes = image.Width * 4;
        var quarterWidth = image.Width / 4;
        var quarterHeight = image.Height / 4;
        var srcPixels = new int[image.Height * rowBytes];
        fixed (int* front = srcPixels)
        {
            for (var y = 0; y < 4; ++y)
            {
                for (var x = 0; x < 4; ++x)
                {
                    var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(quarterWidth, quarterHeight),
                            (nint)(front + x * image.Height * quarterWidth +
                            y * quarterWidth), (nuint)rowBytes);
                    image.ReadPixels(null, pixmap, x * quarterWidth, y * quarterHeight);
                }
            }
            canvas.Scale(.5f, .5f);
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.MakeN32Premul(image.Width, image.Height),
                                 (nint)front, (nuint)rowBytes);
            using var result = bitmap.AsImage();
            canvas.DrawImage(result, 0, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Image_Filter_Methods(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 2 };
        paint.SetStyle(SkPaint.Style.Stroke);
        using var region = new SkRegion();
        region.ApplyOp(new SkIRect { Left = 10, Top = 10, Right = 50, Bottom = 50 }, SkRegion.Op.Union);
        region.ApplyOp(new SkIRect { Left = 10, Top = 50, Right = 90, Bottom = 90 }, SkRegion.Op.Union);
        using (var blur = SkImageFilters.Blur(5.0f, 5.0f, null))
        {
            paint.ImageFilter = blur;
            canvas.DrawRegion(region, paint);
        }
        paint.ImageFilter = null;
        using var maskBlur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 5);
        paint.MaskFilter = maskBlur;
        canvas.Translate(100, 100);
        canvas.DrawRegion(region, paint);
    }

    [Fiddle(256, 256)]
    static void Image_encodeToData(SkCanvas canvas)
    {
        canvas.Scale(4, 4);
        var subset = new SkIRect { Left = 0, Top = 0, Right = 16, Bottom = 64 };
        var x = 0;
        foreach (var quality in new[] { 0, 10, 50, 100 })
        {
            using var options = new SkJpegEncoder.Options { Quality = quality };
            using var data = SkJpegEncoder.Encode(null, Fiddle.Image, options);
            using var decoded = SkImages.DeferredFromEncodedData(data);
            using var filtered = decoded!.MakeSubset(null, subset, default);
            canvas.DrawImage(filtered, x, 0);
            x += 16;
        }
    }

    [Fiddle(256, 256)]
    static void Image_makeWithFilter(SkCanvas canvas)
    {
        const double frame = 0.5;
        var image = Fiddle.Image;
        using var shadowFilter = SkImageFilters.DropShadow(
                -10.0f * (float)frame, 5.0f * (float)frame, 3.0f, 3.0f, SkColors.Blue, null);
        using var offsetFilter = SkImageFilters.Offset(40, 40, shadowFilter);
        var subset = image.Bounds;
        var clipBounds = image.Bounds;
        clipBounds.Outset(60, 60);
        var outSubset = new SkIRect();
        var offset = new SkIPoint();
        using var filtered = SkImages.MakeWithFilter(image, offsetFilter, subset, clipBounds, ref outSubset, ref offset);
        using var paint = new SkPaint { AntiAlias = true };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawLine(0, 0, offset.X, offset.Y, paint);
        canvas.Translate(offset.X, offset.Y);
        canvas.DrawImage(filtered, 0, 0);
        canvas.DrawRect(SkRect.Make(outSubset), paint);
    }

    [Fiddle(256, 256)]
    static void Image_makeSubset(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        canvas.Scale(.5f, .5f);
        const int width = 64;
        const int height = 64;
        for (var y = 0; y < 512; y += height)
        {
            for (var x = 0; x < 512; x += width)
            {
                using var subset = image.MakeSubset(null, new SkIRect { Left = x, Top = y, Right = x + width, Bottom = y + height }, default);
                canvas.DrawImage(subset, x * 3 / 2, y * 3 / 2);
            }
        }
    }

    [Fiddle(512, 512)]
    static void subset_example(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        canvas.DrawColor(SkColors.White);
        const int N = 8;
        var shuffle = new int[N * N];
        for (var i = 0; i < N * N; ++i)
        {
            shuffle[i] = i;
        }
        var rand = new Random(0);
        for (var i = 0; i < N * N; ++i)
        {
            var j = rand.Next() % (N * N - i) + i;
            (shuffle[i], shuffle[j]) = (shuffle[j], shuffle[i]);
        }
        var w = (source.Width - 1) / N + 1;
        var h = (source.Height - 1) / N + 1;
        for (var i = 0; i < N; ++i)
        {
            for (var j = 0; j < N; ++j)
            {
                var x = shuffle[N * i + j] % N;
                var y = shuffle[N * i + j] / N;
                using var subset = new SkBitmap();
                source.ExtractSubset(subset, SkIRect.MakeXYWH(w * x, h * y, w, h));
                using var image = subset.AsImage();
                canvas.DrawImage(image, w * i, h * j);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Image_DeferredFromPicture(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var recorder = new SkPictureRecorder();
        var recordingCanvas = recorder.BeginRecording(50, 50)!;
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xff007f00 })
        {
            paint.Color = color;
            recordingCanvas.DrawRect(new SkRect { Left = 10, Top = 10, Right = 30, Bottom = 40 }, paint);
            recordingCanvas.Translate(10, 10);
            recordingCanvas.Scale(1.2f, 1.4f);
        }
        using var playback = recorder.FinishRecordingAsPicture();
        int x = 0, y = 0;
        foreach (var alpha in new byte[] { 70, 140, 210 })
        {
            paint.Alpha = (byte)(alpha);
            using var srgbColorSpace = SkColorSpace.MakeSRGB();
            using var image = SkImages.DeferredFromPicture(
                    playback, new SkISize { Width = 50, Height = 50 }, null, paint, SkImages.BitDepth.U8, srgbColorSpace);
            canvas.DrawImage(image, x, y);
            x += 70; y += 70;
        }
    }

    [Fiddle(512, 512)]
    static void upscale_checkerboard(SkCanvas canvas)
    {
        var p = stackalloc uint[] { 0xFFFFFFFF, 0xFF000000, 0xFF000000, 0xFFFFFFFF };
        var info = SkImageInfo.MakeN32Premul(2, 2);
        using var img = SkImages.RasterFromPixmapCopy(new SkPixmap(info, (nint)p, 8));
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        using var shader = img!.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, sampling);
        paint.Shader = shader;
        canvas.Translate(20, 20);
        canvas.Scale(20, 20);
        canvas.DrawRect(new SkRect { Left = 0, Top = 0, Right = 20, Bottom = 20 }, paint);
    }
}
