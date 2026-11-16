// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace NSkia.Examples;

static class PaintFiddles
{
    [Fiddle(512, 256)]
    static void Anti_Alias(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocN32Pixels(50, 50);
        using var offscreen = new SkCanvas(bitmap);
        using var paint = new SkPaint { StrokeWidth = 10 };
        paint.SetStyle(SkPaint.Style.Stroke);
        foreach (var antialias in new[] { false, true })
        {
            paint.Color = antialias ? SkColors.Red : SkColors.Blue;
            paint.AntiAlias = antialias;
            bitmap.EraseColor(SkColors.Transparent);
            offscreen.DrawLine(5, 5, 15, 30, paint);
            canvas.DrawLine(5, 5, 15, 30, paint);
            canvas.Save();
            canvas.Scale(10, 10);
            using (var image = bitmap.AsImage())
                canvas.DrawImage(image, antialias ? 12 : 0, 0);
            canvas.Restore();
            canvas.Translate(15, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Dither_a(SkCanvas canvas) => DrawDither565(canvas);

    [Fiddle(256, 100)]
    static void dither1(SkCanvas canvas) => DrawDither565(canvas);

    static void DrawDither565(SkCanvas canvas)
    {
        using var bm16 = new SkBitmap();
        bm16.AllocPixels(SkImageInfo.Make(32, 32, SkColorType.RGB_565, SkAlphaType.Opaque));
        using var c16 = new SkCanvas(bm16);
        using var colorPaint = new SkPaint();
        foreach (var dither in new[] { false, true })
        {
            colorPaint.Dither = dither;
            foreach (var colors in new uint[] { 0xFF333333, 0xFF666666, 0xFF999999, 0xFFCCCCCC })
            {
                foreach (var mask in new uint[] { 0xFFFF0000, 0xFF00FF00, 0xFF0000FF, 0xFFFFFFFF })
                {
                    colorPaint.Color = colors & mask;
                    c16.DrawRect(SkRect.MakeLTRB(0, 0, 8, 4), colorPaint);
                    c16.Translate(8, 0);
                }
                c16.Translate(-32, 4);
            }
        }
        canvas.Scale(8, 8);
        using var image = bm16.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 200)]
    static void Paint_053(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        using var builder = new SkPathBuilder();
        using var path = builder.MoveTo(30, 30).LineTo(30, 30).MoveTo(70, 30).LineTo(90, 40).Detach();
        foreach (var c in new[] { SkPaint.Cap.Butt, SkPaint.Cap.Round, SkPaint.Cap.Square })
        {
            paint.StrokeCap = c;
            canvas.DrawPath(path, paint);
            canvas.Translate(0, 70);
        }
    }

    [Fiddle(462, 256)]
    static void Paint_057(SkCanvas canvas)
    {
        using var builder = new SkPathBuilder();
        using var path = builder.MoveTo(10, 50).QuadTo(35, 110, 60, 210).QuadTo(105, 110, 130, 10).Detach();
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPath(path, paint);
        canvas.Translate(150, 0);
        paint.StrokeJoin = SkPaint.Join.Bevel;
        canvas.DrawPath(path, paint);
        canvas.Translate(150, 0);
        paint.StrokeJoin = SkPaint.Join.Round;
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Paint_setMaskFilter(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 10 };
        paint.SetStyle(SkPaint.Style.Stroke);
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 10);
        paint.MaskFilter = blur;
        canvas.DrawRect(SkRect.MakeXYWH(40, 40, 175, 175), paint);
    }

    [Fiddle(256, 256)]
    static void Paint_setPathEffect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var effect = SkDiscretePathEffect.Make(3, 5);
        paint.PathEffect = effect;
        canvas.DrawRect(SkRect.MakeXYWH(40, 40, 175, 175), paint);
    }

    [Fiddle(256, 256)]
    static void Dither_b(SkCanvas canvas)
    {
        canvas.Clear(SkColors.Transparent);
        using var bm32 = new SkBitmap();
        bm32.AllocPixels(SkImageInfo.Make(20, 10, SkColorType.N32, SkAlphaType.Premul));
        using var c32 = new SkCanvas(bm32);
        using var paint = new SkPaint();
        using var shader = SkShaders.LinearGradient(new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 20, Y = 0 },
            [SkColor4f.FromColor(0xFF334455), SkColor4f.FromColor(0xFF662211)], [], SkTileMode.Clamp);
        paint.Shader = shader;
        paint.Dither = true;
        using var img = bm32.AsImage();
        c32.DrawPaint(paint);
        canvas.Scale(12, 12);
        canvas.DrawImage(img, 0, 0);
        paint.SetBlendMode(SkBlendMode.Plus);
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(img, 0, 11, sampling, paint);
        canvas.DrawImage(img, 0, 11, sampling, paint);
        canvas.DrawImage(img, 0, 11, sampling, paint);
    }

    [Fiddle(256, 64)]
    static void Paint_setShader(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Blue };
        using var red = SkShaders.Color(SkColors.Red);
        paint.Shader = red;
        canvas.DrawRect(SkRect.MakeWH(40, 40), paint);
        paint.Shader = null;
        canvas.Translate(50, 0);
        canvas.DrawRect(SkRect.MakeWH(40, 40), paint);
    }

    [Fiddle(256, 200)]
    static void Paint_setStrokeCap_b(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 20 };
        paint.SetStyle(SkPaint.Style.Stroke);
        using var builder = new SkPathBuilder();
        using var path = builder.MoveTo(30, 20).LineTo(40, 40).ConicTo(70, 20, 100, 20, .707f).Detach();
        foreach (var j in new[] { SkPaint.Join.Miter, SkPaint.Join.Round, SkPaint.Join.Bevel })
        {
            paint.StrokeJoin = j;
            canvas.DrawPath(path, paint);
            canvas.Translate(0, 70);
        }
    }

    [Fiddle(256, 256)]
    static unsafe void Paint_setStyle(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 5 };
        using var region = new SkRegion();
        region.ApplyOp(SkIRect.MakeLTRB(140, 10, 160, 30), SkRegion.Op.Union);
        region.ApplyOp(SkIRect.MakeLTRB(170, 40, 190, 60), SkRegion.Op.Union);
        var pixels = new byte[50 * 50];
        for (var x = 0; x < 50; ++x)
            for (var y = 0; y < 50; ++y)
                pixels[y * 50 + x] = (byte)((x + y) % 5 != 0 ? 0xFF : 0x00);
        var sampling = new SkSamplingOptions();
        fixed (byte* p = pixels)
        {
            using var bitmap = new SkBitmap();
            bitmap.InstallPixels(SkImageInfo.MakeA8(50, 50), (nint)p, 50);
            foreach (var style in new[] { SkPaint.Style.Fill, SkPaint.Style.Stroke, SkPaint.Style.StrokeAndFill })
            {
                paint.SetStyle(style);
                canvas.DrawLine(10, 10, 60, 60, paint);
                canvas.DrawRect(SkRect.MakeLTRB(80, 10, 130, 60), paint);
                canvas.DrawRegion(region, paint);
                using (var image = bitmap.AsImage())
                    canvas.DrawImage(image, 200, 10, sampling, paint);
                canvas.Translate(0, 80);
            }
        }
    }

    [Fiddle(256, 64)]
    static void Paint_setColorFilter(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var filter = SkColorFilters.Blend(SkColors.LightGray, SkBlendMode.SrcIn);
        paint.ColorFilter = filter;
        canvas.DrawRect(SkRect.MakeWH(50, 50), paint);
        paint.ColorFilter = null;
        canvas.Translate(70, 0);
        canvas.DrawRect(SkRect.MakeWH(50, 50), paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_blur_mask_filter_2(SkCanvas canvas)
    {
        const float blurSigma = 3.4f;
        var blurColor = SkColor.FromRgb(96, 96, 0);
        const byte blurAlpha = 127;
        const float xDrop = 5.0f;
        const float yDrop = 5.0f;
        const string text = "Skia";
        const float x = 0.0f;
        const float y = 160.0f;
        canvas.DrawColor(SkColors.White);
        using var paint = new SkPaint { AntiAlias = true };
        using var blur = paint.Clone();
        blur.Color = blurColor;
        blur.Alpha = (byte)(blurAlpha);
        using var maskFilter = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, blurSigma, false);
        blur.MaskFilter = maskFilter;
        using var font = Fiddle.Font(120);
        canvas.DrawString(text, x + xDrop, y + yDrop, font, blur);
        canvas.DrawString(text, x, y, font, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_compose_shader(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var radial = SkShaders.RadialGradient(new SkPoint { X = 128.0f, Y = 128.0f }, 180.0f,
            [SkColors4f.Blue, SkColors4f.Yellow], [], SkTileMode.Clamp);
        using var turbulence = SkShaders.MakeTurbulence(0.025f, 0.025f, 2, 0.0f);
        using var shader = SkShaders.Blend(SkBlendMode.Difference, radial, turbulence);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_blur_mask_filter(SkCanvas canvas)
    {
        canvas.DrawColor(SkColor.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
        using var paint = new SkPaint();
        using var maskFilter = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 5.0f);
        paint.MaskFilter = maskFilter;
        using var font = Fiddle.Font(120);
        using var blob = SkTextBlob.MakeFromString("Skia", font);
        canvas.DrawTextBlob(blob, 0, 160, paint);
    }

    [Fiddle(256, 128)]
    static void skpaint_matrix_color_filter(SkCanvas c)
    {
        static void F(SkCanvas c, float x, float y, ReadOnlySpan<float> colorMatrix)
        {
            using var paint = new SkPaint();
            using var filter = SkColorFilters.Matrix(colorMatrix);
            paint.ColorFilter = filter;
            var sampling = new SkSamplingOptions();
            c.DrawImage(Fiddle.Image, x, y, sampling, paint);
        }
        c.Scale(0.25f, 0.25f);
        F(c, 0, 0, [
            0, 1, 0, 0, 0,
            0, 0, 1, 0, 0,
            1, 0, 0, 0, 0,
            0, 0, 0, 1, 0]);
        F(c, 512, 0, [
            0.21f, 0.72f, 0.07f, 0.0f, 0.0f,
            0.21f, 0.72f, 0.07f, 0.0f, 0.0f,
            0.21f, 0.72f, 0.07f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 1.0f, 0.0f]);
    }

    static SkPath Star(int points, bool close)
    {
        const float R = 115.2f, C = 128.0f;
        using var path = new SkPathBuilder();
        path.MoveTo(C + R, C);
        for (var i = 1; i < points; ++i)
        {
            var a = 2.6927937f * i;
            path.LineTo(C + R * MathF.Cos(a), C + R * MathF.Sin(a));
        }
        if (close) path.Close();
        return path.Detach();
    }

    [Fiddle(256, 256)]
    static void skpaint_corner_path_effects(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        using var effect = SkCornerPathEffect.Make(32.0f);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Clear(SkColors.White);
        using var path = Star(7, true);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_color_table_filter(SkCanvas canvas)
    {
        canvas.Scale(0.5f, 0.5f);
        Span<byte> ct = stackalloc byte[256];
        for (var i = 0; i < 256; ++i)
        {
            var x = (i - 96) * 255 / 64;
            ct[i] = (byte)Math.Clamp(x, 0, 255);
        }
        using var paint = new SkPaint();
        using var filter = SkColorFilters.TableARGB([], ct, ct, ct);
        paint.ColorFilter = filter;
        canvas.DrawImage(Fiddle.Image, 0, 0, default, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_shader(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0.0f, 0.0f), SkPoint.Make(256.0f, 256.0f),
            [SkColors4f.Blue, SkColors4f.Yellow], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_dash_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 2.0f, AntiAlias = true };
        using var effect = SkDashPathEffect.Make([10.0f, 5.0f, 2.0f, 5.0f], 0.0f);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Clear(SkColors.White);
        using var path = Star(8, false);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_turb(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        using var paint = new SkPaint();
        using var shader = SkShaders.MakeTurbulence(0.05f, 0.05f, 4, 0.0f);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_mix(SkCanvas canvas)
    {
        using var fillPaint = new SkPaint();
        using var strokePaint = new SkPaint { StrokeWidth = 3.0f };
        strokePaint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRect(SkRect.MakeXYWH(10, 10, 60, 20), fillPaint);
        canvas.DrawRect(SkRect.MakeXYWH(80, 10, 60, 20), strokePaint);
        strokePaint.StrokeWidth = 5.0f;
        canvas.DrawOval(SkRect.MakeXYWH(150, 10, 60, 20), strokePaint);
        using var font = Fiddle.Font(80);
        using var blob = SkTextBlob.MakeFromString("SKIA", font);
        fillPaint.Color = SkColor.FromArgb(0xFF, 0xFF, 0x00, 0x00);
        canvas.DrawTextBlob(blob, 20, 120, fillPaint);
        fillPaint.Color = SkColor.FromArgb(0xFF, 0x00, 0x00, 0xFF);
        canvas.DrawTextBlob(blob, 20, 220, fillPaint);
    }

    [Fiddle(256, 256)]
    static void skpaint_skia(SkCanvas canvas)
    {
        using var paint1 = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(255, 0, 0) };
        paint1.SetStyle(SkPaint.Style.Fill);
        using var paint2 = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(0, 136, 0), StrokeWidth = 3 };
        paint2.SetStyle(SkPaint.Style.Stroke);
        using var paint3 = new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(136, 136, 136) };
        using var font1 = new SkFont(Fiddle.Typeface, 64.0f, 1.0f, 0.0f);
        using var font2 = new SkFont(Fiddle.Typeface, 64.0f, 1.5f, 0.0f);
        using var blob1 = SkTextBlob.MakeFromString("Skia!", font1);
        using var blob2 = SkTextBlob.MakeFromString("Skia!", font2);
        canvas.Clear(SkColors.White);
        canvas.DrawTextBlob(blob1, 20.0f, 64.0f, paint1);
        canvas.DrawTextBlob(blob1, 20.0f, 144.0f, paint2);
        canvas.DrawTextBlob(blob2, 20.0f, 224.0f, paint3);
    }

    [Fiddle(256, 256)]
    static void skpaint_compose(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var radial = SkShaders.RadialGradient(new SkPoint { X = 128.0f, Y = 128.0f }, 180.0f,
            [SkColors4f.Blue, SkColors4f.Yellow], [], SkTileMode.Clamp);
        using var turbulence = SkShaders.MakeTurbulence(0.025f, 0.025f, 2, 0.0f);
        using var shader = SkShaders.Blend(SkBlendMode.Difference, radial, turbulence);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_sweep(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(new SkPoint { X = 128.0f, Y = 128.0f }, 0, 360,
            [SkColors4f.Cyan, SkColors4f.Magenta, SkColors4f.Yellow, SkColors4f.Cyan], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_discrete_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 2.0f, AntiAlias = true };
        using var effect = SkDiscretePathEffect.Make(10.0f, 4.0f);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Clear(SkColors.White);
        using var path = Star(8, false);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_bitmap_shader(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        var matrix = SkMatrix.Create();
        matrix.SetScale(0.75f, 0.75f);
        matrix.PreRotate(30.0f);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        using var shader = Fiddle.Image.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, sampling, matrix);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_perlin(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        using var paint = new SkPaint();
        using var shader = SkShaders.MakeFractalNoise(0.05f, 0.05f, 4, 0.0f);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_line_2d_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var lattice = SkMatrix.Create();
        lattice.SetScale(8.0f, 8.0f);
        lattice.PreRotate(30.0f);
        using var effect = SkLine2DPathEffect.Make(0.0f, lattice);
        paint.PathEffect = effect;
        var bounds = SkRect.MakeWH(256, 256);
        bounds.Outset(8.0f, 8.0f);
        canvas.Clear(SkColors.White);
        canvas.DrawRect(bounds, paint);
    }

    [Fiddle(576, 640)]
    static void skpaint_xfer(SkCanvas canvas)
    {
        static void DrawUtf8String(SkCanvas c, string t, float x, float y, SkFont f, SkPaint p)
        {
            using var blob = SkTextBlob.MakeFromString(t, f);
            c.DrawTextBlob(blob, x, y, p);
        }
        SkBlendMode[] modes =
        [
            SkBlendMode.Clear, SkBlendMode.Src, SkBlendMode.Dst, SkBlendMode.SrcOver, SkBlendMode.DstOver,
            SkBlendMode.SrcIn, SkBlendMode.DstIn, SkBlendMode.SrcOut, SkBlendMode.DstOut, SkBlendMode.SrcATop,
            SkBlendMode.DstATop, SkBlendMode.Xor, SkBlendMode.Plus, SkBlendMode.Modulate, SkBlendMode.Screen,
            SkBlendMode.Overlay, SkBlendMode.Darken, SkBlendMode.Lighten, SkBlendMode.ColorDodge, SkBlendMode.ColorBurn,
            SkBlendMode.HardLight, SkBlendMode.SoftLight, SkBlendMode.Difference, SkBlendMode.Exclusion,
            SkBlendMode.Multiply, SkBlendMode.Hue, SkBlendMode.Saturation, SkBlendMode.Color, SkBlendMode.Luminosity,
        ];
        var rect = SkRect.MakeWH(64.0f, 64.0f);
        using var stroke = new SkPaint();
        using var src = new SkPaint();
        using var dst = new SkPaint();
        using var textPaint = new SkPaint();
        stroke.SetStyle(SkPaint.Style.Stroke);
        using var font = Fiddle.Font(24);
        using var srcShader = SkShaders.LinearGradient(SkPoint.Make(0.0f, 0.0f), SkPoint.Make(64.0f, 0.0f),
            [SkColors4f.Magenta.WithAlpha(0), SkColors4f.Magenta], [], SkTileMode.Clamp);
        src.Shader = srcShader;
        using var dstShader = SkShaders.LinearGradient(SkPoint.Make(0.0f, 0.0f), SkPoint.Make(0.0f, 64.0f),
            [SkColors4f.Cyan.WithAlpha(0), SkColors4f.Cyan], [], SkTileMode.Clamp);
        dst.Shader = dstShader;
        canvas.Clear(SkColors.White);
        var n = modes.Length;
        var k = (n - 1) / 3 + 1;
        for (var i = 0; i < n; ++i)
        {
            var saveCount = canvas.Save();
            canvas.Translate(192.0f * (i / k), 64.0f * (i % k));
            var desc = SkBlendModeFunctions.SkBlendModeName(modes[i]) ?? "";
            DrawUtf8String(canvas, desc, 68.0f, 30.0f, font, textPaint);
            canvas.ClipRect(SkRect.MakeWH(64.0f, 64.0f));
            canvas.DrawColor(SkColors.LightGray);
            canvas.SaveLayer(null, null);
            canvas.Clear(SkColors.Transparent);
            canvas.DrawPaint(dst);
            src.SetBlendMode(modes[i]);
            canvas.DrawPaint(src);
            canvas.DrawRect(rect, stroke);
            canvas.RestoreToCount(saveCount);
        }
    }

    [Fiddle(256, 256)]
    static void skpaint_path_1d_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        using var path = SkPath.Oval(SkRect.MakeWH(16.0f, 6.0f));
        using var effect = SkPath1DPathEffect.Make(path, 32.0f, 0.0f, SkPath1DPathEffect.Style.Rotate);
        paint.PathEffect = effect;
        canvas.Clear(SkColors.White);
        canvas.DrawCircle(128.0f, 128.0f, 122.0f, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_path_2d_path_effect(SkCanvas canvas)
    {
        const float scale = 10.0f;
        using var path = new SkPathBuilder();
        ReadOnlySpan<sbyte> pts = [2, 2, 1, 3, 0, 3, 2, 1, 3, 1, 4, 0, 4, 1, 5, 1, 4, 2, 4, 3, 2, 5, 2, 4, 3, 3, 2, 3];
        path.MoveTo(2 * scale, 3 * scale);
        for (var i = 0; i < pts.Length; i += 2)
            path.LineTo(pts[i] * scale, pts[i + 1] * scale);
        path.Close();
        var matrix = SkMatrix.Scale(4 * scale, 4 * scale);
        using var paint = new SkPaint { AntiAlias = true };
        using var tile = path.Detach();
        using var effect = SkPath2DPathEffect.Make(matrix, tile);
        paint.PathEffect = effect;
        canvas.Clear(SkColors.White);
        var bounds = SkRect.MakeLTRB(-4 * scale, -4 * scale, 256, 256);
        canvas.DrawRect(bounds, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_2pt(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var shader = SkShaders.TwoPointConicalGradient(SkPoint.Make(128.0f, 128.0f), 128.0f,
            SkPoint.Make(128.0f, 16.0f), 16.0f, [SkColors4f.Blue, SkColors4f.Yellow], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_radial(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var shader = SkShaders.RadialGradient(new SkPoint { X = 128.0f, Y = 128.0f }, 180.0f,
            [SkColors4f.Blue, SkColors4f.Yellow], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_compose_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 2.0f, AntiAlias = true };
        using var dash = SkDashPathEffect.Make([10.0f, 5.0f, 2.0f, 5.0f], 0.0f);
        using var discrete = SkDiscretePathEffect.Make(10.0f, 4.0f);
        using var effect = SkPathEffect.MakeCompose(dash, discrete);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Clear(SkColors.White);
        using var path = Star(8, false);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void skpaint_sum_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 2.0f, AntiAlias = true };
        using var first = SkDiscretePathEffect.Make(10.0f, 4.0f);
        using var second = SkDiscretePathEffect.Make(10.0f, 4.0f, 1245u);
        using var effect = SkPathEffect.MakeSum(first, second);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Clear(SkColors.White);
        using var path = Star(8, false);
        canvas.DrawPath(path, paint);
    }
}
