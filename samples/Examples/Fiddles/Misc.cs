// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
using System.Text;

namespace Avalonia.NSkia.Examples;

static class MiscFiddles
{
    static SkShader? MakeBwDither()
    {
        using var surf = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(2, 2))!;
        surf.Canvas.DrawColor(SkColors.White);
        using var black = new SkPaint();
        surf.Canvas.DrawRect(SkRect.MakeLTRB(0, 0, 1, 1), black);
        surf.Canvas.DrawRect(SkRect.MakeLTRB(1, 1, 2, 2), black);
        using var image = surf.MakeImageSnapshot()!;
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        return image.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, sampling);
    }

    [Fiddle(530, 150)]
    static void _50_percent_gray(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.White);
        using var font = Fiddle.Font(12);
        canvas.Translate(5, 5);
        using var p = new SkPaint();
        using var dither = MakeBwDither();
        p.Shader = dither;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 100, 100), p);
        using var black = new SkPaint();
        canvas.DrawString("BW Dither", 0, 125, font, black);
        canvas.Translate(105, 0);
        canvas.Save();
        canvas.Scale(0.5f, 0.5f);
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 200, 200), p);
        canvas.Restore();
        canvas.DrawString("Scaled Dither", 0, 125, font, black);
        canvas.Translate(105, 0);
        p.Color = 0x80000000;
        p.Shader = null;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 100, 100), p);
        canvas.DrawString("Blend", 0, 125, font, black);
        canvas.Translate(105, 0);
        p.Color = 0xFFBCBCBC;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 100, 100), p);
        canvas.DrawString("0xFFBCBCBC", 0, 125, font, black);
        canvas.Translate(105, 0);
        p.Color = 0xFF808080;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 100, 100), p);
        canvas.DrawString("0xFF808080", 0, 125, font, black);
    }

    [Fiddle(256, 256)]
    static void _50_percent_srgb(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.White);
        var r = SkRect.MakeLTRB(0, 0, 100, 100);
        using var p = new SkPaint();
        using var dither = MakeBwDither();
        p.Shader = dither;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 50, 50), p);
        canvas.Scale(0.5f, 0.5f);
        canvas.Translate(100, 0);
        canvas.DrawRect(r, p);
        p.Shader = null;
        p.Color = 0xFF808080;
        canvas.Translate(100, 0);
        canvas.DrawRect(r, p);
        p.Color = 0x80000000;
        canvas.Translate(100, 0);
        canvas.DrawRect(r, p);
    }

    [Fiddle(256, 256)]
    static void blur_alpha_img(SkCanvas canvas)
    {
        static SkImage Foo()
        {
            int w = 240, h = 240;
            const float scale = 10.0f;
            using var path = new SkPathBuilder();
            ReadOnlySpan<sbyte> pts = [2, 2, 1, 3, 0, 3, 2, 1, 3, 1, 4, 0, 4, 1, 5, 1, 4, 2, 4, 3, 2, 5, 2, 4, 3, 3, 2, 3];
            path.MoveTo(2 * scale, 3 * scale);
            for (var i = 0; i < pts.Length; i += 2)
                path.LineTo(pts[i] * scale, pts[i + 1] * scale);
            path.Close();
            var matrix = SkMatrix.Scale(4 * scale, 4 * scale);
            using var paint = new SkPaint();
            using var tile = path.Detach();
            using var effect = SkPath2DPathEffect.Make(matrix, tile);
            paint.PathEffect = effect;
            paint.AntiAlias = true;
            var bounds = SkRect.MakeLTRB(-4 * scale, -4 * scale, w, h);
            using var bm = new SkBitmap();
            bm.AllocPixels(SkImageInfo.MakeA8(w, h));
            using var c = new SkCanvas(bm);
            c.Clear(0);
            c.DrawRect(bounds, paint);
            return bm.AsImage()!;
        }

        using var a8img = Foo();
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 2.0f, false);
        paint.MaskFilter = blur;
        paint.Color = 0xFF008000;
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(a8img, 8, 8, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void bug5252(SkCanvas canvas)
    {
        canvas.Translate(10, 20);
        using var clip1 = SkPath.Oval(SkRect.MakeWH(225, 200));
        canvas.ClipPath(clip1);
        using var pa = new SkPaint();
        pa.SetStyle(SkPaint.Style.Stroke);
        pa.AntiAlias = true;
        pa.StrokeWidth = 1.0f;
        using var path = new SkPathBuilder();
        for (var i = 0; i < 15; i++)
        {
            for (var j = 0; j < 10; j++)
            {
                using var acs = new SkAutoCanvasRestore(canvas, true);
                canvas.Translate(i * 15, j * 20);
                canvas.DrawRect(SkRect.MakeXYWH(5, 5, 10, 15), pa);
                path.MoveTo(6, 6);
                path.CubicTo(14, 10, 13, 12, 10, 12);
                path.CubicTo(7, 15, 8, 17, 14, 18);
                using var detached = path.Detach();
                canvas.DrawPath(detached, pa);
            }
        }
    }

    [Fiddle(512, 512)]
    static void backdrop_blur_with_rrect_clip(SkCanvas canvas)
    {
        var r = SkRect.MakeXYWH(128, 128, 256, 256);
        var rr = SkRRect.MakeRectXY(r, 128, 128);
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.Save();
        canvas.ClipRRect(rr, true);
        using var filter = SkImageFilters.Blur(10, 10, null);
        using var p = new SkPaint();
        p.ImageFilter = filter;
        canvas.SaveLayer(r, p, SkCanvas.SaveLayerFlagsSet.InitWithPrevious);
        canvas.DrawColor(0x40FFFFFF);
        canvas.Restore();
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static void bug6495(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        var r = SkRect.MakeXYWH(20, 20, 100, 100);
        canvas.Rotate(90);
        canvas.Scale(1.0f, -1.0f);
        canvas.DrawOval(r, p);
        p.Color = SkColors.Green;
        foreach (var sy in new[] { 0.4999f, 0.5000f, 0.5001f })
        {
            canvas.Save();
            canvas.Scale(1.0f, sy);
            canvas.DrawOval(r, p);
            canvas.Restore();
        }
    }

    [Fiddle(350, 256)]
    static void bug583299(SkCanvas canvas) => DrawPieWedges(canvas);

    static void DrawPieWedges(SkCanvas canvas)
    {
        var oval1 = SkRect.MakeLTRB(209 - 86, 101 - 86, 209 + 86, 101 + 86);
        var oval2 = SkRect.MakeLTRB(209 - 39, 101 - 39, 209 + 39, 101 + 39);
        using var path = new SkPathBuilder();
        using var paint = new SkPaint();
        foreach (var w in s_wedges)
        {
            path.MoveTo((float)w[0], (float)w[1]);
            path.LineTo((float)w[2], (float)w[3]);
            var start = (float)(w[4] * 180.0 / MathF.PI);
            var end = (float)(w[5] * 180.0 / MathF.PI);
            if (end < start)
                end += 360;
            path.ArcTo(oval1, start, end - start, false);
            path.LineTo((float)w[6], (float)w[7]);
            path.ArcTo(oval2, end, start - end, false);
            path.Close();
            paint.Reset();
            paint.AntiAlias = true;
            paint.SetARGB(255, (uint)w[10], (uint)w[11], (uint)w[12]);
            using var wedge = path.Detach();
            canvas.DrawPath(wedge, paint);
        }
    }

    [Fiddle(650, 480)]
    static void blur4444(SkCanvas canvas)
    {
        var forceRaster = false;
        var dither = false;
        var postDither = false;
        canvas.Clear(SkColors.Transparent);
        using var grayPaint = new SkPaint { Color = SkColors.Gray };
        using var ltGrayPaint = new SkPaint { Color = SkColors.LightGray };
        using var blackPaint = new SkPaint();
        canvas.DrawRect(SkRect.MakeLTRB(350, 0, 400, 480), ltGrayPaint);
        canvas.DrawRect(SkRect.MakeLTRB(400, 0, 500, 480), grayPaint);
        canvas.DrawRect(SkRect.MakeLTRB(500, 0, 640, 480), blackPaint);
        canvas.DrawRect(SkRect.MakeLTRB(0, 200, 320, 215), ltGrayPaint);
        canvas.DrawRect(SkRect.MakeLTRB(0, 215, 320, 230), grayPaint);
        canvas.DrawRect(SkRect.MakeLTRB(0, 230, 320, 250), blackPaint);
        var ii = SkImageInfo.Make(650, 480, SkColorType.ARGB_4444, SkAlphaType.Premul);
        var context = canvas.RecordingContext;
        using var surf = context != null && !forceRaster
            ? SkSurfaces.RenderTarget(context, Avalonia.NSkia.Gpu.Budgeted.No, ii, 0, null)
            : SkSurfaces.Raster(ii);
        if (surf == null)
            return;
        var c = surf.Canvas;
        c.Clear(SkColors.Transparent);
        using var blrPaint = new SkPaint();
        blrPaint.AntiAlias = true;
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 12.047f);
        blrPaint.MaskFilter = blur;
        blrPaint.SetBlendMode(SkBlendMode.Src);
        blrPaint.Dither = dither;
        blrPaint.Color = SkColors.White;
        c.DrawRect(SkRect.MakeLTRB(0, 20, 640, 104), blrPaint);
        blrPaint.Color = SkColor.FromArgb(255, 247, 247, 247);
        c.DrawRect(SkRect.MakeLTRB(0, 0, 640, 84).MakeOffset(0, 300), blrPaint);
        ReadOnlySpan<SkColor4f> colors = [SkColor.FromArgb(255, 247, 247, 247).ToColor4f(), default];
        using var grd = SkShaders.LinearGradient(SkPoint.Make(0.5f, 0), SkPoint.Make(256.5f, 0), colors, default, SkTileMode.Clamp);
        using var grdPaint = new SkPaint();
        grdPaint.Shader = grd;
        grdPaint.Dither = dither;
        c.DrawRect(SkRect.MakeLTRB(0, 0, 640, 100).MakeOffset(0, 150), grdPaint);
        using var postPaint = new SkPaint();
        postPaint.Dither = postDither;
        var sampling = new SkSamplingOptions();
        surf.Draw(canvas, 0, 0, sampling, postPaint);
    }

    [Fiddle(260, 260)]
    static void bug7573_1(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.AntiAlias = true;
        using var path = new SkPathBuilder();
        path.MoveTo(1.98009784f, 9.0162744f);
        path.LineTo(47.843992f, 10.1922744f);
        path.LineTo(47.804008f, 11.7597256f);
        path.LineTo(1.93990216f, 10.5837256f);
        using var detached = path.Detach();
        canvas.DrawPath(detached, p);
    }

    [Fiddle(256, 256)]
    static void bugoftheday(SkCanvas canvas)
    {
        using var p = new SkPaint();
        using var path = new SkPathBuilder();
        path.MoveTo(10, 10);
        path.MoveTo(75, 75);
        path.LineTo(150, 75);
        path.LineTo(150, 150);
        path.LineTo(75, 150);
        using var detached = path.Detach();
        canvas.DrawPath(detached, p);
    }

    [Fiddle(256, 256)]
    static void checker_board(SkCanvas canvas)
    {
        static void Checkerboard(SkCanvas canvas)
        {
            var color1 = SkColors.LightGray;
            var color2 = SkColors.Cyan;
            const float scale = 10.0f;
            using var path = SkPath.Rect(SkRect.MakeLTRB(0, 0, scale, scale));
            var matrix = SkMatrix.Scale(2 * scale, scale);
            matrix.PreSkew(0.5f, 0);
            using var paint = new SkPaint();
            using var effect = SkPath2DPathEffect.Make(matrix, path);
            paint.PathEffect = effect;
            paint.AntiAlias = true;
            paint.Color = color2;
            canvas.Clear(color1);
            var bounds = SkRect.MakeWH(256, 256);
            bounds.Outset(scale, scale);
            canvas.DrawRect(bounds, paint);
        }

        canvas.DrawColor(SkColors.White);
        Checkerboard(canvas);
    }

    [Fiddle(256, 256)]
    static void ChromeMDRefreshTab(SkCanvas canvas)
    {
        static SkPath GetBorderPath(float scale, bool unscaleAtEnd, float endcapWidth, SkISize size)
        {
            var right = size.Width * scale;
            var bottom = size.Height * scale;
            var scaledEndcapRadius = endcapWidth / 2 * scale;
            using var path = new SkPathBuilder();
            path.MoveTo(0, bottom - 1);
            path.ArcTo(SkPoint.Make(scaledEndcapRadius - 1, scaledEndcapRadius - 1), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(scaledEndcapRadius - 1, bottom - 1 - scaledEndcapRadius));
            path.LineTo(scaledEndcapRadius - 1, scaledEndcapRadius + 1);
            path.ArcTo(SkPoint.Make(scaledEndcapRadius + 1, scaledEndcapRadius + 1), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(scaledEndcapRadius * 2, -1));
            path.LineTo(right - scaledEndcapRadius * 2, -1);
            path.ArcTo(SkPoint.Make(scaledEndcapRadius + 1, scaledEndcapRadius + 1), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(right - scaledEndcapRadius + 1, scaledEndcapRadius + 1));
            path.LineTo(right - scaledEndcapRadius + 1, bottom - 1 - scaledEndcapRadius);
            path.ArcTo(SkPoint.Make(scaledEndcapRadius - 1, scaledEndcapRadius - 1), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(right, bottom - 1));
            path.Close();
            if (unscaleAtEnd && scale != 1)
                path.Transform(SkMatrix.Scale(1.0f / scale, 1.0f / scale));
            return path.Detach();
        }

        static SkPath GetInteriorPath(float scale, SkISize size, float endcapWidth)
        {
            var right = size.Width * scale;
            var bottom = MathF.Ceiling(size.Height * scale);
            var scaledEndcapRadius = endcapWidth / 2 * scale;
            using var rightPath = new SkPathBuilder();
            rightPath.MoveTo(right, bottom);
            rightPath.ArcTo(SkPoint.Make(scaledEndcapRadius, scaledEndcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(right - scaledEndcapRadius, bottom - scaledEndcapRadius));
            rightPath.LineTo(right - scaledEndcapRadius, scaledEndcapRadius);
            rightPath.ArcTo(SkPoint.Make(scaledEndcapRadius, scaledEndcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(right - scaledEndcapRadius * 2, 0));
            rightPath.LineTo(0, 0);
            rightPath.LineTo(0, bottom);
            rightPath.Close();
            using var leftPath = new SkPathBuilder();
            leftPath.MoveTo(scaledEndcapRadius * 2, 0);
            leftPath.ArcTo(SkPoint.Make(scaledEndcapRadius, scaledEndcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(scaledEndcapRadius, scaledEndcapRadius));
            leftPath.LineTo(scaledEndcapRadius, bottom - scaledEndcapRadius);
            leftPath.ArcTo(SkPoint.Make(scaledEndcapRadius, scaledEndcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(0, bottom));
            leftPath.LineTo(right, bottom);
            leftPath.LineTo(right, 0);
            leftPath.Close();
            using var left = leftPath.Detach();
            using var rightDetached = rightPath.Detach();
            return SkPathOps.Op(left, rightDetached, SkPathOp.Intersect) ?? new SkPath();
        }

        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 1;
        using var interior = GetInteriorPath(1.0f, SkISize.Make(250, 36), 16);
        using var path = interior.MakeTransform(SkMatrix.Translate(0, 30));
        canvas.DrawPath(path, p);
        p.Color = SkColors.Blue;
        using var border = GetBorderPath(1.0f, false, 16, SkISize.Make(250, 36));
        using var borderPath = border.MakeTransform(SkMatrix.Translate(0, 30));
        canvas.DrawPath(borderPath, p);
    }

    [Fiddle(256, 256)]
    static void default3(SkCanvas canvas)
    {
        static SkPath Star()
        {
            const float R = 115.2f, C = 128.0f;
            using var path = new SkPathBuilder();
            path.MoveTo(C + R, C);
            for (var i = 1; i < 8; ++i)
            {
                var a = 2.6927937f * i;
                path.LineTo(C + R * MathF.Cos(a), C + R * MathF.Sin(a));
            }
            return path.Detach();
        }

        using var paint = new SkPaint();
        using var first = SkDiscretePathEffect.Make(10.0f, 4.0f);
        using var second = SkDiscretePathEffect.Make(10.0f, 4.0f, 1245u);
        using var sum = SkPathEffect.MakeSum(first, second);
        paint.PathEffect = sum;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4281A4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    static ReadOnlySpan<uint> PixelArray =>
    [
        0xFF000000, 0xFF005500, 0xFF00AA00, 0xFF00FF00,
        0xFF000055, 0xFF005555, 0xFF00AA55, 0xFF00FF55,
        0xFF0000AA, 0xFF0055AA, 0xFF00AAAA, 0xFF00FFAA,
        0xFF0000FF, 0xFF0055FF, 0xFF00AAFF, 0xFF00FFFF,
    ];

    [Fiddle(256, 256)]
    static unsafe void draw_pixel_array_nocopy(SkCanvas canvas)
    {
        const int kWidth = 4;
        const int kHeight = 4;
        SkImage? img;
        // PixelArray is static data, so its address stays valid after the fixed block.
        fixed (uint* pixels = PixelArray)
        {
            var pixmap = new SkPixmap(SkImageInfo.Make(kWidth, kHeight, SkColorType.N32, SkAlphaType.Premul), (nint)pixels, sizeof(uint) * kWidth);
            img = SkImages.RasterFromPixmap(pixmap, null, 0);
        }
        using (img)
        {
            canvas.Scale(16, 16);
            canvas.DrawImage(img, 6, 6);
        }
    }

    [Fiddle(256, 256)]
    static void @default(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawLine(20, 20, 236, 236, p);
    }

    [Fiddle(256, 256)]
    static void f16to8888busted(SkCanvas canvas)
    {
        var colorSpace = SkColorSpace.MakeSRGBLinear();
        var info = SkImageInfo.Make(100, 100, SkColorType.RGBA_F16, SkAlphaType.Premul, colorSpace);
        using var offscreen = SkSurfaces.Raster(info)!;
        using var paint = new SkPaint();
        offscreen.Canvas.DrawRect(SkRect.MakeXYWH(25, 25, 50, 50), paint);
        using var img = offscreen.MakeImageSnapshot();
        var sampling = new SkSamplingOptions();
        canvas.DrawImageRect(img, SkRect.MakeWH(100, 100), sampling);
    }

    [Fiddle(260, 260)]
    static unsafe void gpu4444diff(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.ARGB_4444, SkAlphaType.Premul);
        bitmap.AllocPixels(imageInfo);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        offscreen.Clear(SkColors.Gray);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 2, 2);
        static ushort Pack4444(uint a, uint r, uint g, uint b) => (ushort)((a << 0) | (b << 4) | (g << 8) | (r << 12));
        var red4444 = stackalloc ushort[] { Pack4444(0xF, 0xF, 0x0, 0x0), Pack4444(0xF, 0xb, 0x0, 0x0),
                                            Pack4444(0xF, 0x9, 0x0, 0x0), Pack4444(0xF, 0x5, 0x0, 0x0) };
        var blue4444 = stackalloc ushort[] { Pack4444(0xF, 0x0, 0x0, 0x0F), Pack4444(0xF, 0x0, 0x0, 0x0b),
                                             Pack4444(0xF, 0x0, 0x0, 0x09), Pack4444(0xF, 0x0, 0x0, 0x05) };
        var redPixmap = new SkPixmap(imageInfo, (nint)red4444, 4);
        if (bitmap.WritePixels(redPixmap, 0, 0))
        {
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 4, 4);
        }
        var bluePixmap = new SkPixmap(imageInfo, (nint)blue4444, 4);
        if (bitmap.WritePixels(bluePixmap, 0, 0))
        {
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 6, 6);
        }
    }

    [Fiddle(256, 256)]
    static unsafe void draw_pixel_array_with_copy(SkCanvas canvas)
    {
        const int width = 4;
        const int height = 4;
        var pixels = stackalloc uint[]
        {
            0xFF000000, 0xFF005500, 0xFF00AA00, 0xFF00FF00,
            0xFF000055, 0xFF005555, 0xFF00AA55, 0xFF00FF55,
            0xFF0000AA, 0xFF0055AA, 0xFF00AAAA, 0xFF00FFAA,
            0xFF0000FF, 0xFF0055FF, 0xFF00AAFF, 0xFF00FFFF,
        };
        var pixmap = new SkPixmap(SkImageInfo.Make(width, height, SkColorType.N32, SkAlphaType.Premul), (nint)pixels, sizeof(uint) * width);
        using var img = SkImages.RasterFromPixmapCopy(pixmap);
        canvas.Scale(16, 16);
        canvas.DrawImage(img, 6, 6);
    }

    [Fiddle(256, 256)]
    static void draw_image_nine_blur_mask(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 6, false);
        paint.MaskFilter = blur;
        canvas.Clear(0xFFFF4444);
        canvas.DrawImageNine(Fiddle.Image, SkIRect.MakeLTRB(16, 16, 48, 48), SkRect.MakeLTRB(8, 8, 248, 248), SkFilterMode.Nearest, paint);
    }

    [Fiddle(256, 256)]
    static void f16to8888drawImageBug(SkCanvas canvas)
    {
        var colorSpace = SkColorSpace.MakeSRGBLinear();
        var imageInfo = SkImageInfo.Make(100, 100, SkColorType.RGBA_F16, SkAlphaType.Premul, colorSpace);
        using var surface = SkSurfaces.Raster(imageInfo)!;
        using var p = new SkPaint();
        surface.Canvas.DrawRect(SkRect.MakeXYWH(20, 20, 40, 40), p);
        var colorSpace2 = SkColorSpace.MakeSRGB();
        var imageInfo2 = SkImageInfo.Make(100, 100, SkColorType.N32, SkAlphaType.Premul, colorSpace2);
        using var surface2 = SkSurfaces.Raster(imageInfo2)!;
        using (var snapshot = surface.MakeImageSnapshot()) surface2.Canvas.DrawImage(snapshot, 0, 0);
        using (var snapshot = surface.MakeImageSnapshot()) canvas.DrawImage(snapshot, 0, 0);
        using (var snapshot = surface2.MakeImageSnapshot()) canvas.DrawImage(snapshot, 50, 0);
    }

    static ReadOnlySpan<byte> Example3psPixels => [0x00, 0x00, 0x00, 0x00, 0xff, 0xff];

    [Fiddle(320, 256)]
    static void example3ps(SkCanvas canvas)
    {
        static SkMatrix SetPsMatrix(float sx, float kx, float ky, float sy, float tx, float ty, int h)
        {
            var m = new SkMatrix();
            m.SetAll(sx, -kx, -tx * sx - (ty - h) * kx, -ky, sy, (ty - h) * sy + tx * ky, 0, 0, 1);
            return m;
        }

        canvas.Save();
        canvas.Scale(15, -15);
        canvas.Translate(0, -28);
        using var builder = new SkPathBuilder();
        using var path = builder
            .MoveTo(2, 2)
            .LineTo(3, 3)
            .LineTo(3, 4)
            .LineTo(2, 4)
            .LineTo(1, 5)
            .Close()
            .Detach();
        using var p = new SkPaint();
        p.AntiAlias = true;
        p.StrokeWidth = 0.1f;
        canvas.Save();
        canvas.Translate(0, 18);
        p.Color = SkColors.Gray;
        canvas.DrawPath(path, p);
        canvas.Restore();
        p.SetStyle(SkPaint.Style.Stroke);
        canvas.Save();
        canvas.Translate(8, 19);
        canvas.Rotate(90);
        p.Color = SkColors.Red;
        canvas.DrawPath(path, p);
        canvas.Restore();
        canvas.Save();
        canvas.Translate(5, 23);
        canvas.Rotate(-90);
        p.Color = SkColors.Blue;
        canvas.DrawPath(path, p);
        canvas.Restore();
        canvas.Save();
        canvas.Translate(14, 18);
        canvas.Scale(-1, 1);
        p.Color = 0xFF007F00;
        canvas.DrawPath(path, p);
        canvas.Restore();
        canvas.Restore();
        canvas.Scale(15, 15);
        canvas.Translate(0, 24);
        using var data = SkData.MakeWithoutCopy(Example3psPixels);
        var info = SkImageInfo.Make(3, 2, SkColorType.Gray_8, SkAlphaType.Opaque);
        using var image = SkImages.RasterFromData(info, data, 3);
        ReadOnlySpan<(float Sx, float Kx, float Ky, float Sy, float Tx, float Ty)> placements =
        [
            (1, 0, 0, 1, -1, -24),
            (0, 1, 1, 0, -24, -5),
            (0, 1, -1, 0, 27, -8),
            (0, -1, -1, 0, -24, 13),
            (-1, 0, 0, -1, 17, 26),
            (-1, 0, 0, 1, 21, -24),
        ];
        foreach (var (sx, kx, ky, sy, tx, ty) in placements)
        {
            canvas.Save();
            canvas.Concat(SetPsMatrix(sx, kx, ky, sy, tx, ty, 2));
            canvas.DrawImage(image, 0, 0);
            canvas.Restore();
        }
    }

    [Fiddle(256, 256)]
    static unsafe void gpu8888diff(SkCanvas canvas)
    {
        canvas.Scale(16, 16);
        using var bitmap = new SkBitmap();
        var imageInfo = SkImageInfo.Make(2, 2, SkColorType.RGBA_8888, SkAlphaType.Premul);
        bitmap.AllocPixels(imageInfo);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(SkColors.Green);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, 0);
        offscreen.Clear(SkColors.Gray);
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 2, 2);
        static uint Pack8888(uint a, uint r, uint g, uint b) => (a << 24) | (b << 16) | (g << 8) | (r << 0);
        var red8888 = stackalloc uint[] { Pack8888(0xFF, 0xFF, 0x0, 0x0), Pack8888(0xFF, 0xbb, 0x0, 0x0),
                                          Pack8888(0xFF, 0x99, 0x0, 0x0), Pack8888(0xFF, 0x55, 0x0, 0x0) };
        var blue8888 = stackalloc uint[] { Pack8888(0xFF, 0x0, 0x0, 0x0FF), Pack8888(0xFF, 0x0, 0x0, 0x0bb),
                                           Pack8888(0xFF, 0x0, 0x0, 0x099), Pack8888(0xFF, 0x0, 0x0, 0x055) };
        var redPixmap = new SkPixmap(imageInfo, (nint)red8888, 8);
        if (bitmap.WritePixels(redPixmap, 0, 0))
        {
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 4, 4);
        }
        var bluePixmap = new SkPixmap(imageInfo, (nint)blue8888, 8);
        if (bitmap.WritePixels(bluePixmap, 0, 0))
        {
            using var image = bitmap.AsImage();
            canvas.DrawImage(image, 6, 6);
        }
    }

    [Fiddle(256, 256)]
    static void default2(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawLine(20, 20, 100, 100, p);
    }

    [Fiddle(256, 256)]
    static void gamma_mask_filter(SkCanvas canvas)
    {
        const string text = "Skia";
        canvas.DrawColor(SkColors.White);
        using var font = Fiddle.Font(80);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        canvas.DrawString(text, 16, 80, font, paint);
        using (var gamma = SkTableMaskFilter.CreateGamma(4.0f))
        {
            paint.MaskFilter = gamma;
            canvas.DrawString(text, 16, 160, font, paint);
        }
        using (var gamma = SkTableMaskFilter.CreateGamma(0.25f))
        {
            paint.MaskFilter = gamma;
            canvas.DrawString(text, 16, 240, font, paint);
        }
    }

    [Fiddle(256, 256)]
    static void ChromeMDRefreshTabs(SkCanvas canvas)
    {
        static SkPath GetInteriorPath(float scale, SkISize size, float endcapWidth)
        {
            var right = size.Width * scale;
            var bottom = MathF.Ceiling(size.Height * scale);
            var endcapRadius = endcapWidth / 2;
            using var rightPath = new SkPathBuilder();
            rightPath.MoveTo(right, bottom);
            rightPath.ArcTo(SkPoint.Make(endcapRadius, endcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(right - endcapRadius, bottom - endcapRadius));
            rightPath.LineTo(right - endcapRadius, endcapRadius);
            rightPath.ArcTo(SkPoint.Make(endcapRadius, endcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(right - endcapWidth, 0));
            rightPath.LineTo(0, 0);
            rightPath.LineTo(0, bottom);
            rightPath.Close();
            using var leftPath = new SkPathBuilder();
            leftPath.MoveTo(endcapWidth, 0);
            leftPath.ArcTo(SkPoint.Make(endcapRadius, endcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CCW, SkPoint.Make(endcapRadius, endcapRadius));
            leftPath.LineTo(endcapRadius, bottom - endcapRadius);
            leftPath.ArcTo(SkPoint.Make(endcapRadius, endcapRadius), 90, SkPathBuilder.ArcSize.Small,
                SkPathDirection.CW, SkPoint.Make(0, bottom));
            leftPath.LineTo(right, bottom);
            leftPath.LineTo(right, 0);
            leftPath.Close();
            using var left = leftPath.Detach();
            using var rightDetached = rightPath.Detach();
            return SkPathOps.Op(left, rightDetached, SkPathOp.Intersect) ?? new SkPath();
        }

        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 1;
        using var path = GetInteriorPath(1.0f, SkISize.Make(250, 36), 16);
        canvas.DrawPath(path, p);
    }

    [Fiddle(256, 256)]
    static unsafe void draw_pixel_array(SkCanvas canvas)
    {
        const int width = 4;
        const int height = 4;
        fixed (uint* pixels = PixelArray)
        {
            var pixmap = new SkPixmap(SkImageInfo.Make(width, height, SkColorType.N32, SkAlphaType.Premul), (nint)pixels, sizeof(uint) * width);
            using var img = SkImages.RasterFromPixmapCopy(pixmap);
            canvas.Scale(16, 16);
            canvas.DrawImage(img, 6, 6);
        }
    }

    [Fiddle(350, 256)]
    static void bug767834(SkCanvas canvas) => DrawPieWedges(canvas);

    [Fiddle(384, 256)]
    static void crbug_663246(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(0.5f, 0.5f);
        p.StrokeWidth = 195.23635741822847f;
        using var path = new SkPathBuilder();
        path.MoveTo(488, 182.10368918639688f);
        path.CubicTo(572, 182.10368918639688f, 572, 97.61817870911423f, 655, 97.61817870911423f);
        p.Color = SkColors.Green;
        using (var detached = path.Detach()) canvas.DrawPath(detached, p);
        p.StrokeWidth = 504.6189756548017f;
        path.Reset();
        path.MoveTo(20, 252.30948782740091f);
        path.CubicTo(31, 252.30948782740091f, 31, 278.79312771879796f, 41, 278.79312771879796f);
        p.Color = SkColors.Red;
        using (var detached = path.Detach()) canvas.DrawPath(detached, p);
    }

    [Fiddle(800, 600)]
    static void massive_coordinates_svg(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var r = SkRect.MakeLTRB(0, 0, 800, 590);
        paint.Color = SkColors.Green;
        canvas.DrawRect(r, paint);
        canvas.ClipRect(r);
        paint.Color = SkColors.Black;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 1;
        using (var path = SkPath.Line(SkPoint.Make(-1000, 12345678901234567890f), SkPoint.Make(200, 200)))
            canvas.DrawPath(path, paint);
        using (var path = SkPath.Line(SkPoint.Make(600, 400), SkPoint.Make(1000, -9.8765432109876543210e+19f)))
            canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static unsafe void blurbug(SkCanvas canvas)
    {
        var pixels = stackalloc byte[]
        {
            0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00, 0x00,
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00,
            0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0x00, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00,
        };
        using var bitmap = new SkBitmap();
        bitmap.InstallPixels(SkImageInfo.MakeA8(8, 8), (nint)pixels, 8);
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Solid, 3);
        paint.MaskFilter = blur;
        var sampling = new SkSamplingOptions();
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xFF007F00 })
        {
            paint.Color = color;
            using var image = bitmap.AsImage();
            canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), SkRect.MakeWH(32, 32), sampling, paint, SkCanvas.SrcRectConstraint.Strict);
            canvas.Translate(48, 0);
        }
    }

    [Fiddle(256, 46)]
    static void draw_text_fails(SkCanvas canvas)
    {
        using var font = Fiddle.Font(12);
        using var paint = new SkPaint();
        canvas.DrawString("ABCDE ⒶⒷⒸⒹⒺ 𝓐𝓑𝓒𝓓𝓔", 18, 32, font, paint);
    }

    [Fiddle(256, 256)]
    static void failing_example(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawLine(20, 20, 100, 100, p);
    }

    [Fiddle(256, 256)]
    static void f16(SkCanvas canvas)
    {
        static SkImageInfo MakeF16Info(SkISize size) =>
            SkImageInfo.Make(size.Width, size.Height, SkColorType.RGBA_F16, SkAlphaType.Premul, SkColorSpace.MakeSRGBLinear());

        using var data = SkData.MakeWithCopy(Convert.FromBase64String(F16Png))!;
        var result = SkCodec.Result.Success;
        using var codec = SkPngDecoder.Decode(data, ref result, 0);
        if (codec == null)
            return;
        using var bm = new SkBitmap();
        bm.AllocPixels(MakeF16Info(codec.Info.Dimensions));
        var r = codec.GetPixels(bm.Info, bm.Pixels, bm.RowBytes);
        if (r != SkCodec.Result.Success)
        {
            canvas.Clear(SkColors.Red);
            return;
        }
        canvas.Scale(4, 4);
        using var image = bm.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(201, 201)]
    static void GradientShader_MakeLinear(SkCanvas canvas)
    {
        using var strokePaint = new SkPaint();
        strokePaint.SetStyle(SkPaint.Style.Stroke);
        strokePaint.Color = SkColors.Black;
        using var p = new SkPaint();
        p.SetStyle(SkPaint.Style.Fill);
        var transparentGreen = SkColors4f.Green.WithAlpha(0);
        ReadOnlySpan<SkColor4f> colors = [transparentGreen, SkColors4f.Blue, SkColors4f.Red];
        ReadOnlySpan<float> positions = [0.0f, 0.65f, 1.0f];
        for (var i = 0; i < 4; i++)
        {
            float blockX = i % 2 * 100;
            float blockY = i / 2 * 100;
            var interpolation = new SkGradient.Interpolation { InPremulValue = SkGradient.Interpolation.InPremul.No };
            if (i % 2 == 1)
                interpolation.InPremulValue = SkGradient.Interpolation.InPremul.Yes;
            var matr = SkMatrix.I();
            if (i / 2 == 1)
                matr.SetRotate(45, blockX, blockY);
            using var lgs = SkShaders.LinearGradient(SkPoint.Make(blockX, blockY), SkPoint.Make(blockX + 50, blockY + 100), colors, positions,
                SkTileMode.Mirror, null, interpolation, matr);
            p.Shader = lgs;
            var r = SkRect.MakeLTRB(blockX, blockY, blockX + 100, blockY + 100);
            canvas.DrawRect(r, p);
            canvas.DrawRect(r, strokePaint);
        }
    }

    [Fiddle(256, 256)]
    static void count_verbs(SkCanvas canvas)
    {
        static SkPath MakePath(SkFont font)
        {
            var path = new SkPath();
            var text = "SKIA"u8;
            SkTextUtils.GetPath(text, SkTextEncoding.UTF8, 0, 0, font, path);
            return path;
        }

        static void CountVerbs(SkPath path, Span<int> counts)
        {
            using var it = new SkPath.Iter(path, false);
            counts.Clear();
            while (it.Next() is { } rec)
            {
                counts[(int)rec.Verb]++;
                rec.Dispose();
            }
        }

        using var typeface = Fiddle.FontManager.MatchFamilyStyle("DejaVu Sans Mono", new SkFontStyle());
        using var font = new SkFont(typeface ?? Fiddle.Typeface, 30);
        using var path = MakePath(font);
        Span<int> counts = stackalloc int[6];
        CountVerbs(path, counts);
        ReadOnlySpan<string> verbs = ["Move", "Line", "Quad", "Conic", "Cubic", "Close"];
        var pt = SkPoint.Make(10.0f, 5.0f + font.Spacing);
        using var p = new SkPaint();
        canvas.Clear(SkColors.White);
        for (var i = 0; i < 6; ++i)
        {
            canvas.DrawString($"{verbs[i],-5} {counts[i],3}", pt.X, pt.Y, font, p);
            pt.Y += font.Spacing;
        }
    }

    [Fiddle(256, 256)]
    static void fluttershadow(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.AntiAlias = true;
        using var path = new SkPathBuilder();
        path.MoveTo(50.0f, 50.0f);
        path.LineTo(60.0f, 50.0f);
        path.LineTo(60.0f, 60.0f);
        path.LineTo(70.0f, 60.0f);
        path.LineTo(70.0f, 50.0f);
        path.LineTo(150.0f, 50.0f);
        path.LineTo(150.0f, 150.0f);
        path.LineTo(50.0f, 150.0f);
        path.Close();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 3);
        p.MaskFilter = blur;
        using var detached = path.Detach();
        canvas.DrawPath(detached, p);
    }

    [Fiddle(256, 256)]
    static void issue640176(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        float startAngle = -0.5235985f, endAngle = -2.439e-4f, radius = 120;
        canvas.Translate(radius, radius);
        using var path = new SkPathBuilder();
        path.MoveTo(0, 0);
        path.LineTo(radius * MathF.Cos(startAngle), radius * MathF.Sin(startAngle));
        var oval = SkRect.MakeLTRB(-radius, -radius, radius, radius);
        path.ArcTo(oval, (float)(startAngle * 180 / 3.14159265359), (float)((endAngle - startAngle) * 180 / 3.14159265359), false);
        using (var snapshot = path.Snapshot()) canvas.DrawPath(snapshot, p);
        p.SetStyle(SkPaint.Style.Stroke);
        p.Color = SkColors.Green;
        using (var snapshot = path.Snapshot()) canvas.DrawPath(snapshot, p);
    }

    [Fiddle(256, 256)]
    static void crbug_918512(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.Yellow);
        using (new SkAutoCanvasRestore(canvas, false))
        {
            canvas.SaveLayer(null, null);
            canvas.DrawColor(SkColors.Cyan);
            using (new SkAutoCanvasRestore(canvas, false))
            {
                using var lumaFilter = new SkPaint();
                lumaFilter.SetBlendMode(SkBlendMode.DstIn);
                using var luma = SkLumaColorFilter.Make();
                lumaFilter.ColorFilter = luma;
                canvas.SaveLayer(null, lumaFilter);
                canvas.DrawColor(SkColors.Transparent);
                using var paint = new SkPaint();
                paint.Color = SkColors.Gray;
                canvas.DrawRect(SkRect.MakeLTRB(0, 0, 128, 256), paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static unsafe void draw_a8_bitmap(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeA8(256, 256));
        for (var y = 0; y < bitmap.Height; ++y)
        {
            for (var x = 0; x < bitmap.Width; ++x)
                *(byte*)bitmap.GetAddr(x, y) = (byte)((2 * x + 2 * y) & 0xFF);
        }
        using var paint = new SkPaint();
        paint.Color = 0xFF00FF00;
        canvas.Clear(0xFF000000);
        using var image = bitmap.AsImage();
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(image, 0, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void Mask_Filter_Methods(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Solid, 3);
        paint.MaskFilter = blur;
        canvas.DrawRect(SkRect.MakeXYWH(40, 40, 175, 175), paint);
    }

    static readonly bool s_purplestampDrawWithRasterImage = true;
    static readonly SkColorType s_purplestampColorType = SkColorType.N32;

    [Fiddle(256, 256)]
    static void purplestamp(SkCanvas canvas)
    {
        static void DrawStamp(SkCanvas canvas, int size)
        {
            canvas.Save();
            canvas.ClipRect(SkRect.MakeWH(size, size), SkClipOp.Intersect, true);
            canvas.Clear(0x3F000000);
            using var paint = new SkPaint();
            paint.AntiAlias = true;
            paint.Color = SkColors.Black;
            canvas.DrawRRect(SkRRect.MakeOval(SkRect.MakeXYWH(size / 4, size / 4, size / 2, size / 2)), paint);
            paint.SetStyle(SkPaint.Style.Stroke);
            paint.StrokeWidth = 20;
            canvas.DrawRect(SkRect.MakeWH(size, size), paint);
            canvas.Restore();
        }

        static SkImage? StampImage(int size)
        {
            using var surface = SkSurfaces.Raster(SkImageInfo.Make(size, size, s_purplestampColorType, SkAlphaType.Premul))!;
            DrawStamp(surface.Canvas, size);
            return surface.MakeImageSnapshot();
        }

        using var paint = new SkPaint();
        using var filter = SkColorFilters.Blend(0xFF7F00FF, SkBlendMode.SrcIn);
        paint.ColorFilter = filter;
        paint.AntiAlias = true;
        var sampling = new SkSamplingOptions(SkFilterMode.Linear, SkMipmapMode.Linear);
        canvas.Rotate(30);
        canvas.Translate(60, 0);
        var stampSize = 200;
        if (s_purplestampDrawWithRasterImage)
        {
            using var stamp = StampImage(stampSize);
            canvas.DrawImage(stamp, 0, 0, sampling, paint);
        }
        else
        {
            canvas.SaveLayer(null, paint);
            DrawStamp(canvas, stampSize);
            canvas.Restore();
        }
    }

    static float PingPong(double t, float period, float phase, float ends, float mid)
    {
        var value = (t + phase) % period;
        var half = period / 2.0;
        var diff = Math.Abs(value - half);
        return (float)(ends + (1.0 - diff / half) * (mid - ends));
    }

    [Fiddle(256, 256)]
    static void pong(SkCanvas canvas)
    {
        const double frame = 0.5;
        const double duration = 10;
        canvas.Clear(SkColors.Black);
        var ballX = PingPong(frame * duration, 2.5f, 0.0f, 0.0f, 1.0f);
        var ballY = PingPong(frame * duration, 2.0f, 0.4f, 0.0f, 1.0f);
        using var p = new SkPaint();
        p.Color = SkColors.White;
        p.AntiAlias = true;
        var bX = ballX * 472 + 20;
        var bY = ballY * 200 + 28;
        if (canvas.RecordingContext != null)
        {
            canvas.DrawRect(SkRect.MakeXYWH(236, bY - 15, 10, 30), p);
            bX -= 256;
        }
        else
        {
            canvas.DrawRect(SkRect.MakeXYWH(10, bY - 15, 10, 30), p);
        }
        canvas.DrawCircle(bX, bY, 5, p);
    }

    [Fiddle(350, 350)]
    static void draw_patch(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        using var p = new SkPaint();
        p.AntiAlias = true;
        ReadOnlySpan<SkColor4f> colors =
        [
            SkColors4f.Red, SkColors4f.Cyan, SkColors4f.Green, SkColors4f.White,
            SkColors4f.Magenta, SkColors4f.Blue, SkColors4f.Yellow,
        ];
        using var shader = SkShaders.LinearGradient(SkPoint.Make(100.0f / 4.0f, 0.0f), SkPoint.Make(3.0f * 100.0f / 4.0f, 100.0f), colors, default, SkTileMode.Mirror);
        p.Shader = shader;
        ReadOnlySpan<SkPoint> cubics =
        [
            SkPoint.Make(100, 100), SkPoint.Make(150, 50), SkPoint.Make(250, 150), SkPoint.Make(300, 100),
            SkPoint.Make(250, 150), SkPoint.Make(350, 250), SkPoint.Make(300, 300), SkPoint.Make(250, 250),
            SkPoint.Make(150, 350), SkPoint.Make(100, 300), SkPoint.Make(50, 250), SkPoint.Make(150, 150),
        ];
        ReadOnlySpan<SkPoint> texCoords = [SkPoint.Make(0, 0), SkPoint.Make(100, 0), SkPoint.Make(100, 100), SkPoint.Make(0, 100)];
        canvas.DrawPatch(cubics, [], texCoords, SkBlendMode.SrcOver, p);
    }

    [Fiddle(256, 256)]
    static void redwhiteonblue(SkCanvas canvas)
    {
        canvas.Clear(SkColors.Blue);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.Color = SkColors.White;
        canvas.DrawRect(SkRect.MakeLTRB(10.5f, 10.5f, 120.5f, 120.5f), paint);
        paint.Color = SkColors.Red;
        canvas.DrawRect(SkRect.MakeLTRB(120.5f, 10.5f, 230.5f, 120.5f), paint);
    }

    [Fiddle(256, 256)]
    static void shader_alphaimage(SkCanvas canvas)
    {
        static SkImage? AlphaImage()
        {
            using var s = SkSurfaces.Raster(SkImageInfo.MakeA8(128, 128))!;
            s.Canvas.Clear(SkColor.FromArgb(0xF0, 0x00, 0x00, 0x00));
            return s.MakeImageSnapshot();
        }

        static SkShader? LinearGradient()
        {
            ReadOnlySpan<SkColor4f> gc =
            [
                SkColors4f.Cyan, SkColors4f.Blue, SkColors4f.Magenta,
                SkColors4f.Red, SkColors4f.Yellow, SkColors4f.Green,
            ];
            return SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 256), gc, default, SkTileMode.Clamp);
        }

        canvas.Clear(SkColors.LightGray);
        using var p = new SkPaint();
        using var shader = LinearGradient();
        p.Shader = shader;
        using var i = AlphaImage();
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(i, 128, 0, sampling, p);
        canvas.DrawRect(SkRect.MakeLTRB(0, 128, 128, 256), p);
    }

    [Fiddle(256, 100)]
    static void setimagefilter(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocN32Pixels(100, 100);
        using var offscreen = new SkCanvas(bitmap);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.Color = SkColors.White;
        using var font = Fiddle.Font(96);
        offscreen.Clear(0);
        offscreen.DrawString("e", 20, 70, font, paint);
        using var filter = SkImageFilters.PointLitDiffuse(SkPoint3.Make(80, 100, 10), SkColors.White, 1, 2, null);
        paint.ImageFilter = filter;
        using var image = bitmap.AsImage();
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(image, 0, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void radial_gradient_test(SkCanvas canvas)
    {
        const int SIZE = 121;
        var half = SIZE * 0.5f;
        var preColor = new SkColor4f { R = 1, G = 0, B = 0, A = 1 };
        var postColor = new SkColor4f { R = 0, G = 0, B = 1, A = 1 };
        var color0 = new SkColor4f { R = 0, G = 0, B = 0, A = 1 };
        var color1 = new SkColor4f { R = 0, G = 1, B = 0, A = 1 };
        ReadOnlySpan<SkColor4f> cs = [preColor, color0, color1, postColor];
        ReadOnlySpan<float> pos = [0, 0, 1, 1];
        using var s = SkShaders.RadialGradient(SkPoint.Make(half, half), half - 10, cs, pos, SkTileMode.Clamp);
        using var p = new SkPaint();
        var rect = SkRect.MakeWH(SIZE, SIZE);
        p.Shader = s;
        canvas.DrawRect(rect, p);
    }

    [Fiddle(256, 256)]
    static void radial_gradient_shader_with_animated_color(SkCanvas canvas)
    {
        const double frame = 0.5;
        var p = (float)(0.5 * (1 - Math.Cos(6.28318548f * frame)));
        var blue = new SkColor4f { R = 0, G = 0, B = p, A = 1 };
        ReadOnlySpan<SkColor4f> colors = [blue, SkColors4f.Yellow];
        using var paint = new SkPaint();
        using var shader = SkShaders.RadialGradient(SkPoint.Make(128.0f, 128.0f), 180.0f, colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(1536, 512)]
    static void SkFontMgr_example2(SkCanvas canvas)
    {
        static string ToStr(SkFontStyle.Slant s) => s switch
        {
            SkFontStyle.Slant.Upright => "SkFontStyle::kUpright_Slant",
            SkFontStyle.Slant.Italic => "SkFontStyle::kItalic_Slant",
            SkFontStyle.Slant.Oblique => "SkFontStyle::kOblique_Slant",
            _ => "",
        };

        var fontMgr = Fiddle.FontManager;
        float x = 10, y = 10;
        float textScale = 24;
        using var paint = new SkPaint();
        for (var i = 0; i < fontMgr.CountFamilies(); ++i)
        {
            using var familyName = new SkString();
            fontMgr.GetFamilyName(i, familyName);
            using var styleSet = fontMgr.CreateStyleSet(i);
            if (styleSet == null)
                continue;
            for (var j = 0; j < styleSet.Count(); ++j)
            {
                var fontStyle = new SkFontStyle();
                using var style = new SkString();
                styleSet.GetStyle(j, ref fontStyle, style);
                var family = familyName.CStr();
                var s = $"SkFont font(fontMgr->legacyMakeTypeface(\"{family}\", SkFontStyle({fontStyle.GetWeight(),3}, {fontStyle.GetWidth(),1}, {ToStr(fontStyle.GetSlant()),-27}), {textScale});";
                using var typeface = fontMgr.LegacyMakeTypeface(family, fontStyle);
                using var font = new SkFont(typeface, textScale);
                y += font.Spacing * 1.5f;
                canvas.DrawString(s, x, y, font, paint);
            }
        }
    }

    static SkPath ShaderStar()
    {
        const float R = 60.0f, C = 128.0f;
        using var path = new SkPathBuilder();
        path.MoveTo(C + R, C);
        for (var i = 1; i < 15; ++i)
        {
            var a = 0.44879895f * i;
            var r = R + R * (i % 2);
            path.LineTo(C + r * MathF.Cos(a), C + r * MathF.Sin(a));
        }
        return path.Detach();
    }

    [Fiddle(256, 256)]
    static void shader(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var effect = SkDiscretePathEffect.Make(10.0f, 4.0f);
        paint.PathEffect = effect;
        ReadOnlySpan<SkColor4f> colors = [SkColor.FromRgb(66, 133, 244).ToColor4f(), SkColor.FromRgb(15, 157, 88).ToColor4f()];
        using var gradient = SkShaders.LinearGradient(SkPoint.Make(0.0f, 0.0f), SkPoint.Make(256.0f, 256.0f), colors, default, SkTileMode.Clamp);
        paint.Shader = gradient;
        paint.AntiAlias = true;
        canvas.Clear(SkColors.White);
        using var path = ShaderStar();
        canvas.DrawPath(path, paint);
    }

    static void DrawLogoLetters(SkCanvas canvas, SkPaint p)
    {
        using var s = new SkPathBuilder();
        s.MoveTo(34.63f, 100.63f);
        s.CubicTo(44.38f, 88.57f, 59.87f, 82.86f, 74.88f, 81.2f);
        s.CubicTo(97.4f, 78.5f, 120.27f, 83.25f, 140.87f, 92.37f);
        s.LineTo(127.12f, 127.14f);
        s.CubicTo(113.55f, 121.16f, 99.04f, 115.9f, 83.98f, 116.56f);
        s.CubicTo(78.86f, 116.75f, 72.88f, 118.54f, 70.71f, 123.69f);
        s.CubicTo(68.62f, 128.43f, 71.52f, 133.68f, 75.58f, 136.27f);
        s.CubicTo(91.49f, 146.66f, 110.67f, 151.38f, 125.46f, 163.6f);
        s.CubicTo(132.35f, 169.11f, 137.33f, 176.9f, 139.36f, 185.49f);
        s.CubicTo(142.55f, 199.14f, 140.94f, 214.31f, 133.13f, 226.17f);
        s.CubicTo(126.23f, 236.96f, 114.82f, 244.16f, 102.75f, 247.89f);
        s.CubicTo(87.95f, 252.51f, 72.16f, 252.21f, 56.88f, 250.78f);
        s.CubicTo(45.54f, 249.72f, 34.64f, 246.05f, 24.32f, 241.36f);
        s.LineTo(24.25f, 201.1f);
        s.CubicTo(38.23f, 208.15f, 53.37f, 213.15f, 68.98f, 214.75f);
        s.CubicTo(75.42f, 215.25f, 82.17f, 215.63f, 88.31f, 213.27f);
        s.CubicTo(92.84f, 211.53f, 96.4f, 206.93f, 95.86f, 201.93f);
        s.CubicTo(95.64f, 196.77f, 91.1f, 193.38f, 87.03f, 190.99f);
        s.CubicTo(71.96f, 182.67f, 54.94f, 177.66f, 41.5f, 166.57f);
        s.CubicTo(33.19f, 159.73f, 27.51f, 149.8f, 26.1f, 139.11f);
        s.CubicTo(24.09f, 125.88f, 25.91f, 111.25f, 34.63f, 100.63f);
        using (var path = s.Detach()) canvas.DrawPath(path, p);
        using var k = new SkPathBuilder();
        k.MoveTo(160.82f, 82.85f);
        k.LineTo(206.05f, 82.85f);
        k.LineTo(206.05f, 155.15f);
        k.LineTo(254.83f, 82.84f);
        k.LineTo(304.01f, 82.85f);
        k.LineTo(251.52f, 157.27f);
        k.LineTo(303.09f, 249.42f);
        k.LineTo(252.28f, 249.4f);
        k.LineTo(219.18f, 185.75f);
        k.LineTo(206.23f, 193.45f);
        k.LineTo(206.05f, 249.42f);
        k.LineTo(160.82f, 249.42f);
        k.LineTo(160.82f, 82.85f);
        using (var path = k.Detach()) canvas.DrawPath(path, p);
        using var a = new SkPathBuilder();
        a.MoveTo(426.45f, 218.16f);
        a.LineTo(480.705f, 218.16f);
        a.LineTo(489.31f, 249.4f);
        a.LineTo(538.54f, 249.42f);
        a.LineTo(483.56f, 82.18f);
        a.LineTo(423.43f, 82.17f);
        a.LineTo(369.13f, 249.42f);
        a.LineTo(418.5f, 249.47f);
        a.LineTo(453.75f, 109.83f);
        a.LineTo(471.77f, 181.28f);
        a.LineTo(430.5f, 181.28f);
        using (var path = a.Detach()) canvas.DrawPath(path, p);
    }

    static void DrawLogoTriangle(SkCanvas canvas, SkPaint p)
    {
        using var triangle = new SkPathBuilder();
        triangle.MoveTo(362.64f, 257.32f);
        triangle.LineTo(335.292f, 293.392f);
        triangle.LineTo(307.8f, 257.48f);
        triangle.LineTo(362.64f, 257.32f);
        using var path = triangle.Detach();
        canvas.DrawPath(path, p);
    }

    static SkShader? LogoLineGradient()
    {
        ReadOnlySpan<SkColor4f> lineColors = [((SkColor)0x30565656).ToColor4f(), ((SkColor)0xFF565656).ToColor4f()];
        return SkShaders.LinearGradient(SkPoint.Make(160, 290), SkPoint.Make(341, 290), lineColors, default, SkTileMode.Clamp);
    }

    [Fiddle(816, 464)]
    static void SKIA_LOGO_pride(SkCanvas canvas)
    {
        canvas.Scale(4.0f, 4.0f);
        var background = SkColors.White;
        SkColor lettering = 0xFF292929;
        ReadOnlySpan<SkColor> rainbow = [0xFFE40303, 0xFFFF8C00, 0xFFFFED00, 0xFF008026, 0xFF004CFF, 0xFF732982];
        ReadOnlySpan<SkColor> progress = [0xFFFFD800, 0xFFFFFFFF, 0xFFFFAFC8, 0xFF74D7EE, 0xFF613915, 0xFF000000];
        SkColor iViolet = 0xFF7902AA;
        using var p = new SkPaint();
        p.AntiAlias = true;
        canvas.Clear(background);
        canvas.Scale(0.363f, 0.363f);
        var leftX = 310.0f;
        const float kIWidth = 50.0f;
        var deltaWidth = kIWidth / rainbow.Length;
        foreach (var color in rainbow)
        {
            p.Color = color;
            canvas.DrawRect(SkRect.MakeLTRB(leftX, 82.25f, leftX + deltaWidth, 249.2f), p);
            leftX += deltaWidth;
        }
        var triHeight = deltaWidth * (progress.Length + 1);
        canvas.Save();
        canvas.ClipRect(SkRect.MakeLTRB(310.0f, 82.25f, 360.0f, 249.2f), SkClipOp.Intersect, false);
        using var t = new SkPathBuilder();
        for (var i = progress.Length - 1; i >= 0; --i)
        {
            p.Color = progress[i];
            t.MoveTo(335.0f, 82.25f + triHeight);
            t.RLineTo(200.0f, -200.0f);
            t.RLineTo(-400.0f, 0.0f);
            t.RLineTo(200.0f, 200.0f);
            using var tri = t.Detach();
            canvas.DrawPath(tri, p);
            triHeight -= deltaWidth;
        }
        using (var c = new SkPaint())
        {
            c.Color = iViolet;
            c.SetStroke(true);
            c.StrokeWidth = 1.5f;
            c.AntiAlias = true;
            canvas.DrawCircle(SkPoint.Make(335.0f, 88.5f), deltaWidth * 0.6f, c);
        }
        canvas.Restore();
        p.Color = lettering;
        canvas.DrawCircle(335.355f, 45.965f, 29.25f, p);
        DrawLogoLetters(canvas, p);
        p.Color = lettering;
        DrawLogoTriangle(canvas, p);
        using var line = LogoLineGradient();
        p.Shader = line;
        var rrect = SkRRect.Create();
        rrect.SetRectXY(SkRect.MakeLTRB(138, 291, 341, 300), 25.0f, 5.0f);
        canvas.DrawRRect(rrect, p);
    }

    [Fiddle(256, 256)]
    static void l_system_plant(SkCanvas canvas)
    {
        const double frame = 0.5;

        static string E(string s)
        {
            var result = new StringBuilder();
            foreach (var c in s)
                result.Append(c switch { 'X' => "F-[[X]+X]+F[+FX]-X", 'F' => "FF", _ => c.ToString() });
            return result.ToString();
        }

        canvas.DrawColor(SkColors.LightGray);
        using var p = new SkPaint();
        p.Color = 0xFFA6761D;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 1;
        var ptstack = new Stack<(float X, float Y, float A)>();
        var plant = E(E(E(E(E("X")))));
        const double len = 2.5;
        (float X, float Y, float A) pt = (128, 256, 3.14f);
        using var path = new SkPathBuilder();
        path.MoveTo(pt.X, pt.Y);
        foreach (var c in plant)
        {
            if (c == 'F')
            {
                pt.X += (float)(len * Math.Sin(pt.A));
                pt.Y += (float)(len * Math.Cos(pt.A));
                path.LineTo(pt.X, pt.Y);
            }
            else if (c == '+')
            {
                pt.A += (float)(0.15 + Math.Sin(frame * 2.0 * 3.14159) * 0.05);
            }
            else if (c == '-')
            {
                pt.A += (float)(-0.15 + Math.Sin(frame * 2.0 * 3.14159) * 0.05);
            }
            else if (c == '[')
            {
                ptstack.Push(pt);
            }
            else if (c == ']')
            {
                pt = ptstack.Pop();
                path.MoveTo(pt.X, pt.Y);
            }
        }
        using var detached = path.Detach();
        canvas.DrawPath(detached, p);
    }

    [Fiddle(256, 256)]
    static void Shader_Methods_a(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var center = SkPoint.Make(50, 50);
        const float radius = 50;
        ReadOnlySpan<SkColor4f> colors = [new SkColor4f { R = 1, G = 1, B = 1, A = 1 }, default];
        using var shader = SkShaders.RadialGradient(center, radius, colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        foreach (var a in new[] { 0.3f, 0.6f, 1.0f })
        {
            paint.Alpha = (byte)((uint)(int)(a * 255));
            canvas.DrawCircle(center.X, center.Y, radius, paint);
            canvas.Translate(70, 70);
        }
    }

    [Fiddle(256, 256)]
    static void skbug_633528(SkCanvas canvas)
    {
        const string imageData =
            "iVBORw0KGgoAAAANSUhEUgAAAIIAAACCAgMAAAD3bfhuAAAACVBMVEUAAQAA///9//zBm4vlAAAACXBIWXMAAAsTAAALEwEAmpwYAAAAB3RJTUUH4AgCEgIgVhMHPAAAAOFJREFUWMOF2DFhAwEQA8EnEQgpHBQmEWiCoEKH0gw8Ww+C" +
            "fR728/+99/NL8aL4swhFKUZxFqEoxSjOIhSlGMVZhKIUoziLUJRiFGcRilKM4ixCUYpRnEUoSjGKswhFKUZxFqEoxSjOIhSlGMVZhKIUoziLUJRiFGcRilKM4ixCUYpRnEUoSjGKswhFKUZxFqEoxSjOIhSlGMVZhKIUoziLUJRiFGcRilKM" +
            "4ixCUYpRnEUoSjGKswhFKUZxFqEoxSjOIhSlGMVZhKIUoziLUJRiFGcRilKM4ixCUYpR3NuD5AN2iepKNbmGKgAAAABJRU5ErkJggg==";
        using var data = SkData.MakeWithCopy(Convert.FromBase64String(imageData))!;
        using var i = SkImages.DeferredFromEncodedData(data);
        canvas.Scale(0.99f, 1.01f);
        canvas.ClipRect(SkRect.MakeXYWH(64, 64, 128, 128));
        canvas.DrawImage(i, 63, 63);
    }

    [Fiddle(816, 464)]
    static void SKIA_LOGO_ANIMATE(SkCanvas canvas)
    {
        const double frame = 0.5;
        canvas.Scale(4.0f, 4.0f);
        var background = SkColors.White;
        SkColor lettering = 0xFF292929;
        using var p = new SkPaint();
        p.AntiAlias = true;
        canvas.Clear(background);
        canvas.Scale(0.363f, 0.363f);
        DrawLogoLetters(canvas, p);
        canvas.Save();
        var pos = frame > 0.5 ? 1 : (float)(frame * 2);
        canvas.Translate((1 - pos) * -200.0f, 0.0f);
        ReadOnlySpan<SkColor> rgb = [0xFFE94037, 0xFF70BF4F, 0xFF465BA6];
        var alpha = (byte)(pos * 255.999);
        p.Color = rgb[1];
        p.Alpha = (byte)(alpha);
        canvas.DrawRect(SkRect.MakeLTRB(326.0f, 82.25f, 343.9f, 249.2f), p);
        p.Color = rgb[0];
        p.Alpha = (byte)(alpha);
        canvas.DrawRect(SkRect.MakeLTRB(310.2f, 82.25f, 327.0f, 249.2f), p);
        p.Color = rgb[2];
        p.Alpha = (byte)(alpha);
        canvas.DrawRect(SkRect.MakeLTRB(342.9f, 82.25f, 358.87f, 249.2f), p);
        p.Color = lettering;
        canvas.DrawCircle(335.355f, 45.965f, 29.25f, p);
        p.Color = lettering;
        DrawLogoTriangle(canvas, p);
        canvas.Restore();
        using var line = LogoLineGradient();
        p.Shader = line;
        var rrectClip = SkRRect.Create();
        rrectClip.SetRectXY(SkRect.MakeLTRB(138, 291, 138 + pos * (341 - 138), 300), 25.0f, 5.0f);
        canvas.ClipRRect(rrectClip, SkClipOp.Intersect);
        var rrect = SkRRect.Create();
        rrect.SetRectXY(SkRect.MakeLTRB(138, 291, 341, 300), 25.0f, 5.0f);
        canvas.DrawRRect(rrect, p);
    }

    [Fiddle(256, 256)]
    static unsafe void Shader_Methods_b(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var bitmap = new SkBitmap();
        var pixels = stackalloc byte[] { 0x22, 0x55, 0x88, 0xBB, 0xFF };
        bitmap.InstallPixels(SkImageInfo.MakeA8(5, 1), (nint)pixels, 5);
        var sampling = new SkSamplingOptions();
        using var shader = bitmap.MakeShader(SkTileMode.Mirror, SkTileMode.Mirror, sampling);
        paint.Shader = shader;
        foreach (var c in new[] { SkColors.Red, SkColors.Blue, SkColors.Green })
        {
            paint.Color = c;
            canvas.DrawCircle(50, 50, 50, paint);
            canvas.Translate(70, 70);
        }
    }

    [Fiddle(256, 256)]
    static void UnicornPoop(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        for (var r = 0; r <= 255; r += 10)
        {
            for (var g = 0; g <= 255; g += 10)
            {
                for (var b = 0; b <= 255; b += 10)
                {
                    p.Color = SkColor.FromRgb((byte)r, (byte)g, (byte)b);
                    canvas.DrawRect(SkRect.MakeXYWH(r, g, b, 1), p);
                }
            }
        }
    }

    [Fiddle(256, 24)]
    static void TextBlob_serialize_2(SkCanvas canvas)
    {
        using var blobFont = Fiddle.Font();
        blobFont.Size = 24;
        using var blob = SkTextBlob.MakeFromText("Hello World"u8, blobFont)!;
        using var serialProcs = new SkSerialProcs();
        using var data = blob.Serialize(serialProcs)!;
        using var deserialProcs = new SkDeserialProcs();
        using var copy = SkTextBlob.Deserialize(data.ByteSpan, deserialProcs);
        using var paint = new SkPaint();
        canvas.DrawTextBlob(copy, 20, 20, paint);
    }

    [Fiddle(256, 256)]
    static void software_bitmap_w_perspective(SkCanvas canvas)
    {
        const double frame = 0.5;
        var image = Fiddle.Image;
        float width = image.Width;
        float height = image.Height;
        ReadOnlySpan<SkPoint> src = [SkPoint.Make(0, 0), SkPoint.Make(width, 0), SkPoint.Make(width * (float)frame, height * (float)frame), SkPoint.Make(0, height)];
        ReadOnlySpan<SkPoint> dst = [SkPoint.Make(0, 0), SkPoint.Make(width, 0), SkPoint.Make(width, height), SkPoint.Make(0, height)];
        var matrix = SkMatrix.PolyToPoly(src, dst) ?? SkMatrix.I();
        using var acr = new SkAutoCanvasRestore(canvas, true);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(816, 464)]
    static void SKIA_LOGO(SkCanvas canvas)
    {
        canvas.Scale(4.0f, 4.0f);
        var background = SkColors.White;
        ReadOnlySpan<SkColor> rgb = [0xFFE94037, 0xFF70BF4F, 0xFF465BA6];
        SkColor lettering = 0xFF292929;
        using var p = new SkPaint();
        p.AntiAlias = true;
        canvas.Clear(background);
        canvas.Scale(0.363f, 0.363f);
        p.Color = rgb[1];
        canvas.DrawRect(SkRect.MakeLTRB(326.0f, 82.25f, 343.9f, 249.2f), p);
        p.Color = rgb[0];
        canvas.DrawRect(SkRect.MakeLTRB(310.2f, 82.25f, 327.0f, 249.2f), p);
        p.Color = rgb[2];
        canvas.DrawRect(SkRect.MakeLTRB(342.9f, 82.25f, 358.87f, 249.2f), p);
        p.Color = lettering;
        canvas.DrawCircle(335.355f, 45.965f, 29.25f, p);
        DrawLogoLetters(canvas, p);
        p.Color = lettering;
        DrawLogoTriangle(canvas, p);
        using var line = LogoLineGradient();
        p.Shader = line;
        var rrect = SkRRect.Create();
        rrect.SetRectXY(SkRect.MakeLTRB(138, 291, 341, 300), 25.0f, 5.0f);
        canvas.DrawRRect(rrect, p);
    }

    [Fiddle(816, 464)]
    static void SKIA_LOGO_svg(SkCanvas canvas)
    {
        canvas.Scale(4.0f, 4.0f);
        var background = SkColors.White;
        ReadOnlySpan<SkColor> rgb = [0xFFE94037, 0xFF70BF4F, 0xFF465BA6];
        SkColor lettering = 0xFF292929;
        ReadOnlySpan<SkColor4f> lineColors = [SkColor4f.FromColor(0x30565656), SkColor4f.FromColor(0xFF565656)];
        using var p = new SkPaint();
        p.AntiAlias = true;

        canvas.Clear(background);
        canvas.Scale(0.363f, 0.363f);

        p.Color = rgb[1];
        canvas.DrawRect(SkRect.MakeLTRB(326.0f, 82.25f, 343.9f, 249.2f), p);
        p.Color = rgb[0];
        canvas.DrawRect(SkRect.MakeLTRB(310.2f, 82.25f, 327.0f, 249.2f), p);
        p.Color = rgb[2];
        canvas.DrawRect(SkRect.MakeLTRB(342.9f, 82.25f, 358.87f, 249.2f), p);

        p.Color = lettering;
        canvas.DrawCircle(335.355f, 45.965f, 29.25f, p);

        using var s = SkParsePath.FromSVGString("M34.63 100.63C44.38 88.57 59.87 82.86 74.88 81.2" +
            "C97.4 78.5 120.27 83.25 140.87 92.37L127.12 127.14C113.55 121.16 99.04 115.9 83.98 116.56" +
            "C78.86 116.75 72.88 118.54 70.71 123.69C68.62 128.43 71.52 133.68 75.58 136.27" +
            "C91.49 146.66 110.67 151.38 125.46 163.6C132.35 169.11 137.33 176.9 139.36 185.49" +
            "C142.55 199.14 140.94 214.31 133.13 226.17C126.23 236.96 114.82 244.16 102.75 247.89" +
            "C87.95 252.51 72.16 252.21 56.88 250.78C45.54 249.72 34.64 246.05 24.32 241.36" +
            "L24.25 201.1C38.23 208.15 53.37 213.15 68.98 214.75C75.42 215.25 82.17 215.63 88.31 213.27" +
            "C92.84 211.53 96.4 206.93 95.86 201.93C95.64 196.77 91.1 193.38 87.03 190.99" +
            "C71.96 182.67 54.94 177.66 41.5 166.57C33.19 159.73 27.51 149.8 26.1 139.11" +
            "C24.09 125.88 25.91 111.25 34.63 100.63") ?? new SkPath();
        canvas.DrawPath(s, p);

        using var k = SkParsePath.FromSVGString("M160.82 82.85L206.05 82.85L206.05 155.15L254.83 82.84" +
            "L304.01 82.85L251.52 157.27L303.09 249.42L252.28 249.4L219.18 185.75L206.23 193.45" +
            "L206.05 249.42L160.82 249.42L160.82 82.85") ?? new SkPath();
        canvas.DrawPath(k, p);

        using var a = SkParsePath.FromSVGString("M426.45 218.16L480.705 218.16L489.31 249.4L538.54 249.42" +
            "L483.56 82.18L423.43 82.17L369.13 249.42L418.5 249.47L453.75 109.83L471.77 181.28" +
            "L430.5 181.28") ?? new SkPath();
        canvas.DrawPath(a, p);

        using var triangle = SkParsePath.FromSVGString(
            "M362.64 257.32L335.292 293.392L307.8 257.48L362.64 257.32") ?? new SkPath();
        canvas.DrawPath(triangle, p);

        using var shader = SkShaders.LinearGradient(SkPoint.Make(160, 290), SkPoint.Make(341, 290), lineColors, [], SkTileMode.Clamp);
        p.Shader = shader;
        var rrect = SkRRect.Create();
        rrect.SetRectXY(SkRect.MakeLTRB(138, 291, 341, 300), 25.0f, 5.0f);
        canvas.DrawRRect(rrect, p);
    }

    [Fiddle(256, 256)]
    static void draw_vertices(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.AntiAlias = true;

        ReadOnlySpan<SkPoint> pts = [SkPoint.Make(64, 32), SkPoint.Make(0, 224), SkPoint.Make(128, 224)];
        ReadOnlySpan<SkColor> colors = [SkColors.Red, SkColors.Blue, SkColors.Green];
        using (var vertices = SkVertices.MakeCopy(SkVertices.VertexMode.Triangles, pts, [], colors))
            canvas.DrawVertices(vertices, SkBlendMode.Dst, p);

        canvas.Translate(120, 0);

        using var shader = Fiddle.Image.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, default);
        p.Shader = shader;
        ReadOnlySpan<SkPoint> texs = [SkPoint.Make(0, 0), SkPoint.Make(0, 128), SkPoint.Make(64, 256)];
        using (var vertices = SkVertices.MakeCopy(SkVertices.VertexMode.Triangles, pts, texs, []))
            canvas.DrawVertices(vertices, SkBlendMode.Dst, p);
    }

    [Fiddle(486, 256)]
    static void flag_us_1792(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        canvas.Clear(SkColors.ColorSetARGB(0xFF, 0xFF, 0xFF, 0xFF));
        canvas.Scale(256.0f / 3900, 256.0f / 3900);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0xB2, 0x22, 0x34);
        for (var s = 0; s < 13; s += 2)
            canvas.DrawIRect(SkIRect.MakeLTRB(0, s * 300, 7410, (s + 1) * 300), paint);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0x3C, 0x3B, 0x6E);
        canvas.DrawIRect(SkIRect.MakeLTRB(0, 0, 2964, 2100), paint);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0xFF, 0xFF, 0xFF);
        paint.AntiAlias = true;
        using var star = SkParsePath.FromSVGString("M 0 -150 L 88 121 L -143 -46 L 143 -46 L -88 121 Z")
            ?? new SkPath();
        for (var i = 0; i < 13; ++i)
        {
            var matrix = SkMatrix.Translate(1482, 1050);
            matrix.PreRotate((float)(360.0 / 13 * i));
            matrix.PreTranslate(0, -785);
            using var autoCanvasRestore = new SkAutoCanvasRestore(canvas, true);
            canvas.Concat(matrix);
            canvas.DrawPath(star, paint);
        }
    }

    [Fiddle(486, 256)]
    static void flag_us_1960(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        canvas.Clear(SkColors.ColorSetARGB(0xFF, 0xFF, 0xFF, 0xFF));
        canvas.Scale(256.0f / 3900, 256.0f / 3900);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0xB2, 0x22, 0x34);
        for (var s = 0; s < 13; s += 2)
            canvas.DrawIRect(SkIRect.MakeLTRB(0, s * 300, 7410, (s + 1) * 300), paint);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0x3C, 0x3B, 0x6E);
        canvas.DrawIRect(SkIRect.MakeLTRB(0, 0, 2964, 2100), paint);
        paint.Color = SkColors.ColorSetARGB(0xFF, 0xFF, 0xFF, 0xFF);
        paint.AntiAlias = true;
        using var star = SkParsePath.FromSVGString(
            "M 0 -120 L 70.5342 97.0819 L -114.127 -37.082 L 114.127 -37.0821 L -70.5342 " +
            "97.0819 Z") ?? new SkPath();
        for (var x = 1; x < 12; ++x)
        {
            for (var y = 1; y < 10; ++y)
            {
                if ((x + y) % 2 == 0)
                {
                    using var autoCanvasRestore = new SkAutoCanvasRestore(canvas, true);
                    canvas.Translate(x * 247, y * 210);
                    canvas.DrawPath(star, paint);
                }
            }
        }
    }

    [Fiddle(256, 256)]
    static void not_path_gradient(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var effect = SkDiscretePathEffect.Make(10.0f, 4.0f);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 10;
        ReadOnlySpan<SkColor4f> colors = [SkColor.FromRgb(0xEA, 0xD2, 0xAC).ToColor4f(), SkColor.FromRgb(0x42, 0x81, 0xA4).ToColor4f()];
        using var gradient = SkShaders.LinearGradient(SkPoint.Make(0.0f, 0.0f), SkPoint.Make(256.0f, 256.0f), colors, default, SkTileMode.Clamp);
        paint.Shader = gradient;
        paint.AntiAlias = true;
        canvas.Clear(SkColors.White);
        using var path = ShaderStar();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void sweep_gradient_talk_2(SkCanvas canvas)
    {
        const float s = 1.0f / 6;
        var blue = new SkColor4f { R = 0, G = 0, B = 1, A = 1 };
        var green = new SkColor4f { R = 0, G = 1, B = 0, A = 1 };
        var red = new SkColor4f { R = 1, G = 0, B = 0, A = 1 };
        ReadOnlySpan<SkColor4f> colors = [blue, blue, green, green, red, red, blue, blue];
        ReadOnlySpan<float> pos = [0, s, s, 3 * s, 3 * s, 5 * s, 5 * s, 1];
        float cx = 128, cy = 128;
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(SkPoint.Make(cx, cy), colors, pos, SkTileMode.Clamp);
        paint.Shader = shader;
        paint.AntiAlias = true;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void sweep_gradient_talk_lots(SkCanvas canvas)
    {
        var rng = new Random(1);
        SkColor RandOpaqueColor() => (uint)rng.Next(0, 0x1000000) | 0xFF000000;
        var colors = new SkColor4f[100];
        for (var i = 0; i < colors.Length; i++)
            colors[i] = RandOpaqueColor().ToColor4f();
        float cx = 128, cy = 128;
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(SkPoint.Make(cx, cy), colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void no_gpu_blur(SkCanvas canvas)
    {
        using var alpha = new SkBitmap();
        using var bitmap = new SkBitmap();
        bitmap.AllocN32Pixels(100, 100);
        using var offscreen = new SkCanvas(bitmap);
        offscreen.Clear(0);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.Color = SkColors.Blue;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 20;
        offscreen.DrawCircle(50, 50, 39, paint);
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Outer, 3);
        paint.MaskFilter = blur;
        var offset = new SkIPoint();
        bitmap.ExtractAlpha(alpha, paint, ref offset);
        paint.Color = SkColors.Red;
        var sampling = new SkSamplingOptions();
        using (var image = bitmap.AsImage()) canvas.DrawImage(image, 0, -offset.Y, sampling, paint);
        using (var image = alpha.AsImage()) canvas.DrawImage(image, 100 + offset.X, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void OverdrawColorFilter_grid(SkCanvas canvas)
    {
        static SkColorFilter? ColorFilter()
        {
            ReadOnlySpan<SkColor> colors = [0x80FF0000, 0x8000FF00, 0x800000FF, 0x80FFFF00, 0x8000FFFF, 0x80FF00FF];
            return SkOverdrawColorFilter.MakeWithSkColors(colors);
        }

        const int WIDTH = 80;

        static SkBitmap MakeBitmap(byte alpha)
        {
            var info = SkImageInfo.MakeA8(WIDTH, WIDTH);
            var bitmap = new SkBitmap();
            bitmap.AllocPixels(info);
            bitmap.EraseARGB(alpha, 0, 0, 0);
            return bitmap;
        }

        var sampling = new SkSamplingOptions();
        using var paint = new SkPaint();
        using var filter = ColorFilter();
        paint.ColorFilter = filter;
        for (var row = 0; row < 3; row++)
        {
            for (var col = 0; col < 3; col++)
            {
                using var bitmap = MakeBitmap((byte)(row * 3 + col));
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, col * WIDTH, row * WIDTH, sampling, paint);
            }
        }
    }

    [Fiddle(400, 400)]
    static void UnpremulBugs(SkCanvas canvas)
    {
        static unsafe void Fill(SkBitmap b, SkColor c, int n)
        {
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                    *(uint*)b.GetAddr(x, y) = c.Value;
            }
        }

        static void DoCell(SkCanvas canvas, float x, float y, SkAlphaType at, SkColor c, int n)
        {
            var info = SkImageInfo.MakeS32(n, n, at);
            using var bmp = new SkBitmap();
            bmp.AllocPixels(info);
            Fill(bmp, c, n);
            using var img = bmp.AsImage()!;
            using var paint = new SkPaint();
            const SkTileMode tile = SkTileMode.Repeat;
            var sampling = new SkSamplingOptions();
            using var shader = img.MakeShader(tile, tile, sampling);
            paint.Shader = shader;
            canvas.DrawRect(SkRect.MakeXYWH(x, y, 50, 50), paint);
        }

        canvas.Clear(SkColors.Black);
        DoCell(canvas, 0, 0, SkAlphaType.Premul, 0x80404040, 2);
        DoCell(canvas, 0, 50, SkAlphaType.Unpremul, 0x80808080, 2);
        DoCell(canvas, 50, 0, SkAlphaType.Premul, 0x80808080, 2);
        DoCell(canvas, 50, 50, SkAlphaType.Unpremul, 0x80FFFFFF, 2);
        DoCell(canvas, 110, 0, SkAlphaType.Premul, 0x80404040, 1);
        DoCell(canvas, 110, 50, SkAlphaType.Unpremul, 0x80808080, 1);
        DoCell(canvas, 160, 0, SkAlphaType.Premul, 0x80808080, 1);
        DoCell(canvas, 160, 50, SkAlphaType.Unpremul, 0x80FFFFFF, 1);
        using var font = Fiddle.Font(12);
        using var paint = new SkPaint();
        paint.Color = SkColors.White;
        canvas.DrawString("Premul", 220, 20, font, paint);
        canvas.DrawString("Unpremul", 220, 70, font, paint);
        canvas.DrawString("Gray", 5, 120, font, paint);
        canvas.DrawString("White", 55, 120, font, paint);
        canvas.DrawString("Gray", 115, 120, font, paint);
        canvas.DrawString("White", 165, 120, font, paint);
        canvas.DrawString("2x2", 40, 150, font, paint);
        canvas.DrawString("1x1", 150, 150, font, paint);
    }

    [Fiddle(256, 256)]
    static unsafe void UnpremulGPU(SkCanvas canvas)
    {
        canvas.Clear(0xffa020a0);
        var premulInfo = SkImageInfo.MakeS32(10, 10, SkAlphaType.Premul);
        using var premulBitmap = new SkBitmap();
        premulBitmap.AllocPixels(premulInfo);
        for (var y = 0; y < 10; y++)
        {
            for (var x = 0; x < 10; x++)
                *(uint*)premulBitmap.GetAddr(x, y) = 0x80808080;
        }
        using var premulImage = premulBitmap.AsImage()!;
        var unpremulInfo = premulInfo.WithAlphaType(SkAlphaType.Unpremul);
        using var unpremulBitmap = new SkBitmap();
        unpremulBitmap.AllocPixels(unpremulInfo);
        for (var y = 0; y < 10; y++)
        {
            for (var x = 0; x < 10; x++)
                *(uint*)unpremulBitmap.GetAddr(x, y) = 0x80FFFFFF;
        }
        using var unpremulImage = unpremulBitmap.AsImage()!;
        using var paint = new SkPaint();
        const SkTileMode tile = SkTileMode.Repeat;
        var sampling = new SkSamplingOptions();
        using (var shader = premulImage.MakeShader(tile, tile, sampling))
        {
            paint.Shader = shader;
            canvas.DrawCircle(10.0f, 10.0f, 10.0f, paint);
        }
        using (var shader = unpremulImage.MakeShader(tile, tile, sampling))
        {
            paint.Shader = shader;
            canvas.DrawCircle(10.0f, 35.0f, 10.0f, paint);
        }
    }

    [Fiddle(256, 256)]
    static void sweep_gradient_talk_4(SkCanvas canvas)
    {
        ReadOnlySpan<SkColor4f> colors =
        [
            new SkColor4f { R = 0, G = 0, B = 1, A = 1 }, new SkColor4f { R = 0, G = 1, B = 0, A = 1 },
            new SkColor4f { R = 1, G = 0, B = 0, A = 1 }, new SkColor4f { R = 0, G = 0, B = 1, A = 1 },
        ];
        float cx = 128, cy = 128;
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(SkPoint.Make(cx, cy), colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        paint.AntiAlias = true;
        canvas.DrawPaint(paint);
    }

    [Fiddle(512, 256)]
    static void pong2(SkCanvas canvas)
    {
        const double frame = 0.5;
        const double duration = 10;
        var bX = PingPong(frame * duration, 2.5f, 0.0f, 0, 1) * 472 + 20;
        var bY = PingPong(frame * duration, 2.0f, 0.4f, 0, 1) * 200 + 28;
        using var p = new SkPaint();
        p.Color = SkColors.White;
        p.AntiAlias = true;
        canvas.Clear(SkColors.Black);
        canvas.DrawRect(SkRect.MakeXYWH(492, bY - 15, 10, 30), p);
        canvas.DrawRect(SkRect.MakeXYWH(10, bY - 15, 10, 30), p);
        canvas.DrawCircle(bX, bY, 5, p);
        ReadOnlySpan<float> intervals = [12, 6];
        p.StrokeWidth = 5;
        using var dash = SkDashPathEffect.Make(intervals, 0);
        p.PathEffect = dash;
        canvas.DrawLine(SkPoint.Make(256, 0), SkPoint.Make(256, 256), p);
    }

    [Fiddle(256, 256)]
    static void text_rendering(SkCanvas canvas)
    {
        var typeface = Fiddle.Typeface;
        using var font1 = new SkFont(typeface, 64.0f, 1.0f, 0.0f);
        using var font2 = new SkFont(typeface, 64.0f, 1.5f, 0.0f);
        font1.SetEdging(SkFont.Edging.AntiAlias);
        font2.SetEdging(SkFont.Edging.AntiAlias);
        using var blob1 = SkTextBlob.MakeFromString("Skia", font1);
        using var blob2 = SkTextBlob.MakeFromString("Skia", font2);
        using SkPaint paint1 = new(), paint2 = new(), paint3 = new();
        paint1.AntiAlias = true;
        paint1.Color = SkColor.FromArgb(0xFF, 0x42, 0x85, 0xF4);
        paint2.AntiAlias = true;
        paint2.Color = SkColor.FromArgb(0xFF, 0xDB, 0x44, 0x37);
        paint2.SetStyle(SkPaint.Style.Stroke);
        paint2.StrokeWidth = 3.0f;
        paint3.AntiAlias = true;
        paint3.Color = SkColor.FromArgb(0xFF, 0x0F, 0x9D, 0x58);
        canvas.Clear(SkColors.White);
        canvas.DrawTextBlob(blob1, 20.0f, 64.0f, paint1);
        canvas.DrawTextBlob(blob1, 20.0f, 144.0f, paint2);
        canvas.DrawTextBlob(blob2, 20.0f, 224.0f, paint3);
    }

    [Fiddle(256, 256)]
    static void skbug_237_drawImageRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 20.0f, false);
        paint.MaskFilter = blur;
        canvas.Clear(0xFF88FF88);
        var sampling = new SkSamplingOptions();
        canvas.DrawImageRect(Fiddle.Image, SkRect.MakeLTRB(16, 16, 48, 48), SkRect.MakeLTRB(64, 64, 192, 192), sampling,
            paint, SkCanvas.SrcRectConstraint.Fast);
    }

    [Fiddle(256, 256)]
    static void skbug_237_drawImage_with_blur(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, 5.0f, false);
        paint.MaskFilter = blur;
        canvas.Clear(0xFF88FF88);
        canvas.Scale(4, 4);
        using var subset = Fiddle.Image.MakeSubset(null, SkIRect.MakeLTRB(16, 16, 48, 48), new SkImage.RequiredProperties());
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(subset, 16, 16, sampling, paint);
    }

    [Fiddle(128, 64)]
    static void text_shadow(SkCanvas canvas)
    {
        const float sigma = 1.65f;
        const float xDrop = 2.0f;
        const float yDrop = 2.0f;
        const float x = 8.0f;
        const float y = 52.0f;
        const float textSize = 48.0f;
        const byte blurAlpha = 127;
        using var font = Fiddle.Font(textSize);
        using var blob = SkTextBlob.MakeFromString("Skia", font);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        using var blur = paint.Clone();
        blur.Alpha = (byte)(blurAlpha);
        using var maskFilter = SkMaskFilter.MakeBlur(SkBlurStyle.Normal, sigma, false);
        blur.MaskFilter = maskFilter;
        canvas.DrawColor(SkColors.White);
        canvas.DrawTextBlob(blob, x + xDrop, y + yDrop, blur);
        canvas.DrawTextBlob(blob, x, y, paint);
    }

    [Fiddle(256, 256)]
    static void sweep_gradient_talk_1(SkCanvas canvas)
    {
        ReadOnlySpan<SkColor4f> colors =
        [
            new SkColor4f { R = 0, G = 0, B = 1, A = 1 }, new SkColor4f { R = 0, G = 1, B = 0, A = 1 },
            new SkColor4f { R = 1, G = 0, B = 0, A = 1 }, new SkColor4f { R = 0, G = 0, B = 1, A = 1 },
        ];
        float cx = 128, cy = 128;
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(SkPoint.Make(cx, cy), colors, default, SkTileMode.Clamp);
        paint.Shader = shader;
        paint.AntiAlias = true;
        canvas.DrawPaint(paint);
    }

    const string F16Png = """
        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
        gg==
        """;

    static readonly double[][] s_wedges =
    [
        [209, 62, 208.99999999999997, 15, 4.71238898038469, 4.864188625411087, 214.8974757323885, 62.4484788888183, 4.864188625411087, 4.71238898038469, 66, 165, 245],
        [214.8974757323885, 62.4484788888183, 222.00469007654902, 15.988953447137789, 4.864188625411087, 5.939986109728601, 245.72563512075425, 87.87644388981317, 5.939986109728601, 4.864188625411087, 239, 83, 80],
        [245.72563512075425, 87.87644388981317, 289.9847338560222, 72.06087626984443, 5.939986109728601, 0.6071985801055906, 241.02873602896423, 123.25219244000306, 0.6071985801055906, 5.939986109728601, 255, 202, 40],
        [241.02873602896423, 123.25219244000306, 279.62746919207495, 150.06893717539134, 0.6071985801055906, 1.2143971602111803, 222.6071759801575, 137.54921013982414, 1.2143971602111803, 0.6071985801055906, 102, 187, 106],
        [222.6071759801575, 137.54921013982414, 239.00556754598836, 181.59569415448402, 1.2143971602111803, 1.5905962804939922, 208.2278522599403, 139.99235550550287, 1.5905962804939922, 1.2143971602111803, 171, 71, 188],
        [208.2278522599403, 139.99235550550287, 207.29731523986837, 186.98314290957046, 1.5905962804939922, 1.8479956785822313, 198.32714338718876, 138.51120008373994, 1.8479956785822313, 1.5905962804939922, 38, 198, 218],
        [198.32714338718876, 138.51120008373994, 185.46498285380088, 183.71700531286245, 1.8479956785822313, 2.0657951692722794, 190.473805325209, 135.3188011281243, 2.0657951692722794, 1.8479956785822313, 255, 110, 64],
        [190.47380532520896, 135.31880112812428, 168.1473655889223, 176.6773563338125, 2.065795169272281, 2.296794629095059, 183.10858870915067, 130.16564453887622, 2.296794629095059, 2.065795169272281, 212, 225, 87],
        [183.10858870915067, 130.16564453887622, 151.90611869197326, 165.31398539341933, 2.296794629095059, 2.461794243254186, 178.66972101612106, 125.51681416416235, 2.461794243254186, 2.296794629095059, 189, 189, 189],
        [178.66972101612106, 125.51681416416235, 142.1178463432413, 155.06271841328106, 2.461794243254186, 2.5937939345814893, 175.7067515538738, 121.31156340374902, 2.5937939345814893, 2.461794243254186, 92, 107, 192],
        [175.70675155387386, 121.31156340374908, 135.58411881110644, 145.78960135185693, 2.5937939345814875, 2.719193641342425, 173.4277844354395, 116.98804177591612, 2.719193641342425, 2.5937939345814875, 79, 195, 247],
        [173.4277844354395, 116.98804177591612, 130.55870413968708, 136.25568186484068, 2.719193641342425, 2.831393378970633, 171.86136233918353, 112.90468784549111, 2.831393378970633, 2.719193641342425, 255, 167, 38],
        [171.86136233918353, 112.90468784549111, 127.104542594097, 127.25136294133937, 2.831393378970633, 2.9435931165988407, 170.76198015985182, 108.67162555814826, 2.9435931165988407, 2.831393378970633, 66, 165, 245],
        [170.76198015985182, 108.67162555814826, 124.68026394223733, 117.91691789745515, 2.9435931165988407, 2.99639299312976, 170.41039556773984, 106.64290968930811, 2.99639299312976, 2.9435931165988407, 239, 83, 80],
        [170.41039556773984, 106.64290968930811, 123.90497484168273, 113.44333931488454, 2.99639299312976, 3.095392761625238, 170.04161398270747, 102.80115488718383, 3.095392761625238, 2.99639299312976, 255, 202, 40],
        [170.04161398270747, 102.80115488718383, 123.09176416699597, 104.97177744353357, 3.095392761625238, 3.194392530120716, 170.05434999746018, 98.9417614619119, 3.194392530120716, 3.095392761625238, 102, 187, 106],
        [170.05434999746018, 98.94176146191197, 123.1198487123481, 96.46132014678024, 3.194392530120714, 3.2735923449170947, 170.33927335887392, 95.86694870665369, 3.2735923449170947, 3.194392530120714, 171, 71, 188],
        [170.33927335887392, 95.86694870665369, 123.74814125290146, 89.68096381467222, 3.2735923449170947, 3.352792159713477, 170.86657367205342, 92.82431675692668, 3.352792159713477, 3.2735923449170947, 38, 198, 218],
        [170.86657367205342, 92.82431675692668, 124.9109060460665, 82.97157028450496, 3.352792159713477, 3.412192020810762, 171.41917672588357, 90.57494738432324, 3.412192020810762, 3.352792159713477, 255, 110, 64],
        [171.41917672588357, 90.57494738432324, 126.12946662630736, 78.0114224372256, 3.412192020810762, 3.471591881908047, 172.1043388501384, 88.36235036430459, 3.471591881908047, 3.412192020810762, 212, 225, 87],
        [172.1043388501384, 88.36235036430453, 127.64033695158726, 73.13236234179972, 3.471591881908049, 3.5375917275716997, 173.01814557458636, 85.9565246000686, 3.5375917275716997, 3.471591881908049, 189, 189, 189],
        [173.01814557458636, 85.9565246000686, 129.65539793370326, 67.82720809245897, 3.5375917275716997, 3.5441917121380655, 173.11821523751334, 85.71937428445484, 3.5441917121380655, 3.5375917275716997, 92, 107, 192],
        [173.11821523751334, 85.71937428445484, 129.8760643699012, 67.30426124264403, 3.5441917121380655, 3.5969915886689847, 173.97466004891183, 83.84699556023183, 3.5969915886689847, 3.5441917121380655, 79, 195, 247],
        [173.97466004891183, 83.84699556023183, 131.7646349796517, 63.17542610717788, 3.5969915886689847, 3.6497914651999075, 174.9287267647916, 82.02242533589258, 3.6497914651999075, 3.5969915886689847, 255, 167, 38],
        [174.9287267647916, 82.02242533589258, 133.86847440441224, 59.15201484325031, 3.6497914651999075, 3.689391372598097, 175.7067515538738, 80.688436596251, 3.689391372598097, 3.6497914651999075, 66, 165, 245],
        [175.70675155387386, 80.68843659625094, 135.5841188111064, 56.210398648143084, 3.6893913725980987, 3.728991279996288, 176.53697841699477, 79.38629532677618, 3.728991279996288, 3.6893913725980987, 239, 83, 80],
        [176.53697841699477, 79.38629532677618, 137.41487548362952, 53.33901020776284, 3.728991279996288, 3.7619912028281135, 177.26777398454274, 78.32698008416307, 3.7619912028281135, 3.728991279996288, 255, 202, 40],
        [177.26777398454274, 78.32698008416307, 139.0263734018122, 51.003084288154476, 3.7619912028281135, 3.788391141093573, 177.87732813607064, 77.49724918120904, 3.788391141093573, 3.7619912028281135, 102, 187, 106],
        [177.87732813607064, 77.49724918120904, 140.37051845389936, 49.17342127138402, 3.788391141093573, 3.8147910793590345, 178.50857218374682, 76.68389772750939, 3.8147910793590345, 3.788391141093573, 171, 71, 188],
        [178.50857218374682, 76.68389772750939, 141.7624925077494, 47.379877040148926, 3.8147910793590345, 3.83459103305813, 178.99597513166773, 76.0849745795735, 3.83459103305813, 3.8147910793590345, 38, 198, 218],
        [178.99597513166773, 76.0849745795735, 142.83727849547242, 46.05917471393132, 3.83459103305813, 3.8543909867572257, 179.49514041820387, 75.49581875341823, 3.8543909867572257, 3.83459103305813, 255, 110, 64],
        [179.49514041820387, 75.49581875341823, 143.93800194783418, 44.76001058446072, 3.8543909867572257, 3.8741909404563213, 180.0058723579047, 74.91666121306773, 3.8741909404563213, 3.8543909867572257, 212, 225, 87],
        [180.00587235790465, 74.91666121306778, 145.0642313533282, 43.482893957021275, 3.8741909404563195, 3.893990894155415, 180.52797073089823, 74.34772900296463, 3.893990894155415, 3.8741909404563195, 189, 189, 189],
        [180.52797073089823, 74.34772900296463, 146.21552520146793, 42.22832549371687, 3.893990894155415, 3.9137908478545107, 181.06123086138257, 73.78924515896263, 3.9137908478545107, 3.893990894155415, 92, 107, 192],
        [181.06123086138257, 73.78924515896263, 147.39143215586927, 40.996797017199654, 3.9137908478545107, 3.9335908015536063, 181.60544369786365, 73.24142862089114, 3.9335908015536063, 3.9137908478545107, 79, 195, 247],
        [181.60544369786365, 73.24142862089114, 148.59149123118652, 39.78879131786252, 3.9335908015536063, 3.953390755252702, 182.16039589510896, 72.70449414672505, 3.953390755252702, 3.9335908015536063, 255, 167, 38],
        [182.16039589510896, 72.70449414672505, 149.81523197383004, 38.604781964573206, 3.953390755252702, 3.9731907089517975, 182.72586989778426, 72.1786522283943, 3.9731907089517975, 3.953390755252702, 66, 165, 245],
        [182.72586989778426, 72.1786522283943, 151.0621746463961, 37.44523311902331, 3.9731907089517975, 3.9863906780845255, 183.1085887091506, 71.83435546112383, 3.9863906780845255, 3.9731907089517975, 239, 83, 80],
        [183.10858870915067, 71.83435546112379, 151.90611869197326, 36.68601460658067, 3.9863906780845273, 3.999590647217257, 183.49581875341823, 71.49514041820387, 3.999590647217257, 3.9863906780845273, 255, 202, 40],
        [183.49581875341823, 71.49514041820387, 152.7600105844607, 35.938001947834195, 3.999590647217257, 4.012790616349987, 183.88749256091927, 71.161066203329, 4.012790616349987, 3.999590647217257, 102, 187, 106],
        [183.8874925609193, 71.16106620332897, 153.6237015445913, 35.20132547400746, 4.012790616349989, 4.025990585482717, 184.28354188771962, 70.83219102447296, 4.025990585482717, 4.012790616349989, 171, 71, 188],
        [184.28354188771968, 70.83219102447292, 154.49704108574082, 34.47611354114541, 4.0259905854827185, 4.039190554615448, 184.6838977275094, 70.50857218374685, 4.039190554615448, 4.0259905854827185, 38, 198, 218],
        [184.6838977275094, 70.50857218374685, 155.3798770401489, 33.76249250774944, 4.039190554615448, 4.052390523748178, 185.08849032362605, 70.19026606741508, 4.052390523748178, 4.039190554615448, 255, 110, 64],
        [185.0884903236261, 70.19026606741504, 156.2720555854319, 33.06058671276138, 4.05239052374818, 4.065590492880908, 185.49724918120899, 69.87732813607067, 4.065590492880908, 4.05239052374818, 212, 225, 87],
        [185.49724918120899, 69.87732813607067, 157.1734212713839, 32.37051845389945, 4.065590492880908, 4.0787904620136395, 185.91010307948213, 69.56981291497203, 4.0787904620136395, 4.065590492880908, 189, 189, 189],
        [185.91010307948213, 69.56981291497203, 158.08381704706312, 31.692407966348583, 4.0787904620136395, 4.091990431146369, 186.32698008416307, 69.26777398454276, 4.091990431146369, 4.0787904620136395, 92, 107, 192],
        [186.32698008416307, 69.26777398454276, 159.00308428815444, 31.026373401812222, 4.091990431146369, 4.105190400279099, 186.74780755999694, 68.97126397103578, 4.105190400279099, 4.091990431146369, 79, 195, 247],
        [186.74780755999694, 68.97126397103578, 159.93106282460863, 30.37253080792506, 4.105190400279099, 4.118390369411829, 187.17251218341195, 68.68033453736409, 4.118390369411829, 4.105190400279099, 255, 167, 38],
        [187.172512183412, 68.68033453736405, 160.86759096854956, 29.730994108033556, 4.118390369411831, 4.131590338544559, 187.60101995529507, 68.3950363740991, 4.131590338544559, 4.118390369411831, 66, 165, 245],
        [187.60101995529507, 68.3950363740991, 161.81250554244556, 29.101875081346734, 4.131590338544559, 4.14479030767729, 188.0332562138855, 68.11541919063848, 4.14479030767729, 4.131590338544559, 239, 83, 80],
        [188.0332562138855, 68.11541919063848, 162.76564190754235, 28.4852833434592, 4.14479030767729, 4.151390292243654, 188.25074901590185, 67.97775623009694, 4.151390292243654, 4.14479030767729, 255, 202, 40],
        [188.25074901590185, 67.97775623009694, 163.24524141968098, 28.181718866367618, 4.151390292243654, 4.15799027681002, 188.4691456477831, 67.84153170654506, 4.15799027681002, 4.151390292243654, 102, 187, 106],
        [188.4691456477831, 67.84153170654506, 163.72683399254737, 27.88132632725319, 4.15799027681002, 4.164590261376386, 188.688436596251, 67.70675155387381, 4.164590261376386, 4.15799027681002, 171, 71, 188],
        [188.688436596251, 67.70675155387381, 164.21039864814318, 27.584118811106364, 4.164590261376386, 4.17119024594275, 188.90861230907103, 67.57342164305794, 4.17119024594275, 4.164590261376386, 38, 198, 218],
        [188.90861230907103, 67.57342164305794, 164.6959143225669, 27.290109264179037, 4.17119024594275, 4.177790230509116, 189.129663195469, 67.44154778190001, 4.177790230509116, 4.17119024594275, 255, 110, 64],
        [189.129663195469, 67.44154778190001, 165.1833598669316, 26.999310493420538, 4.177790230509116, 4.1843902150754815, 189.35157962654816, 67.31113571477775, 4.1843902150754815, 4.177790230509116, 212, 225, 87],
        [189.35157962654816, 67.31113571477775, 165.6727140482857, 26.711735165920174, 4.1843902150754815, 4.1909901996418455, 189.57435193570907, 67.18219112239366, 4.1909901996418455, 4.1843902150754815, 189, 189, 189],
        [189.57435193570907, 67.18219112239366, 166.16395555053796, 26.427395808355243, 4.1909901996418455, 4.1975901842082095, 189.7979704190706, 67.05471962152747, 4.1975901842082095, 4.1909901996418455, 92, 107, 192],
        [189.7979704190706, 67.05471962152747, 166.65706297538645, 26.146304806445187, 4.1975901842082095, 4.204190168774575, 190.02242533589256, 66.9287267647916, 4.204190168774575, 4.1975901842082095, 79, 195, 247],
        [190.02242533589262, 66.92872676479158, 167.1520148432504, 25.868474404412183, 4.204190168774577, 4.210790153340941, 190.247706909, 66.80421804038936, 4.210790153340941, 4.204190168774577, 255, 167, 38],
        [190.247706909, 66.80421804038936, 167.64878959420508, 25.593916704448333, 4.210790153340941, 4.217390137907305, 190.47380532520896, 66.68119887187574, 4.217390137907305, 4.210790153340941, 66, 165, 245],
        [190.47380532520896, 66.68119887187574, 168.1473655889223, 25.322643666187517, 4.217390137907305, 4.223990122473671, 190.7007107357544, 66.55967461792113, 4.223990122473671, 4.217390137907305, 239, 83, 80],
        [190.70071073575446, 66.5596746179211, 168.6477211096124, 25.054667106185008, 4.223990122473673, 4.230590107040037, 190.9284132567187, 66.43965057207814, 4.230590107040037, 4.223990122473673, 255, 202, 40],
        [190.9284132567187, 66.43965057207814, 169.14983436096944, 24.789998697403064, 4.230590107040037, 4.237190091606401, 191.15690296946235, 66.32113196255075, 4.237190091606401, 4.230590107040037, 102, 187, 106],
        [191.15690296946235, 66.32113196255075, 169.65368347112212, 24.528649968701657, 4.237190091606401, 4.2437900761727665, 191.3861699210563, 66.2041239519667, 4.2437900761727665, 4.237190091606401, 171, 71, 188],
        [191.38616992105636, 66.20412395196666, 170.15924649258585, 24.27063230433673, 4.243790076172768, 4.250390060739132, 191.616204124715, 66.08863163715256, 4.250390060739132, 4.243790076172768, 38, 198, 218],
        [191.616204124715, 66.08863163715256, 170.66650140321772, 24.01595694346463, 4.250390060739132, 4.256990045305496, 191.84699556023176, 65.97466004891186, 4.256990045305496, 4.250390060739132, 255, 110, 64],
        [191.84699556023176, 65.97466004891186, 171.1754261071777, 23.764634979651802, 4.256990045305496, 4.263590029871862, 192.07853417441524, 65.86221415180566, 4.263590029871862, 4.256990045305496, 212, 225, 87],
        [192.07853417441524, 65.86221415180566, 171.68599843588999, 23.516677360391967, 4.263590029871862, 4.270190014438228, 192.31080988152712, 65.75129884393658, 4.270190014438228, 4.263590029871862, 189, 189, 189],
        [192.31080988152712, 65.75129884393658, 172.1981961490085, 23.272094886629375, 4.270190014438228, 4.276789999004592, 192.54381256372162, 65.64191895673532, 4.276789999004592, 4.270190014438228, 92, 107, 192],
        [192.54381256372162, 65.64191895673532, 172.7119969353861, 23.03089821228815, 4.276789999004592, 4.283389983570958, 192.7775320714863, 65.53407925475014, 4.283389983570958, 4.276789999004592, 79, 195, 247],
        [192.7775320714863, 65.53407925475014, 173.2273784140467, 22.793097843808, 4.283389983570958, 4.2899899681373235, 193.01195822408394, 65.42778443543946, 4.2899899681373235, 4.283389983570958, 255, 167, 38],
        [193.01195822408394, 65.42778443543946, 173.74431813515946, 22.558704139687023, 4.2899899681373235, 4.2965899527036875, 193.24708080999608, 65.3230391289672, 4.2965899527036875, 4.2899899681373235, 66, 165, 245],
        [193.24708080999608, 65.3230391289672, 174.262793581017, 22.327727310030212, 4.2965899527036875, 4.3031899372700515, 193.48288958736805, 65.21984789800092, 4.3031899372700515, 4.2965899527036875, 239, 83, 80],
        [193.48288958736805, 65.21984789800092, 174.7827821670167, 22.1001774161046, 4.3031899372700515, 4.309789921836417, 193.71937428445483, 65.11821523751334, 4.309789921836417, 4.3031899372700515, 255, 202, 40],
        [193.7193742844549, 65.11821523751331, 175.30426124264415, 21.876064369901144, 4.309789921836419, 4.316389906402783, 193.95652460006858, 65.01814557458637, 4.316389906402783, 4.309789921836419, 102, 187, 106],
        [193.95652460006858, 65.01814557458637, 175.82720809245893, 21.65539793370327, 4.316389906402783, 4.322989890969147, 194.1943302040273, 64.91964326821835, 4.322989890969147, 4.316389906402783, 171, 71, 188],
        [194.1943302040273, 64.91964326821835, 176.35159993708584, 21.438187719660974, 4.322989890969147, 4.329589875535513, 194.43278073760504, 64.82271260913404, 4.329589875535513, 4.322989890969147, 38, 198, 218],
        [194.43278073760504, 64.82271260913404, 176.87741393420595, 21.224443189372508, 4.329589875535513, 4.336189860101879, 194.67186581398275, 64.72735781959793, 4.336189860101879, 4.329589875535513, 255, 110, 64],
        [194.67186581398275, 64.72735781959793, 177.4046271795517, 21.01417365347234, 4.336189860101879, 4.342789844668243, 194.911575018701, 64.63358305323013, 4.342789844668243, 4.336189860101879, 212, 225, 87],
        [194.911575018701, 64.63358305323013, 177.93321670790476, 20.807388271225435, 4.342789844668243, 4.3493898292346085, 195.15189791011366, 64.54139239482552, 4.3493898292346085, 4.342789844668243, 189, 189, 189],
        [195.15189791011366, 64.54139239482552, 178.46315949409683, 20.604096050128078, 4.3493898292346085, 4.355989813800974, 195.39282401984252, 64.45078986017583, 4.355989813800974, 4.3493898292346085, 92, 107, 192],
        [195.39282401984252, 64.45078986017583, 178.9944324540117, 20.40430584551595, 4.355989813800974, 4.362589798367338, 195.6343428532333, 64.36177939589473, 4.362589798367338, 4.355989813800974, 79, 195, 247],
        [195.6343428532333, 64.36177939589473, 179.52701244559137, 20.20802636017811, 4.362589798367338, 4.369189782933702, 195.87644388981312, 64.27436487924578, 4.369189782933702, 4.362589798367338, 255, 167, 38],
        [195.87644388981317, 64.27436487924575, 180.0608762698444, 20.01526614397781, 4.369189782933704, 4.37578976750007, 196.1191165837485, 64.18855011797365, 4.37578976750007, 4.369189782933704, 66, 165, 245],
        [196.1191165837485, 64.18855011797365, 180.59600067185568, 19.826033593480375, 4.37578976750007, 4.382389752066434, 196.36235036430452, 64.10433885013842, 4.382389752066434, 4.37578976750007, 239, 83, 80],
        [196.36235036430452, 64.10433885013842, 181.1323623417997, 19.640336951587273, 4.382389752066434, 4.388989736632798, 196.60613463630577, 64.02173474395235, 4.388989736632798, 4.382389752066434, 255, 202, 40],
        [196.60613463630577, 64.02173474395235, 181.66993791595633, 19.458184307176978, 4.388989736632798, 4.395589721199164, 196.8504587805977, 63.94074139762042, 4.395589721199164, 4.388989736632798, 102, 187, 106],
        [196.8504587805977, 63.94074139762042, 182.20870397772828, 19.279583594752737, 4.395589721199164, 4.4021897057655295, 197.0953121545089, 63.86136233918352, 4.4021897057655295, 4.395589721199164, 171, 71, 188],
        [197.0953121545089, 63.86136233918352, 182.74863705866062, 19.104542594096998, 4.4021897057655295, 4.4087896903318935, 197.34068409231492, 63.783601026364714, 4.4087896903318935, 4.4021897057655295, 38, 198, 218],
        [197.34068409231492, 63.783601026364714, 183.28971363946366, 18.933068929932446, 4.4087896903318935, 4.415389674898259, 197.5865639057031, 63.70746084641862, 4.415389674898259, 4.4087896903318935, 255, 110, 64],
        [197.5865639057031, 63.70746084641862, 183.83191015103756, 18.76517007158978, 4.415389674898259, 4.421989659464625, 197.83294088423762, 63.632945115983944, 4.421989659464625, 4.415389674898259, 212, 225, 87],
        [197.83294088423762, 63.632945115983944, 184.37520297549833, 18.600853332682547, 4.421989659464625, 4.428589644030989, 198.07980429582642, 63.56005708093896, 4.428589644030989, 4.421989659464625, 189, 189, 189],
        [198.07980429582642, 63.56005708093896, 184.91956844720698, 18.440125870788478, 4.428589644030989, 4.435189628597355, 198.32714338718876, 63.48879991626006, 4.435189628597355, 4.428589644030989, 92, 107, 192],
        [198.32714338718876, 63.48879991626006, 185.46498285380085, 18.28299468713756, 4.435189628597355, 4.441789613163721, 198.57494738432322, 63.419176725883574, 4.441789613163721, 4.435189628597355, 79, 195, 247],
        [198.57494738432322, 63.419176725883574, 186.01142243722558, 18.129466626307362, 4.441789613163721, 4.448389597730085, 198.8232054929773, 63.3511905425705, 4.448389597730085, 4.441789613163721, 255, 167, 38],
        [198.8232054929773, 63.3511905425705, 186.5588633947705, 17.97954837592468, 4.448389597730085, 4.461589566862816, 199.3210407694013, 63.220140971512244, 4.461589566862816, 4.448389597730085, 66, 165, 245],
        [199.3210407694013, 63.220140971512244, 187.6566540043208, 17.690567270514165, 4.461589566862816, 4.46818955142918, 199.57059625164655, 63.15708329223899, 4.46818955142918, 4.461589566862816, 239, 83, 80],
        [199.57059625164655, 63.15708329223899, 188.20695583696417, 17.551517003398786, 4.46818955142918, 4.474789535995544, 199.8205624753071, 63.095674036724255, 4.474789535995544, 4.46818955142918, 255, 202, 40],
        [199.82056247530716, 63.09567403672424, 188.75816340708758, 17.416101722007298, 4.474789535995546, 4.481389520561912, 200.0709285519448, 63.03591587993297, 4.481389520561912, 4.474789535995546, 102, 187, 106],
        [200.0709285519448, 63.03591587993297, 189.31025270428856, 17.284327324980396, 4.481389520561912, 4.487989505128276, 200.32168357570373, 62.97781142490888, 4.487989505128276, 4.481389520561912, 171, 71, 188],
        [200.32168357570373, 62.97781142490888, 189.86319967975695, 17.156199552363162, 4.487989505128276, 4.49458948969464, 200.57281662378588, 62.921363202660984, 4.49458948969464, 4.487989505128276, 38, 198, 218],
        [200.57281662378588, 62.921363202660984, 190.41698024732275, 17.031723985355, 4.49458948969464, 4.501189474261006, 200.82431675692666, 62.86657367205342, 4.501189474261006, 4.49458948969464, 255, 110, 64],
        [200.82431675692672, 62.8665736720534, 190.9715702845051, 16.910906046066472, 4.5011894742610075, 4.5077894588273715, 201.07617301987116, 62.8134452196983, 4.5077894588273715, 4.5011894742610075, 212, 225, 87],
        [201.07617301987116, 62.8134452196983, 191.52694563356206, 16.79375099728344, 4.5077894588273715, 4.5143894433937355, 201.32837444185168, 62.76198015985183, 4.5143894433937355, 4.5077894588273715, 189, 189, 189],
        [201.32837444185168, 62.76198015985183, 192.0830821025447, 16.68026394223736, 4.5143894433937355, 4.520989427960101, 201.5809100370656, 62.71218073431335, 4.520989427960101, 4.5143894433937355, 92, 107, 192],
        [201.5809100370656, 62.71218073431335, 192.6399554663498, 16.570449824383275, 4.520989427960101, 4.527589412526467, 201.83376880515377, 62.664049112327824, 4.527589412526467, 4.520989427960101, 79, 195, 247],
        [201.83376880515377, 62.664049112327824, 193.19754146777498, 16.464313427184436, 4.527589412526467, 4.534189397092831, 202.08693973167965, 62.61758739049132, 4.534189397092831, 4.527589412526467, 255, 167, 38],
        [202.08693973167965, 62.61758739049132, 193.75581581857563, 16.36185937390394, 4.534189397092831, 4.540789381659197, 202.34041178860943, 62.5727975926596, 4.540789381659197, 4.534189397092831, 66, 165, 245],
        [202.34041178860943, 62.5727975926596, 194.31475420052337, 16.263092127403226, 4.540789381659197, 4.547389366225563, 202.59417393479197, 62.529681669860054, 4.547389366225563, 4.540789381659197, 239, 83, 80],
        [202.59417393479197, 62.529681669860054, 194.87433226646434, 16.16801598994782, 4.547389366225563, 4.553989350791927, 202.84821511643992, 62.4882415002067, 4.553989350791927, 4.547389366225563, 255, 202, 40],
        [202.84821511643992, 62.4882415002067, 195.43452564138033, 16.076635103019896, 4.553989350791927, 4.560589335358291, 203.10252426761141, 62.44847888881831, 4.560589335358291, 4.553989350791927, 102, 187, 106],
        [203.10252426761141, 62.44847888881831, 195.99530992345078, 15.988953447137803, 4.560589335358291, 4.5671893199246565, 203.3570903106919, 62.41039556773984, 4.5671893199246565, 4.560589335358291, 171, 71, 188],
        [203.35709031069194, 62.41039556773983, 196.5566606851156, 15.904974841682716, 4.567189319924658, 4.573789304491022, 203.6119021568766, 62.373993195867, 4.573789304491022, 4.567189319924658, 38, 198, 218],
        [203.6119021568766, 62.373993195867, 197.1185534741381, 15.824702944732365, 4.573789304491022, 4.580389289057386, 203.8669487066536, 62.33927335887393, 4.580389289057386, 4.573789304491022, 255, 110, 64],
        [203.8669487066536, 62.33927335887393, 197.68096381467205, 15.74814125290149, 4.580389289057386, 4.586989273623752, 204.12221885028765, 62.30623756914416, 4.586989273623752, 4.580389289057386, 212, 225, 87],
        [204.12221885028765, 62.30623756914416, 198.24386720832663, 15.67529310118968, 4.586989273623752, 4.593589258190118, 204.3777014683036, 62.274887265704734, 4.593589258190118, 4.586989273623752, 189, 189, 189],
        [204.3777014683036, 62.274887265704734, 198.80723913523357, 15.606161662836087, 4.593589258190118, 4.600189242756482, 204.63338543197096, 62.245223814163545, 4.600189242756482, 4.593589258190118, 92, 107, 192],
        [204.63338543197096, 62.245223814163545, 199.37105505511542, 15.540749949181148, 4.600189242756482, 4.606789227322848, 204.88925960378893, 62.21724850664979, 4.606789227322848, 4.600189242756482, 79, 195, 247],
        [204.88925960378893, 62.21724850664979, 199.93529040835506, 15.479060809535426, 4.606789227322848, 4.6133892118892135, 205.1453128379711, 62.190962561757736, 4.6133892118892135, 4.606789227322848, 255, 167, 38],
        [205.1453128379711, 62.190962561757736, 200.49992061706448, 15.42109693105553, 4.6133892118892135, 4.6199891964555775, 205.4015339809312, 62.166367124493654, 4.6199891964555775, 4.6133892118892135, 66, 165, 245],
        [205.4015339809312, 62.166367124493654, 201.06492108615595, 15.366860838627034, 4.6199891964555775, 4.626589181021943, 205.65791187176904, 62.14346326622588, 4.626589181021943, 4.6199891964555775, 239, 83, 80],
        [205.65791187176904, 62.14346326622588, 201.6302672044138, 15.316354894754497, 4.626589181021943, 4.633189165588309, 205.91443534275646, 62.12225198463818, 4.633189165588309, 4.626589181021943, 255, 202, 40],
        [205.91443534275646, 62.12225198463818, 202.19593434556555, 15.269581299458551, 4.633189165588309, 4.639789150154673, 206.17109321982377, 62.10273420368633, 4.639789150154673, 4.633189165588309, 102, 187, 106],
        [206.17109321982377, 62.10273420368633, 202.761897869355, 15.226542090180118, 4.639789150154673, 4.646389134721039, 206.4278743230469, 62.084910773557795, 4.646389134721039, 4.639789150154673, 171, 71, 188],
        [206.4278743230469, 62.084910773557795, 203.3281331226162, 15.187239141691535, 4.646389134721039, 4.652989119287405, 206.68476746713378, 62.06878247063473, 4.652989119287405, 4.646389134721039, 38, 198, 218],
        [206.68476746713378, 62.06878247063473, 203.89461544034626, 15.151674166015042, 4.652989119287405, 4.659589103853769, 206.94176146191197, 62.054349997460186, 4.659589103853769, 4.652989119287405, 255, 110, 64],
        [206.94176146191197, 62.054349997460186, 204.46132014678022, 15.119848712348102, 4.659589103853769, 4.666189088420133, 207.19884511281612, 62.041613982707474, 4.666189088420133, 4.659589103853769, 212, 225, 87],
        [207.19884511281617, 62.041613982707474, 205.02822255646643, 15.091764166995972, 4.6661890884201345, 4.6727890729865, 207.45600722137553, 62.03057498115278, 4.6727890729865, 4.6661890884201345, 189, 189, 189],
        [207.45600722137553, 62.03057498115278, 205.5952979753409, 15.067421753311265, 4.6727890729865, 4.679389057552864, 207.71323658570157, 62.02123347365103, 4.679389057552864, 4.6727890729865, 92, 107, 192],
        [207.71323658570157, 62.02123347365103, 206.16252170180348, 15.046822531640728, 4.679389057552864, 4.685989042119228, 207.97052200097633, 62.0135898671149, 4.685989042119228, 4.679389057552864, 79, 195, 247],
        [207.97052200097633, 62.0135898671149, 206.72986902779397, 15.029967399279002, 4.685989042119228, 4.692589026685594, 208.2278522599403, 62.00764449449712, 4.692589026685594, 4.685989042119228, 255, 167, 38],
        [208.2278522599403, 62.00764449449712, 207.29731523986834, 15.016857090429554, 4.692589026685594, 4.69918901125196, 208.4852161533804, 62.003397614775984, 4.69918901125196, 4.692589026685594, 66, 165, 245],
        [208.4852161533804, 62.003397614775984, 207.86483562027476, 15.00749217617269, 4.69918901125196, 4.705788995818324, 208.74260247061855, 62.00084941294403, 4.705788995818324, 4.69918901125196, 239, 83, 80],
        [208.74260247061855, 62.00084941294403, 208.43240544803064, 15.001873064440673, 4.705788995818324, 4.71238898038469, 209, 62, 4.71238898038469, 4.705788995818324, 255, 202, 40],
    ];
}
