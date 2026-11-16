// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace NSkia.Examples;

static class ColorFiddles
{
    [Fiddle(256, 256)]
    static void alpha_bitmap_color_filter_mask_filter(SkCanvas canvas)
    {
        static SkBitmap MakeAlphaImage(int w, int h)
        {
            var bm = new SkBitmap();
            bm.AllocPixels(SkImageInfo.MakeA8(w, h));
            bm.EraseARGB(10, 0, 0, 0);
            var pixmap = bm.Pixmap;
            for (var y = 0; y < bm.Height; ++y)
            {
                var row = pixmap.GetRow(y);
                for (var x = y; x < bm.Width; ++x)
                    row[x] = 0xFF;
            }
            bm.SetImmutable();
            return bm;
        }
        static SkColorFilter? MakeColorFilter() => SkColorFilters.Matrix([
            1, 0, 0, 0, 0,
            0, 1, 0, 0, 0,
            0, 0, 0.5f, 0.5f, 0,
            0, 0, 0.5f, 0.5f, 0]);
        using var bitmap = MakeAlphaImage(96, 96);
        using var image = bitmap.AsImage();
        var sampling = new SkSamplingOptions();
        using var paint = new SkPaint();
        using var filter = MakeColorFilter();
        paint.ColorFilter = filter;
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 10.0f, false);
        paint.MaskFilter = blur;
        canvas.DrawImage(image, 16, 16, sampling, paint);
        paint.ColorFilter = null;
        using var cyan = SkShaders.Color(SkColors.Cyan);
        paint.Shader = cyan;
        canvas.DrawImage(image, 144, 16, sampling, paint);
        paint.ColorFilter = filter;
        canvas.DrawImage(image, 16, 144, sampling, paint);
        paint.MaskFilter = null;
        canvas.DrawImage(image, 144, 144, sampling, paint);
    }

    [Fiddle(256, 128)]
    static unsafe void Alpha_Constants_b(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var srcPixels = new uint[source.Width * source.Height];
        fixed (uint* p = srcPixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(source.Width, source.Height), (nint)p, source.RowBytes);
            source.ReadPixels(pixmap, 0, 0);
            for (var y = 0; y < source.Height; ++y)
            {
                for (var x = 0; x < source.Width; ++x)
                {
                    var pixel = srcPixels[y * source.Width + x];
                    var color = SkUnPreMultiply.PMColorToColor(pixel);
                    if (color.A == SkColors.SKAlphaOPAQUE)
                        srcPixels[y * source.Width + x] = SkColors.Green.Value;
                }
            }
            using var image = SkImages.RasterFromPixmapCopy(pixmap);
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 128)]
    static unsafe void Alpha_Constants_a(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var width = source.Width;
        var srcPixels = new uint[width * source.Height];
        fixed (uint* p = srcPixels)
        {
            var pixmap = new SkPixmap(SkImageInfo.MakeN32Premul(width, source.Height), (nint)p, source.RowBytes);
            source.ReadPixels(pixmap, 0, 0);
            for (var y = 0; y < source.Height / 16; ++y)
            {
                for (var x = 0; x < width / 16; ++x)
                {
                    var blockStart = y * width * 16 + x * 16;
                    var transparentCount = 0;
                    for (var fillY = 0; fillY < 16; ++fillY)
                    {
                        for (var fillX = 0; fillX < 16; ++fillX)
                        {
                            var color = SkUnPreMultiply.PMColorToColor(srcPixels[blockStart + fillX]);
                            if (color.A == SkColors.SKAlphaTRANSPARENT) transparentCount++;
                        }
                        blockStart += width;
                    }
                    if (transparentCount > 200)
                    {
                        blockStart = y * width * 16 + x * 16;
                        for (var fillY = 0; fillY < 16; ++fillY)
                        {
                            for (var fillX = 0; fillX < 16; ++fillX)
                                srcPixels[blockStart + fillX] = SkColors.Red.Value;
                            blockStart += width;
                        }
                    }
                }
            }
            using var image = SkImages.RasterFromPixmapCopy(pixmap);
            canvas.DrawImage(image, 0, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Color_Filter_Methods(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var filter = SkColorFilters.Lighting(0xFFFFFF, 0xFF0000);
        paint.ColorFilter = filter;
        foreach (var c in new[] { SkColors.Black, SkColors.Green })
        {
            paint.Color = c;
            canvas.DrawRect(SkRect.MakeXYWH(10, 10, 50, 50), paint);
            paint.Alpha = (byte)(0x80);
            canvas.DrawRect(SkRect.MakeXYWH(60, 60, 50, 50), paint);
            canvas.Translate(100, 0);
        }
    }

    [Fiddle(256, 256)]
    static void ColorGetA(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Red };
        using var defaultFont = Fiddle.Font();
        for (var alpha = 255; alpha >= 0; alpha -= 17)
        {
            paint.Alpha = (byte)((uint)alpha);
            canvas.DrawRect(SkRect.MakeLTRB(5, 5, 100, 20), paint);
            var alphaInPaint = paint.Color.A;
            canvas.DrawString(alphaInPaint.ToString(), 110, 18, defaultFont, paint);
            canvas.Translate(0, 15);
        }
    }

    [Fiddle(256, 128)]
    static void color_filter_vs_colorFilterImageFilter_saveLayer(SkCanvas canvas)
    {
        static SkColorFilter? Saturate() => SkColorFilters.Matrix([
            1.75f, 0, 0, 0, 0,
            0, 1.75f, 0, 0, 0,
            0, 0, 1.75f, 0, 0,
            0, 0, 0, 1, 0]);
        var sampling = new SkSamplingOptions();
        using var paint = new SkPaint();
        using var filter = Saturate();
        paint.ColorFilter = filter;
        canvas.DrawImageRect(Fiddle.Image, SkRect.MakeLTRB(0, 0, 128, 128), sampling, paint);
        using var paint2 = new SkPaint();
        using var filter2 = Saturate();
        using var imageFilter = SkImageFilters.ColorFilter(filter2, null);
        paint2.ImageFilter = imageFilter;
        var saveCount = canvas.SaveCount;
        canvas.SaveLayer(null, paint2);
        canvas.DrawImageRect(Fiddle.Image, SkRect.MakeLTRB(128, 0, 256, 128), sampling);
        canvas.RestoreToCount(saveCount);
    }

    [Fiddle(256, 256)]
    static void Color(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawColor(0xFF00FF00, SkBlendMode.Color);
    }

    static readonly (SkColorType Type, string Name)[] s_colorTypes =
    [
        (SkColorType.Unknown, "Unknown"), (SkColorType.Alpha_8, "Alpha_8"), (SkColorType.RGB_565, "RGB_565"),
        (SkColorType.ARGB_4444, "ARGB_4444"), (SkColorType.RGBA_8888, "RGBA_8888"), (SkColorType.RGB_888x, "RGB_888x"),
        (SkColorType.BGRA_8888, "BGRA_8888"), (SkColorType.RGBA_1010102, "RGBA_1010102"),
        (SkColorType.RGB_101010x, "RGB_101010x"), (SkColorType.Gray_8, "Gray_8"), (SkColorType.RGBA_F16, "RGBA_F16"),
    ];

    static SkFont MonospaceFont(float size)
    {
        using var typeface = Fiddle.FontManager.MatchFamilyStyle("monospace", new SkFontStyle());
        return new SkFont(typeface ?? Fiddle.Typeface, size);
    }

    [Fiddle(256, 192)]
    static void ColorTypeIsAlwaysOpaque(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = MonospaceFont(10);
        var y = 15;
        canvas.DrawString("    colorType  bytes", 10, y, font, paint);
        foreach (var (colorType, name) in s_colorTypes)
        {
            var result = SkImageInfoFunctions.SkColorTypeIsAlwaysOpaque(colorType);
            var text = $"{name,13} {(result ? "true" : "false"),6}";
            canvas.DrawString(text, 10, y += 14, font, paint);
        }
    }

    [Fiddle(256, 64)]
    static unsafe void Color_Type_Gray_8(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.Gray_8, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        byte[] gray8 = [0xFF, 0xBB, 0x77, 0x33];
        fixed (byte* p = gray8)
        {
            var grayPixmap = new SkPixmap(imageInfo, (nint)p, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(grayPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
        }
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_ARGB_4444(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.ARGB_4444, SkAlphaType.Premul);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static ushort Pack4444(uint a, uint r, uint g, uint b) => (ushort)((a << 0) | (b << 4) | (g << 8) | (r << 12));
        ushort[] red4444 = [Pack4444(0xF, 0xF, 0x0, 0x0), Pack4444(0xF, 0xb, 0x0, 0x0),
                            Pack4444(0xF, 0x7, 0x0, 0x0), Pack4444(0xF, 0x3, 0x0, 0x0)];
        ushort[] blue4444 = [Pack4444(0xF, 0x0, 0x0, 0xF), Pack4444(0xF, 0x0, 0x0, 0xb),
                             Pack4444(0xF, 0x0, 0x0, 0x7), Pack4444(0xF, 0x0, 0x0, 0x3)];
        fixed (ushort* red = red4444)
        fixed (ushort* blue = blue4444)
        {
            var redPixmap = new SkPixmap(imageInfo, (nint)red, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(redPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            var bluePixmap = new SkPixmap(imageInfo, (nint)blue, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(bluePixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Color_Wheel(SkCanvas canvas)
    {
        static void DrawColorWheel(SkCanvas canvas, float scale)
        {
            var stroke = scale * 3 / 64;
            var size = scale * 9 / 32;
            var saveCount = canvas.Save();
            canvas.Translate(0.5f * scale, 0.5f * scale);
            canvas.Clear(SkColors.Transparent);
            using (var white = new SkPaint(SkColors4f.White))
                canvas.DrawCircle(new SkPoint(), (scale - stroke) * 0.5f, white);
            {
                using var sweep = new SkPaint();
                var rotate = SkMatrix.MakeAll(0, -1, 0, 1, 0, 0, 0, 0, 1);
                using var shader = SkShaders.SweepGradient(new SkPoint(), 0, 360,
                    [SkColors4f.Red, SkColors4f.Yellow, SkColors4f.Green, SkColors4f.Cyan,
                     SkColors4f.Blue, SkColors4f.Magenta, SkColors4f.Red], [], SkTileMode.Clamp, localMatrix: rotate);
                sweep.Shader = shader;
                sweep.SetStyle(SkPaint.Style.Stroke);
                sweep.StrokeWidth = stroke;
                sweep.AntiAlias = true;
                canvas.DrawCircle(new SkPoint(), (scale - stroke) * 0.5f, sweep);
            }
            using var bold = Fiddle.FontManager.LegacyMakeTypeface((string?)null, SkFontStyle.Bold());
            using var font = new SkFont(bold ?? Fiddle.Typeface, size);
            (string Str, float Radius, float Angle, SkColor4f Color)[] letters =
            [
                ("K", 0, 0, SkColors4f.Black),
                ("R", 1, 90, SkColors4f.Red),
                ("Y", 1, 150, SkColors4f.Yellow),
                ("G", 1, 210, SkColors4f.Green),
                ("C", 1, 270, SkColors4f.Cyan),
                ("B", 1, 330, SkColors4f.Blue),
                ("M", 1, 30, SkColors4f.Magenta),
            ];
            foreach (var v in letters)
            {
                var bnds = new SkRect();
                font.MeasureText(System.Text.Encoding.UTF8.GetBytes(v.Str), SkTextEncoding.UTF8, ref bnds);
                const double piOver180 = Math.PI / 180;
                var x = (float)(0.3 * scale * v.Radius * Math.Cos(piOver180 * v.Angle) - bnds.CenterX);
                var y = (float)(0.3 * scale * v.Radius * Math.Sin(piOver180 * v.Angle) - bnds.CenterY);
                using var paint = new SkPaint(v.Color);
                canvas.DrawString(v.Str, x, y, font, paint);
            }
            canvas.RestoreToCount(saveCount);
        }
        DrawColorWheel(canvas, 256);
    }

    [Fiddle(256, 192)]
    static void ColorTypeBytesPerPixel(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = MonospaceFont(10);
        var y = 15;
        canvas.DrawString("    colorType  bytes", 10, y, font, paint);
        foreach (var (colorType, name) in s_colorTypes)
        {
            var result = SkImageInfoFunctions.SkColorTypeBytesPerPixel(colorType);
            var text = $"{name,13} {result,4}";
            canvas.DrawString(text, 10, y += 14, font, paint);
        }
    }

    static unsafe void DrawErasedPixmap(SkCanvas canvas, SkColor inner)
    {
        const int width = 256;
        const int height = 256;
        var srcPixels = new uint[width * height];
        var imageInfo = SkImageInfo.MakeN32Premul(width, height);
        fixed (uint* p = srcPixels)
        {
            var pixmap = new SkPixmap(imageInfo, (nint)p, imageInfo.MinRowBytes);
            pixmap.Erase(SkColors.Transparent);
            pixmap.Erase(SkColors.Red, SkIRect.MakeLTRB(24, 24, 192, 192));
            pixmap.Erase(inner, SkIRect.MakeLTRB(48, 48, 168, 168));
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(pixmap);
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 0, 0);
            canvas.DrawImage(image, 48, 48);
        }
    }

    [Fiddle(256, 256)]
    static void Color_Constants_d(SkCanvas canvas) => DrawErasedPixmap(canvas, SkColors.White);

    [Fiddle(256, 256)]
    static void Color_Burn(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.ClipRect(SkRect.MakeLTRB(128, 0, 256, 256));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x90, 0x90, 0x90), SkBlendMode.ColorBurn);
    }

    [Fiddle(256, 64)]
    static unsafe void Color_Type_Alpha_8(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.Alpha_8, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using var orangePaint = new SkPaint();
        orangePaint.SetARGB(0xFF, 0xFF, 0xA5, 0x00);
        var sampling = new SkSamplingOptions();
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0, sampling, orangePaint);
        byte[] alpha8 = [0xFF, 0xBB, 0x77, 0x33];
        fixed (byte* p = alpha8)
        {
            var alphaPixmap = new SkPixmap(imageInfo, (nint)p, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(alphaPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2, sampling, orangePaint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void ColorSetARGB(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.Red);
        canvas.ClipRect(SkRect.MakeWH(150, 150));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x00, 0xFF, 0x00));
        canvas.ClipRect(SkRect.MakeWH(75, 75));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x00, 0x00, 0xFF));
    }

    [Fiddle(256, 640)]
    static void ColorTypeValidateAlphaType(SkCanvas canvas)
    {
        string[] alphas = ["Unknown ", "Opaque  ", "Premul  ", "Unpremul"];
        SkAlphaType[] alphaTypes = [SkAlphaType.Unknown, SkAlphaType.Opaque, SkAlphaType.Premul, SkAlphaType.Unpremul];
        using var paint = new SkPaint();
        using var font = MonospaceFont(10);
        var y = 15;
        canvas.DrawString("   colorType   alphaType  canonical", 10, y, font, paint);
        foreach (var (colorType, name) in s_colorTypes)
        {
            foreach (var alphaType in alphaTypes)
            {
                var canonicalAlphaType = SkAlphaType.Unknown;
                var result = SkImageInfoFunctions.SkColorTypeValidateAlphaType(colorType, alphaType, ref canonicalAlphaType);
                var text = $"{name,13} {alphas[(int)alphaType],10} {(result ? alphas[(int)canonicalAlphaType] : "------  "),10}";
                canvas.DrawString(text, 10, y += 14, font, paint);
            }
        }
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_RGBA_1010102(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGBA_1010102, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static uint Pack1010102(uint r, uint g, uint b, uint a) => (r << 0) | (g << 10) | (b << 20) | (a << 30);
        uint[] redBits = [Pack1010102(0x3FF, 0x000, 0x000, 0x3), Pack1010102(0x2ff, 0x000, 0x000, 0x3),
                          Pack1010102(0x1ff, 0x000, 0x000, 0x3), Pack1010102(0x0ff, 0x000, 0x000, 0x3)];
        uint[] blueBits = [Pack1010102(0x000, 0x000, 0x3FF, 0x3), Pack1010102(0x000, 0x000, 0x2ff, 0x3),
                           Pack1010102(0x000, 0x000, 0x1ff, 0x3), Pack1010102(0x000, 0x000, 0x0ff, 0x3)];
        fixed (uint* red = redBits)
        fixed (uint* blue = blueBits)
        {
            if (bitmap.InstallPixels(imageInfo, (nint)red, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            if (bitmap.InstallPixels(imageInfo, (nint)blue, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
            bitmap.Reset();
        }
    }

    [Fiddle(256, 128)]
    static void Color_Methods(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = 0x8000FF00 };
        canvas.DrawCircle(50, 50, 40, paint);
        paint.SetARGB(128, 255, 0, 0);
        canvas.DrawCircle(80, 50, 40, paint);
        paint.Color = SkColors.Blue;
        paint.Alpha = (byte)(0x80);
        canvas.DrawCircle(65, 65, 40, paint);
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_RGB_101010(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGB_101010x, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static uint Pack101010x(uint r, uint g, uint b) => (r << 0) | (g << 10) | (b << 20);
        uint[] redBits = [Pack101010x(0x3FF, 0x000, 0x000), Pack101010x(0x2ff, 0x000, 0x000),
                          Pack101010x(0x1ff, 0x000, 0x000), Pack101010x(0x0ff, 0x000, 0x000)];
        uint[] blueBits = [Pack101010x(0x000, 0x000, 0x3FF), Pack101010x(0x000, 0x000, 0x2ff),
                           Pack101010x(0x000, 0x000, 0x1ff), Pack101010x(0x000, 0x000, 0x0ff)];
        fixed (uint* red = redBits)
        fixed (uint* blue = blueBits)
        {
            if (bitmap.InstallPixels(imageInfo, (nint)red, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            if (bitmap.InstallPixels(imageInfo, (nint)blue, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
            bitmap.Reset();
        }
    }

    [Fiddle(256, 256)]
    static void ColorSetA(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        using (var image = source.AsImage())
            canvas.DrawImage(image, 0, 0);
        for (var y = 0; y + 16 <= source.Height; y += 16)
        {
            for (var x = 0; x + 16 <= source.Width; x += 16)
            {
                var color = source.GetColor(x + 8, y + 8);
                using var paint = new SkPaint { Color = SkColors.SkColorSetA(color, (uint)(x + y)) };
                canvas.DrawRect(SkRect.MakeXYWH(x, y, 16, 16), paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void HSVToColor_2(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        using (var image = source.AsImage())
            canvas.DrawImage(image, 0, 0);
        Span<float> hsv = stackalloc float[3];
        using var paint = new SkPaint();
        for (var y = 0; y < source.Height; ++y)
        {
            for (var x = 0; x < source.Width; ++x)
            {
                var color = source.GetColor(x, y);
                SkColors.SkColorToHSV(color, hsv);
                hsv[0] = hsv[0] + 90 >= 360 ? hsv[0] - 270 : hsv[0] + 90;
                paint.Color = SkColors.SkHSVToColor(hsv);
                canvas.DrawRect(SkRect.MakeXYWH(x, y, 1, 1), paint);
            }
        }
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_RGB_888(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGB_888x, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static uint Pack888(uint r, uint g, uint b) => (r << 0) | (g << 8) | (b << 16);
        uint[] red888 = [Pack888(0xFF, 0x00, 0x00), Pack888(0xbb, 0x00, 0x00), Pack888(0x77, 0x00, 0x00), Pack888(0x33, 0x00, 0x00)];
        uint[] blue888 = [Pack888(0x00, 0x00, 0xFF), Pack888(0x00, 0x00, 0xbb), Pack888(0x00, 0x00, 0x77), Pack888(0x00, 0x00, 0x33)];
        fixed (uint* red = red888)
        fixed (uint* blue = blue888)
        {
            if (bitmap.InstallPixels(imageInfo, (nint)red, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            if (bitmap.InstallPixels(imageInfo, (nint)blue, imageInfo.MinRowBytes))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
            bitmap.Reset();
        }
    }

    [Fiddle(256, 256)]
    static void Color_Constants_c(SkCanvas canvas) => DrawErasedPixmap(canvas, SkColors.Black);

    [Fiddle(256, 256)]
    static void Color_Constants_b(SkCanvas canvas) => DrawErasedPixmap(canvas, SkColors.Transparent);

    [Fiddle(256, 256)]
    static void ColorToHSV(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        using (var image = source.AsImage())
            canvas.DrawImage(image, 0, 0);
        Span<float> hsv = stackalloc float[3];
        using var paint = new SkPaint();
        for (var y = 0; y < source.Height; ++y)
        {
            for (var x = 0; x < source.Width; ++x)
            {
                SkColors.SkColorToHSV(source.GetColor(x, y), hsv);
                hsv[1] = 1 - hsv[1];
                paint.Color = SkColors.SkHSVToColor(hsv);
                canvas.DrawRect(SkRect.MakeXYWH(x, y, 1, 1), paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void ColorSetRGB(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.Red);
        canvas.ClipRect(SkRect.MakeWH(150, 150));
        canvas.DrawColor(SkColor.FromRgb(0x00, 0xFF, 0x00));
        canvas.ClipRect(SkRect.MakeWH(75, 75));
        canvas.DrawColor(SkColor.FromRgb(0x00, 0x00, 0xFF));
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_RGBA_F16(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGBA_F16, SkAlphaType.Premul);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static Half H(float c) => (Half)c;
        Half[] redF16 =
        [
            H(1.0f), H(0.0f), H(0.0f), H(1.0f),
            H(.75f), H(0.0f), H(0.0f), H(1.0f),
            H(.50f), H(0.0f), H(0.0f), H(1.0f),
            H(.25f), H(0.0f), H(0.0f), H(1.0f),
        ];
        Half[] blueF16 =
        [
            H(0.0f), H(0.0f), H(1.0f), H(1.0f),
            H(0.0f), H(0.0f), H(.75f), H(1.0f),
            H(0.0f), H(0.0f), H(.50f), H(1.0f),
            H(0.0f), H(0.0f), H(.25f), H(1.0f),
        ];
        fixed (Half* red = redF16)
        fixed (Half* blue = blueF16)
        {
            var redPixmap = new SkPixmap(imageInfo, (nint)red, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(redPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            var bluePixmap = new SkPixmap(imageInfo, (nint)blue, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(bluePixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
        }
    }

    static unsafe void DrawWritten8888(SkCanvas canvas, SkColorType colorType, uint[] red8888, uint[] blue8888)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, colorType, SkAlphaType.Premul);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        fixed (uint* red = red8888)
        fixed (uint* blue = blue8888)
        {
            var redPixmap = new SkPixmap(imageInfo, (nint)red, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(redPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            var bluePixmap = new SkPixmap(imageInfo, (nint)blue, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(bluePixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
        }
    }

    [Fiddle(256, 96)]
    static void Color_Type_RGBA_8888(SkCanvas canvas)
    {
        static uint Pack8888(uint a, uint r, uint g, uint b) => (r << 0) | (g << 8) | (b << 16) | (a << 24);
        DrawWritten8888(canvas, SkColorType.RGBA_8888,
            [Pack8888(0xFF, 0xFF, 0x0, 0x0), Pack8888(0xFF, 0xbb, 0x0, 0x0), Pack8888(0xFF, 0x77, 0x0, 0x0), Pack8888(0xFF, 0x33, 0x0, 0x0)],
            [Pack8888(0xFF, 0x0, 0x0, 0x0FF), Pack8888(0xFF, 0x0, 0x0, 0x0bb), Pack8888(0xFF, 0x0, 0x0, 0x077), Pack8888(0xFF, 0x0, 0x0, 0x033)]);
    }

    [Fiddle(256, 256)]
    static void Color_Dodge(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.ClipRect(SkRect.MakeLTRB(128, 0, 256, 256));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x90, 0x90, 0x90), SkBlendMode.ColorDodge);
    }

    [Fiddle(256, 96)]
    static void Color_Type_BGRA_8888(SkCanvas canvas)
    {
        static uint Pack8888(uint a, uint r, uint g, uint b) => (b << 0) | (g << 8) | (r << 16) | (a << 24);
        DrawWritten8888(canvas, SkColorType.BGRA_8888,
            [Pack8888(0xFF, 0xFF, 0x0, 0x0), Pack8888(0xFF, 0xbb, 0x0, 0x0), Pack8888(0xFF, 0x99, 0x0, 0x0), Pack8888(0xFF, 0x55, 0x0, 0x0)],
            [Pack8888(0xFF, 0x0, 0x0, 0x0FF), Pack8888(0xFF, 0x0, 0x0, 0x0bb), Pack8888(0xFF, 0x0, 0x0, 0x099), Pack8888(0xFF, 0x0, 0x0, 0x055)]);
    }

    [Fiddle(256, 256)]
    static void HSVToColor(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        using (var image = source.AsImage())
            canvas.DrawImage(image, 0, 0);
        Span<float> hsv = stackalloc float[3];
        using var paint = new SkPaint();
        for (var y = 0; y < source.Height; ++y)
        {
            for (var x = 0; x < source.Width; ++x)
            {
                var color = source.GetColor(x, y);
                SkColors.SkColorToHSV(color, hsv);
                hsv[0] = hsv[0] + 90 >= 360 ? hsv[0] - 270 : hsv[0] + 90;
                paint.Color = SkColors.SkHSVToColor((uint)((x + y) % 256), hsv);
                canvas.DrawRect(SkRect.MakeXYWH(x, y, 1, 1), paint);
            }
        }
    }

    [Fiddle(128, 256)]
    static void Colors(SkCanvas canvas)
    {
        (SkColor4f Color, string Name)[] colors =
        [
            (SkColors4f.Black, "SkColors::kBlack"),
            (SkColors4f.DkGray, "SkColors::kDkGray"),
            (SkColors4f.Gray, "SkColors::kGray"),
            (SkColors4f.LtGray, "SkColors::kLtGray"),
            (SkColors4f.White, "SkColors::kWhite"),
            (SkColors4f.Red, "SkColors::kRed"),
            (SkColors4f.Green, "SkColors::kGreen"),
            (SkColors4f.Blue, "SkColors::kBlue"),
            (SkColors4f.Yellow, "SkColors::kYellow"),
            (SkColors4f.Cyan, "SkColors::kCyan"),
            (SkColors4f.Magenta, "SkColors::kMagenta"),
        ];
        float y = 0;
        var size = 256.0f / colors.Length;
        var brown = new SkColor4f { R = 0.5f, G = 0.25f, B = 0, A = 1 };
        using var defaultFont = Fiddle.Font();
        using var brownPaint = new SkPaint(brown);
        foreach (var c in colors)
        {
            using (var paint = new SkPaint(c.Color))
                canvas.DrawRect(SkRect.MakeLTRB(0, y, 128, y + size), paint);
            canvas.DrawString(c.Name, 4, y + size * 0.7f, defaultFont, brownPaint);
            y += size;
        }
    }

    [Fiddle(256, 96)]
    static unsafe void Color_Type_RGB_565(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGB_565, SkAlphaType.Opaque);
        bitmap.AllocPixels(imageInfo);
        using (var offscreen = new SkCanvas(bitmap))
            offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage())
            canvas.DrawImage(image, 0, 0);
        static ushort Pack565(uint r, uint g, uint b) => (ushort)((b << 0) | (g << 5) | (r << 11));
        ushort[] red565 = [Pack565(0x1F, 0x00, 0x00), Pack565(0x17, 0x00, 0x00), Pack565(0x0F, 0x00, 0x00), Pack565(0x07, 0x00, 0x00)];
        ushort[] blue565 = [Pack565(0x00, 0x00, 0x1F), Pack565(0x00, 0x00, 0x17), Pack565(0x00, 0x00, 0x0F), Pack565(0x00, 0x00, 0x07)];
        fixed (ushort* red = red565)
        fixed (ushort* blue = blue565)
        {
            var redPixmap = new SkPixmap(imageInfo, (nint)red, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(redPixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 2, 2);
            }
            var bluePixmap = new SkPixmap(imageInfo, (nint)blue, imageInfo.MinRowBytes);
            if (bitmap.WritePixels(bluePixmap, 0, 0))
            {
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, 4, 4);
            }
        }
    }
}
