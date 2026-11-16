// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace NSkia.Examples;

static class MatrixFiddles
{
    static readonly SkPoint[] s_perspect = [new() { X = 50, Y = 10 }, new() { X = 180, Y = 40 }, new() { X = 236, Y = 176 }, new() { X = 10, Y = 206 }];

    [Fiddle(256, 256)]
    static void Matrix_mapRectScaleTranslate(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var matrix = SkMatrix.Create();
        var rect = new SkRect { Left = 100, Top = 50, Right = 150, Bottom = 180 };
        matrix.SetScale(2, .5f, rect.CenterX, rect.CenterY);
        var rotated = new SkRect();
        matrix.MapRectScaleTranslate(ref rotated, rect);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        canvas.DrawRect(rotated, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_063(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(image.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostScale(1, 0.5f);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_preConcat(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var matrix2 = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix2.SetPolyToPoly(s_perspect, bitmapBounds);
        matrix.PreConcat(matrix2);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 128)]
    static void Matrix_setSinCos(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Gray, AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        var matrix = SkMatrix.Create();
        matrix.SetSinCos(.25f, .85f, rect.CenterX, rect.CenterY);
        canvas.Concat(matrix);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 192)]
    static void Matrix_mapRectToQuad(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var matrix = SkMatrix.Create();
        matrix.SetRotate(60, 128, 128);
        var rect = new SkRect { Left = 50, Top = 50, Right = 150, Bottom = 150 };
        Span<SkPoint> pts = stackalloc SkPoint[4];
        matrix.MapRectToQuad(pts, rect);
        for (var i = 0; i < 4; ++i)
        {
            canvas.DrawCircle(pts[i].X, pts[i].Y, 3, paint);
        }
        canvas.Concat(matrix);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_preRotate_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreRotate(45);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapRect_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var matrix = SkMatrix.Create();
        matrix.SetRotate(45, 128, 128);
        var bounds = new SkRect { Left = 40, Top = 50, Right = 190, Bottom = 200 };
        matrix.MapRect(ref bounds, bounds);
        paint.Color = SkColors.Gray;
        canvas.DrawRect(bounds, paint);
        canvas.Concat(matrix);
        paint.Color = SkColors.Red;
        canvas.DrawRect(new SkRect { Left = 40, Top = 50, Right = 190, Bottom = 200 }, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_postSkew_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostSkew(.5f, 0);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 128)]
    static void Matrix_setRSXform(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Gray, AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        var matrix = SkMatrix.Create();
        matrix.SetRSXform(SkRSXform.Make(.85f, .25f, rect.CenterX, rect.CenterY));
        canvas.Concat(matrix);
        canvas.Translate(-rect.CenterX, -rect.CenterY);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_MakeTrans(SkCanvas canvas)
    {
        var matrix = SkMatrix.Translate(64, 48);
        for (var i = 0; i < 4; ++i)
        {
            canvas.DrawImage(Fiddle.Image, 0, 0);
            canvas.Concat(matrix);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_postRotate_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostRotate(45);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapVectors_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        paint.SetStyle(SkPaint.Style.Stroke);
        var matrix = SkMatrix.Create();
        matrix.SetScale(2, 3);
        Span<SkPoint> radii = [new() { X = 7, Y = 7 }, new() { X = 3, Y = 3 }, new() { X = 2, Y = 2 }, new() { X = 4, Y = 0 }];
        for (var i = 0; i < 4; ++i)
        {
            var rrect = SkRRect.Create();
            rrect.SetRectRadii(new SkRect { Left = 20, Top = 20, Right = 180, Bottom = 70 }, radii);
            canvas.DrawRRect(rrect, paint);
            canvas.Translate(0, 60);
            matrix.MapVectors(radii);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_preRotate(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreRotate(45, image.Width / 2, image.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 64)]
    static void Matrix_Concat(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var matrix2 = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(image.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix2.SetPolyToPoly(s_perspect, bitmapBounds);
        canvas.Concat(matrix * matrix2);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_setConcat(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var matrix2 = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix2.SetPolyToPoly(s_perspect, bitmapBounds);
        matrix.SetConcat(matrix, matrix2);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_setPerspX(SkCanvas canvas)
    {
        foreach (var perspX in new[] { -.003f, 0f, .003f, .012f })
        {
            var matrix = SkMatrix.Create();
            matrix.SetIdentity();
            matrix.PerspX = perspX;
            canvas.Save();
            canvas.Concat(matrix);
            canvas.DrawImage(Fiddle.Image, 0, 0);
            canvas.Restore();
            canvas.Translate(64, 64);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_mapPoints(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        matrix.Reset();
        const int count = 4;
        Span<SkPoint> src = stackalloc SkPoint[count];
        matrix.MapRectToQuad(src, new SkRect { Left = 40, Top = 70, Right = 180, Bottom = 220 });
        using var paint = new SkPaint();
        paint.SetARGB(77, 23, 99, 154);
        Span<SkPoint> dst = stackalloc SkPoint[count];
        for (var i = 0; i < 5; ++i)
        {
            matrix.MapPoints(dst, src);
            canvas.DrawPoints(SkCanvas.PointMode.Polygon, dst, paint);
            matrix.PreRotate(35, 128, 128);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_MakeScale(SkCanvas canvas)
    {
        canvas.Concat(SkMatrix.Scale(4, 3));
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 64)]
    static void Matrix_postConcat(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostConcat(matrix);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_preScale(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreScale(.75f, 1.5f, image.Width / 2, image.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_postScale(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostScale(.75f, 1.5f, source.Width / 2, source.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 160)]
    static void Matrix_preTranslate(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        for (var i = 0; i < 2; ++i)
        {
            var matrix = SkMatrix.Create();
            if (i == 0) matrix.Reset(); else matrix.SetRotate(25, rect.CenterX, 320);
            using (new SkAutoCanvasRestore(canvas, true))
            {
                canvas.Concat(matrix);
                paint.Color = SkColors.Gray;
                canvas.DrawRect(rect, paint);
            }
            paint.Color = SkColors.Red;
            for (var j = 0; j < 2; ++j)
            {
                using var acr = new SkAutoCanvasRestore(canvas, true);
                matrix.PreTranslate(40, 40);
                canvas.Concat(matrix);
                canvas.DrawCircle(0, 0, 3, paint);
            }
        }
    }

    [Fiddle(256, 128)]
    static void Matrix_setRotate(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Gray, AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        var matrix = SkMatrix.Create();
        matrix.SetRotate(25, rect.CenterX, rect.CenterY);
        canvas.Concat(matrix);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapRect(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var matrix = SkMatrix.Create();
        matrix.SetRotate(45, 128, 128);
        SkRect rotatedBounds = default, bounds = new() { Left = 40, Top = 50, Right = 190, Bottom = 200 };
        matrix.MapRect(ref rotatedBounds, bounds);
        paint.Color = SkColors.Gray;
        canvas.DrawRect(rotatedBounds, paint);
        canvas.Concat(matrix);
        paint.Color = SkColors.Red;
        canvas.DrawRect(bounds, paint);
    }

    [Fiddle(256, 160)]
    static void Matrix_postTranslate(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        for (var i = 0; i < 2; ++i)
        {
            var matrix = SkMatrix.Create();
            if (i == 0) matrix.Reset(); else matrix.SetRotate(25, rect.CenterX, 320);
            using (new SkAutoCanvasRestore(canvas, true))
            {
                canvas.Concat(matrix);
                paint.Color = SkColors.Gray;
                canvas.DrawRect(rect, paint);
            }
            paint.Color = SkColors.Red;
            for (var j = 0; j < 2; ++j)
            {
                using var acr = new SkAutoCanvasRestore(canvas, true);
                matrix.PostTranslate(40, 40);
                canvas.Concat(matrix);
                canvas.DrawCircle(0, 0, 3, paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_set9(SkCanvas canvas)
    {
        var m = SkMatrix.Create();
        m.Set9([4, 0, 3, 0, 5, 4, 0, 0, 1]);
        canvas.Concat(m);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 128)]
    static void Matrix_setSinCos_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Gray, AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        var matrix = SkMatrix.Create();
        matrix.SetSinCos(.25f, .85f);
        matrix.PostTranslate(rect.CenterX, rect.CenterY);
        canvas.Concat(matrix);
        canvas.Translate(-rect.CenterX, -rect.CenterY);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void persp_text_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var persp = SkMatrix.Create();
        persp.SetAll(0.9839f, 0, 0, 0.2246f, 0.6829f, 0, 0.0002352f, -0.0003844f, 1);
        canvas.Concat(persp);
        canvas.Translate(100, 0);
        canvas.Scale(375, 375);
        using var font = Fiddle.Font(0.1f);
        canvas.DrawString("SKIA", 0, 0, font, paint);
    }

    [Fiddle(256, 256)]
    static void skew_x_animated(SkCanvas canvas)
    {
        const double frame = 0.5;
        canvas.Clear(SkColors.White);
        var matrix = SkMatrix.Create();
        matrix.SetAll(2, (float)(5 * Math.Cos(6.28318548 * frame)), 0,
                      0, 2, 128,
                      0, 0, 1);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        using var shader = Fiddle.Image.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, sampling, matrix);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void rotations(SkCanvas canvas)
    {
        canvas.Translate(128, 0);
        canvas.Rotate(60);
        var rect = SkRect.MakeXYWH(0, 0, 200, 100);
        using var paint = new SkPaint { AntiAlias = true, Color = 0xff4285F4 };
        canvas.DrawRect(rect, paint);
        canvas.Rotate(20);
        paint.Color = 0xffDB4437;
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapPoints_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        matrix.SetRotate(35, 128, 128);
        Span<SkPoint> pts = stackalloc SkPoint[4];
        matrix.MapRectToQuad(pts, new SkRect { Left = 40, Top = 70, Right = 180, Bottom = 220 });
        using var paint = new SkPaint();
        paint.SetARGB(77, 23, 99, 154);
        for (var i = 0; i < 5; ++i)
        {
            canvas.DrawPoints(SkCanvas.PointMode.Polygon, pts, paint);
            matrix.MapPoints(pts);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_postScale_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostScale(.75f, 1.5f);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_preSkew(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(image.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreSkew(.5f, 0, image.Width / 2, image.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapHomogeneousPoints(SkCanvas canvas)
    {
        SkPoint3[] src = [SkPoint3.Make(3, 3, 1), SkPoint3.Make(8, 2, 2), SkPoint3.Make(5, 0, 4), SkPoint3.Make(0, 1, 3),
                          SkPoint3.Make(3, 7, 1), SkPoint3.Make(8, 6, 2), SkPoint3.Make(5, 4, 4), SkPoint3.Make(0, 5, 3)];
        int[] lines = [0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4, 0, 4, 1, 5, 2, 6, 3, 7];
        void Debugster(SkPoint3[] src)
        {
            for (var i = 0; i < lines.Length; i += 2)
            {
                var s = src[lines[i]];
                var e = src[lines[i + 1]];
                using var paint = new SkPaint();
                paint.SetARGB(77, 23, 99, 154);
                canvas.DrawLine(s.X / s.Z, s.Y / s.Z, e.X / e.Z, e.Y / e.Z, paint);
            }
        }
        canvas.Save();
        canvas.Translate(5, 5);
        canvas.Scale(15, 15);
        Debugster(src);
        canvas.Restore();
        canvas.Translate(128, 128);
        var matrix = SkMatrix.Create();
        matrix.SetAll(15, 0, 0, 0, 15, 0, -0.08f, 0.04f, 1);
        matrix.MapHomogeneousPoints(src, src);
        Debugster(src);
    }

    [Fiddle(256, 128)]
    static void Matrix_setRotate_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Gray, AntiAlias = true };
        var rect = new SkRect { Left = 20, Top = 20, Right = 100, Bottom = 100 };
        canvas.DrawRect(rect, paint);
        paint.Color = SkColors.Red;
        var matrix = SkMatrix.Create();
        matrix.SetRotate(25);
        canvas.Translate(rect.CenterX, rect.CenterY);
        canvas.Concat(matrix);
        canvas.Translate(-rect.CenterX, -rect.CenterY);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 128)]
    static void Matrix_invert(SkCanvas canvas)
    {
        ReadOnlySpan<SkPoint> src = [new() { X = 10, Y = 120 }, new() { X = 120, Y = 120 }, new() { X = 120, Y = 10 }, new() { X = 10, Y = 10 }];
        ReadOnlySpan<SkPoint> dst = [new() { X = 150, Y = 120 }, new() { X = 200, Y = 100 }, new() { X = 240, Y = 30 }, new() { X = 130, Y = 40 }];
        using var paint = new SkPaint { AntiAlias = true };
        var matrix = SkMatrix.Create();
        matrix.SetPolyToPoly(src, dst);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, src, paint);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, dst, paint);
        paint.Color = SkColors.Blue;
        paint.StrokeWidth = 3;
        paint.StrokeCap = SkPaint.Cap.Round;
        canvas.DrawPoints(SkCanvas.PointMode.Points, dst, paint);
        if (matrix.Invert(ref matrix))
        {
            canvas.Concat(matrix);
            canvas.DrawPoints(SkCanvas.PointMode.Points, dst, paint);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_postRotate(SkCanvas canvas)
    {
        var source = Fiddle.Source;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostRotate(45, source.Width / 2, source.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_mapRect_3(SkCanvas canvas)
    {
        var rect = new SkRect { Left = 110, Top = 50, Right = 180, Bottom = 100 };
        var matrix = SkMatrix.Create();
        matrix.SetRotate(50, 28, 28);
        var mapped = matrix.MapRect(rect);
        using var paint = new SkPaint { AntiAlias = true };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRect(rect, paint);
        canvas.DrawRect(mapped, paint);
        canvas.Concat(matrix);
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Matrix_preSkew_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreSkew(.5f, 0);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_postSkew(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PostSkew(.5f, 0, image.Width / 2, image.Height / 2);
        canvas.Concat(matrix);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Matrix_setPerspY(SkCanvas canvas)
    {
        foreach (var perspX in new[] { -.003f, 0f, .003f, .012f })
        {
            var matrix = SkMatrix.Create();
            matrix.SetIdentity();
            matrix.PerspY = perspX;
            canvas.Save();
            canvas.Concat(matrix);
            canvas.DrawImage(Fiddle.Image, 0, 0);
            canvas.Restore();
            canvas.Translate(64, 64);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_mapVectors(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        paint.SetStyle(SkPaint.Style.Stroke);
        var matrix = SkMatrix.Create();
        matrix.Reset();
        ReadOnlySpan<SkPoint> radii = [new() { X = 8, Y = 4 }, new() { X = 9, Y = 1 }, new() { X = 6, Y = 2 }, new() { X = 7, Y = 3 }];
        Span<SkPoint> rScaled = stackalloc SkPoint[4];
        for (var i = 0; i < 4; ++i)
        {
            matrix.PreScale(1.5f, 2f);
            matrix.MapVectors(rScaled, radii);
            var rrect = SkRRect.Create();
            rrect.SetRectRadii(new SkRect { Left = 20, Top = 20, Right = 180, Bottom = 70 }, rScaled);
            canvas.DrawRRect(rrect, paint);
            canvas.Translate(0, 60);
        }
    }

    [Fiddle(256, 256)]
    static void Matrix_preScale_2(SkCanvas canvas)
    {
        var matrix = SkMatrix.Create();
        var bitmapBounds = SkRect.Make(Fiddle.Source.Bounds).ToQuad();
        matrix.SetPolyToPoly(bitmapBounds, s_perspect);
        matrix.PreScale(.75f, 1.5f);
        canvas.Concat(matrix);
        canvas.DrawImage(Fiddle.Image, 0, 0);
    }
}
