// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace Avalonia.NSkia.Examples;

static class CanvasFiddles
{
    [Fiddle(256, 256)]
    static void Canvas_clipPath_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        using var builder = new SkPathBuilder(SkPathFillType.Winding);
        using var path = builder
            .AddRect(SkRect.MakeLTRB(20, 15, 100, 95))
            .AddRect(SkRect.MakeLTRB(50, 65, 130, 135))
            .Detach();
        canvas.Save();
        canvas.ClipPath(path, SkClipOp.Intersect);
        canvas.DrawCircle(70, 85, 60, paint);
        canvas.Restore();
        canvas.Translate(100, 100);
        path.FillType = SkPathFillType.EvenOdd;
        canvas.ClipPath(path, SkClipOp.Intersect);
        canvas.DrawCircle(70, 85, 60, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_clipPath(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        using var path = SkPath.Rect(SkRect.MakeLTRB(20, 30, 100, 110));
        path.FillType = SkPathFillType.InverseWinding;
        canvas.Save();
        canvas.ClipPath(path, SkClipOp.Difference, false);
        canvas.DrawCircle(70, 100, 60, paint);
        canvas.Restore();
        canvas.Translate(100, 100);
        path.FillType = SkPathFillType.Winding;
        canvas.ClipPath(path, SkClipOp.Intersect, false);
        canvas.DrawCircle(70, 100, 60, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawArc_a(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var oval = new SkRect { Left = 4, Top = 4, Right = 60, Bottom = 60 };
        foreach (var useCenter in new[] { false, true })
        {
            foreach (var style in new[] { SkPaint.Style.Fill, SkPaint.Style.Stroke })
            {
                paint.SetStyle(style);
                foreach (var degrees in new[] { 45, 90, 180, 360 })
                {
                    canvas.DrawArc(oval, 0, degrees, useCenter, paint);
                    canvas.Translate(64, 0);
                }
                canvas.Translate(-256, 64);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawColor(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.Red);
        canvas.ClipRect(SkRect.MakeWH(150, 150));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x00, 0xFF, 0x00), SkBlendMode.Plus);
        canvas.ClipRect(SkRect.MakeWH(75, 75));
        canvas.DrawColor(SkColor.FromArgb(0x80, 0x00, 0x00, 0xFF), SkBlendMode.Plus);
    }

    static SkDrawable? MakeDrawable()
    {
        // C# cannot subclass SkDrawable; a recorded drawable with the same bounds draws the same content.
        using var recorder = new SkPictureRecorder();
        var canvas = recorder.BeginRecording(SkRect.MakeWH(50, 100))!;
        using var builder = new SkPathBuilder();
        using var path = builder.ConicTo(10, 90, 50, 90, 0.9f).Detach();
        using var paint = new SkPaint { Color = SkColors.Blue };
        canvas.DrawRect(path.Bounds, paint);
        paint.AntiAlias = true;
        paint.Color = SkColors.White;
        canvas.DrawPath(path, paint);
        return recorder.FinishRecordingAsDrawable();
    }

    [Fiddle(256, 100)]
    static void Canvas_drawDrawable(SkCanvas canvas)
    {
        using var drawable = MakeDrawable();
        var matrix = new SkMatrix();
        matrix.SetTranslate(10, 10);
        canvas.DrawDrawable(drawable, matrix);
    }

    [Fiddle(256, 133)]
    static void Canvas_clipRect_3(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        using var paint = new SkPaint { AntiAlias = true, Color = 0x8055aaff };
        var clipRect = SkRect.MakeLTRB(0, 0, 87.4f, 87.4f);
        foreach (var alias in new[] { false, true })
        {
            canvas.Save();
            canvas.ClipRect(clipRect, SkClipOp.Intersect, alias);
            canvas.DrawCircle(67, 67, 60, paint);
            canvas.Restore();
            canvas.Save();
            canvas.ClipRect(clipRect, SkClipOp.Difference, alias);
            canvas.DrawCircle(67, 67, 60, paint);
            canvas.Restore();
            canvas.Translate(120, 0);
        }
    }

    [Fiddle(280, 192)]
    static void Canvas_clipRect_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        foreach (var op in new[] { SkClipOp.Intersect, SkClipOp.Difference })
        {
            canvas.Save();
            canvas.ClipRect(SkRect.MakeWH(90, 120), op, false);
            canvas.DrawCircle(100, 100, 60, paint);
            canvas.Restore();
            canvas.Translate(80, 0);
        }
    }

    static unsafe SkImage InstallAsImage<T>(in SkImageInfo info, T[] pixels, int rowBytes) where T : unmanaged
    {
        using var bitmap = new SkBitmap();
        fixed (T* p = pixels)
        {
            bitmap.InstallPixels(info, (nint)p, (nuint)rowBytes);
            return bitmap.AsImage()!;
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImageRect_5(SkCanvas canvas)
    {
        uint[] pixels = [0x00000000, 0x55555555, 0xAAAAAAAA, 0xFFFFFFFF];
        using var image = InstallAsImage(SkImageInfo.MakeN32Premul(2, 2), pixels, 8);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.Scale(4, 4);
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Green })
        {
            using var filter = SkColorFilters.Blend(color, SkBlendMode.Plus);
            paint.ColorFilter = filter;
            canvas.DrawImageRect(image, SkRect.MakeWH(2, 2), SkRect.MakeWH(8, 8), sampling, paint, SkCanvas.SrcRectConstraint.Strict);
            canvas.Translate(8, 0);
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImageRect(SkCanvas canvas)
    {
        uint[] pixels =
        [
            0xFFFF0000, 0xFFFF0000, 0xFFFF0000, 0xFFFF0000,
            0xFFFF0000, 0xFF000000, 0xFFFFFFFF, 0xFFFF0000,
            0xFFFF0000, 0xFFFFFFFF, 0xFF000000, 0xFFFF0000,
            0xFFFF0000, 0xFFFF0000, 0xFFFF0000, 0xFFFF0000,
        ];
        using var image = InstallAsImage(SkImageInfo.MakeN32Premul(4, 4), pixels, 16);
        var sampling = new SkSamplingOptions();
        foreach (var constraint in new[] { SkCanvas.SrcRectConstraint.Fast, SkCanvas.SrcRectConstraint.Strict, SkCanvas.SrcRectConstraint.Fast })
        {
            canvas.DrawImageRect(image, SkRect.MakeLTRB(1, 1, 3, 3), SkRect.MakeLTRB(16, 16, 48, 48), sampling, null, constraint);
            sampling = new SkSamplingOptions(SkFilterMode.Linear);
            canvas.Translate(80, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawAtlas_2(SkCanvas canvas)
    {
        ReadOnlySpan<SkRSXform> xforms = [SkRSXform.Make(.5f, 0, 0, 0), SkRSXform.Make(0, .5f, 200, 100)];
        ReadOnlySpan<SkRect> tex = [SkRect.MakeLTRB(0, 0, 250, 250), SkRect.MakeLTRB(0, 0, 250, 250)];
        ReadOnlySpan<uint> colors = [0x7f55aa00, 0x7f3333bf];
        using var paint = new SkPaint();
        paint.Alpha = (byte)(127);
        var sampling = new SkSamplingOptions();
        canvas.DrawAtlas(Fiddle.Image, xforms, tex, colors, SkBlendMode.Plus, sampling, null, paint);
    }

    [Fiddle(256, 64)]
    static void Canvas_drawArc_b(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 4 };
        paint.SetStyle(SkPaint.Style.Stroke);
        var oval = SkRect.MakeLTRB(4, 4, 60, 60);
        using var dash = SkDashPathEffect.Make([5, 5], 2.5f);
        paint.PathEffect = dash;
        foreach (var degrees in new[] { 270, 360, 540, 720 })
        {
            canvas.DrawArc(oval, 0, degrees, false, paint);
            canvas.Translate(64, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawDRRect_b(SkCanvas canvas)
    {
        var outer = SkRRect.MakeRect(SkRect.MakeLTRB(20, 40, 210, 200));
        var inner = SkRRect.MakeRectXY(SkRect.MakeLTRB(60, 70, 170, 160), 10, 10);
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 20, StrokeJoin = SkPaint.Join.Round };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawDRRect(outer, inner, paint);
        paint.StrokeWidth = 1;
        paint.Color = SkColors.White;
        canvas.DrawDRRect(outer, inner, paint);
    }

    [Fiddle(256, 128)]
    static void AutoCanvasRestore_SkCanvas_star(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        using var font = Fiddle.Font(64);
        foreach (var sx in new float[] { -1, 1 })
        {
            foreach (var sy in new float[] { -1, 1 })
            {
                using var autoRestore = new SkAutoCanvasRestore(canvas, true);
                var m = SkMatrix.MakeAll(sx, 1, 96, 0, sy, 64, 0, 0, 1);
                canvas.Concat(m);
                canvas.DrawString("R", 0, 0, font, paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPoint_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, Color = 0x80349a45, StrokeWidth = 100, StrokeCap = SkPaint.Cap.Square };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(1, 1.2f);
        canvas.DrawPoint(SkPoint.Make(64, 96), paint);
        canvas.Scale(.6f, .8f);
        paint.Color = SkColors.White;
        canvas.DrawPoint(106, 120, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawDRRect_a(SkCanvas canvas)
    {
        var outer = SkRRect.MakeRect(SkRect.MakeLTRB(20, 40, 210, 200));
        var inner = SkRRect.MakeOval(SkRect.MakeLTRB(60, 70, 170, 160));
        using var paint = new SkPaint();
        canvas.DrawDRRect(outer, inner, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawIRect(SkCanvas canvas)
    {
        var rect = SkIRect.MakeLTRB(64, 48, 192, 160);
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 20, StrokeJoin = SkPaint.Join.Round };
        paint.SetStyle(SkPaint.Style.Stroke);
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Yellow, SkColors.Magenta })
        {
            paint.Color = color;
            canvas.DrawIRect(rect, paint);
            canvas.Rotate(30, 128, 128);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_clear(SkCanvas canvas)
    {
        canvas.Save();
        canvas.ClipRect(SkRect.MakeWH(256, 128));
        canvas.Clear(SkColor.FromArgb(0x80, 0xFF, 0x00, 0x00));
        canvas.Restore();
        canvas.Save();
        canvas.ClipRect(SkRect.MakeWH(150, 192));
        canvas.Clear(SkColor.FromArgb(0x80, 0x00, 0xFF, 0x00));
        canvas.Restore();
        canvas.ClipRect(SkRect.MakeWH(75, 256));
        canvas.Clear(SkColor.FromArgb(0x80, 0x00, 0x00, 0xFF));
    }

    [Fiddle(256, 256)]
    static void Canvas_drawLine_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, Color = 0xFF9a67be, StrokeWidth = 20 };
        canvas.Skew(1, 0);
        canvas.DrawLine(SkPoint.Make(32, 96), SkPoint.Make(32, 160), paint);
        canvas.Skew(-2, 0);
        canvas.DrawLine(SkPoint.Make(288, 96), SkPoint.Make(288, 160), paint);
    }

    static SkPicture RecordPicture(SkPaint paint)
    {
        using var recorder = new SkPictureRecorder();
        var recordingCanvas = recorder.BeginRecording(50, 50)!;
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xff007f00 })
        {
            paint.Color = color;
            recordingCanvas.DrawRect(SkRect.MakeLTRB(10, 10, 30, 40), paint);
            recordingCanvas.Translate(10, 10);
            recordingCanvas.Scale(1.2f, 1.4f);
        }
        return recorder.FinishRecordingAsPicture()!;
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPicture_3(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var playback = RecordPicture(paint);
        var matrix = new SkMatrix();
        matrix.Reset();
        foreach (var alpha in new byte[] { 70, 140, 210 })
        {
            paint.Alpha = (byte)(alpha);
            canvas.DrawPicture(playback, matrix, paint);
            matrix.PreTranslate(70, 70);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPoint(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, Color = 0x80349a45, StrokeWidth = 100, StrokeCap = SkPaint.Cap.Round };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(1, 1.2f);
        canvas.DrawPoint(64, 96, paint);
        canvas.Scale(.6f, .8f);
        paint.Color = SkColors.White;
        canvas.DrawPoint(106, 120, paint);
    }

    [Fiddle(256, 200)]
    static void Canvas_drawPoints(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 10, Color = 0x80349a45 };
        paint.SetStyle(SkPaint.Style.Stroke);
        ReadOnlySpan<SkPoint> points = [SkPoint.Make(32, 16), SkPoint.Make(48, 48), SkPoint.Make(16, 32)];
        SkPaint.Join[] join = [SkPaint.Join.Round, SkPaint.Join.Miter, SkPaint.Join.Bevel];
        var joinIndex = 0;
        using var path = SkPath.Polygon(points, false);
        foreach (var cap in new[] { SkPaint.Cap.Round, SkPaint.Cap.Square, SkPaint.Cap.Butt })
        {
            paint.StrokeCap = cap;
            paint.StrokeJoin = join[joinIndex++];
            foreach (var mode in new[] { SkCanvas.PointMode.Points, SkCanvas.PointMode.Lines, SkCanvas.PointMode.Polygon })
            {
                canvas.DrawPoints(mode, points, paint);
                canvas.Translate(64, 0);
            }
            canvas.DrawPath(path, paint);
            canvas.Translate(-192, 64);
        }
    }

    [Fiddle(256, 200)]
    static void Canvas_drawText(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        float[] textSizes = [12, 18, 24, 36];
        using (var defaultFont = Fiddle.Font())
        {
            foreach (var size in textSizes)
            {
                defaultFont.Size = size;
                canvas.DrawString("Aa", 10, 20, defaultFont, paint);
                canvas.Translate(0, size * 2);
            }
        }
        using (var defaultFont = Fiddle.Font())
        {
            float yPos = 20;
            foreach (var size in textSizes)
            {
                var scale = size / 12f;
                canvas.ResetMatrix();
                canvas.Translate(100, 0);
                canvas.Scale(scale, scale);
                canvas.DrawString("Aa", 10 / scale, yPos / scale, defaultFont, paint);
                yPos += size * 2;
            }
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawCircle(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        canvas.DrawCircle(128, 128, 90, paint);
        paint.Color = SkColors.White;
        canvas.DrawCircle(86, 86, 20, paint);
        canvas.DrawCircle(160, 76, 20, paint);
        canvas.DrawCircle(140, 150, 35, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_accessTopLayerPixels_a(SkCanvas canvas)
    {
        nuint rowBytes = 0;
        if (canvas.AccessTopLayerPixels(out _, ref rowBytes) != 0)
        {
            canvas.Clear(SkColors.Red);
        }
        else
        {
            canvas.Clear(SkColors.Blue);
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImageRect_4(SkCanvas canvas)
    {
        uint[] pixels = [SkColors.Black.Value, SkColors.White.Value, SkColors.White.Value, SkColors.Black.Value];
        using var image = InstallAsImage(SkImageInfo.MakeN32Premul(2, 2), pixels, 8);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.Scale(4, 4);
        foreach (var alpha in new byte[] { 50, 100, 150, 255 })
        {
            paint.Alpha = (byte)(alpha);
            canvas.DrawImageRect(image, SkRect.MakeWH(2, 2), SkRect.MakeWH(8, 8), sampling, paint, SkCanvas.SrcRectConstraint.Strict);
            canvas.Translate(8, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_clipRRect_3(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var oval = SkRRect.MakeRectXY(SkRect.MakeLTRB(10, 20, 90, 100), 9, 13);
        canvas.ClipRRect(oval, true);
        canvas.DrawCircle(70, 100, 60, paint);
    }

    [Fiddle(64, 64)]
    static void Canvas_readPixels_a(SkCanvas canvas)
    {
        canvas.Clear(SkColors.Blue);
        using var paint = new SkPaint();
        canvas.DrawCircle(32, 32, 28, paint);
        var info = SkImageInfo.Make(64, 64, SkColorType.BGRA_8888, SkAlphaType.Premul);
        var size = info.MinRowBytes * (nuint)info.Height;
        using var data = SkData.MakeUninitialized(size)!;
        unsafe
        {
            new Span<byte>((void*)data.WritableData(), (int)size).Clear();
        }
        foreach (var x in new[] { 32, -32 })
        {
            foreach (var y in new[] { 32, -32 })
            {
                canvas.ReadPixels(info, data.WritableData(), info.MinRowBytes, x, y);
            }
        }
        using var image = SkImages.RasterFromData(info, data, info.MinRowBytes);
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Canvas_saveLayer_4(SkCanvas canvas)
    {
        using var pRed = new SkPaint { Color = SkColors.Red };
        using var pSolidBlue = new SkPaint { Color = SkColors.Blue };
        using var pThirtyBlue = new SkPaint { Color = SkColors.Blue, Alphaf = 0.3f };
        using var alpha = new SkPaint { Alphaf = 0.3f };

        canvas.DrawRect(SkRect.MakeLTRB(10, 10, 60, 60), pRed);
        canvas.DrawRect(SkRect.MakeLTRB(150, 10, 200, 60), pRed);

        canvas.DrawRect(SkRect.MakeLTRB(30, 10, 80, 60), pSolidBlue);
        canvas.DrawRect(SkRect.MakeLTRB(170, 10, 220, 60), pThirtyBlue);

        canvas.DrawRect(SkRect.MakeLTRB(10, 70, 60, 120), pRed);
        canvas.DrawRect(SkRect.MakeLTRB(150, 70, 200, 120), pRed);

        canvas.SaveLayer(null, alpha);

        canvas.DrawRect(SkRect.MakeLTRB(30, 70, 80, 120), pSolidBlue);
        canvas.DrawRect(SkRect.MakeLTRB(170, 70, 220, 120), pThirtyBlue);

        canvas.Restore();

        canvas.SaveLayer(null, alpha);

        canvas.DrawRect(SkRect.MakeLTRB(10, 130, 60, 180), pRed);
        canvas.DrawRect(SkRect.MakeLTRB(150, 130, 200, 180), pRed);

        canvas.DrawRect(SkRect.MakeLTRB(30, 130, 80, 180), pSolidBlue);
        canvas.DrawRect(SkRect.MakeLTRB(170, 130, 220, 180), pThirtyBlue);

        canvas.Restore();
    }

    [Fiddle(256, 128)]
    static void Canvas_saveLayer(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = new SkPaint();
        using var filter = SkImageFilters.Blur(3, 3, null);
        blur.ImageFilter = filter;
        canvas.SaveLayer(null, blur);
        var rect = SkRect.MakeLTRB(25, 25, 50, 50);
        canvas.DrawRect(rect, paint);
        canvas.Translate(50, 50);
        paint.Color = SkColors.Red;
        canvas.DrawRect(rect, paint);
        canvas.Restore();
    }

    [Fiddle(256, 128)]
    static void Canvas_clipRect(SkCanvas canvas)
    {
        canvas.Rotate(10);
        using var paint = new SkPaint { AntiAlias = true };
        foreach (var alias in new[] { false, true })
        {
            canvas.Save();
            canvas.ClipRect(SkRect.MakeWH(90, 80), SkClipOp.Intersect, alias);
            canvas.DrawCircle(100, 60, 60, paint);
            canvas.Restore();
            canvas.Translate(80, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_clipRRect_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = 0x8055aaff };
        var oval = SkRRect.MakeOval(SkRect.MakeLTRB(10, 20, 90, 100));
        canvas.ClipRRect(oval, SkClipOp.Intersect);
        canvas.DrawCircle(70, 100, 60, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_saveLayerAlpha(SkCanvas canvas)
    {
        using var paint = new SkPaint { Color = SkColors.Red };
        canvas.DrawCircle(50, 50, 50, paint);
        canvas.SaveLayerAlpha(null, 128);
        paint.Color = SkColors.Blue;
        canvas.DrawCircle(100, 50, 50, paint);
        paint.Color = SkColors.Green;
        paint.Alpha = (byte)(128);
        canvas.DrawCircle(75, 90, 50, paint);
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPicture_2(SkCanvas canvas)
    {
        using var recorder = new SkPictureRecorder();
        var recordingCanvas = recorder.BeginRecording(50, 50)!;
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xff007f00 })
        {
            using var paint = new SkPaint { Color = color };
            recordingCanvas.DrawRect(SkRect.MakeLTRB(10, 10, 30, 40), paint);
            recordingCanvas.Translate(10, 10);
            recordingCanvas.Scale(1.2f, 1.4f);
        }
        using var playback = recorder.FinishRecordingAsPicture();
        canvas.DrawPicture(playback);
        canvas.Scale(2, 2);
        canvas.Translate(50, 0);
        canvas.DrawPicture(playback);
    }

    [Fiddle(256, 64)]
    static void Canvas_drawBitmapRect_3(SkCanvas canvas)
    {
        uint[] pixels = [0x00000000, 0x55550000, 0xAAAA0000, 0xFFFF0000];
        using var bitmap = new SkBitmap();
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        unsafe
        {
            fixed (uint* p = pixels)
            {
                bitmap.InstallPixels(SkImageInfo.MakeN32Premul(2, 2), (nint)p, 8);
                canvas.Scale(4, 4);
                foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Green })
                {
                    using var filter = SkColorFilters.Blend(color, SkBlendMode.Plus);
                    paint.ColorFilter = filter;
                    using var image = bitmap.AsImage();
                    canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), sampling, paint);
                    canvas.Translate(8, 0);
                }
            }
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_writePixels(SkCanvas canvas)
    {
        var imageInfo = SkImageInfo.MakeN32(256, 1, SkAlphaType.Premul);
        Span<uint> pixels = stackalloc uint[256];
        for (var y = 0; y < 256; ++y)
        {
            for (var x = 0; x < 256; ++x)
            {
                pixels[x] = SkColor.FromArgb((byte)x, (byte)((x + y) % 256), (byte)x, (byte)((x - y) & 0xFF)).Value;
            }
            unsafe
            {
                fixed (uint* p = pixels)
                {
                    canvas.WritePixels(imageInfo, (nint)p, 256 * sizeof(uint), 0, y);
                }
            }
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawBitmapRect_2(SkCanvas canvas)
    {
        byte[] pixels =
        [
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00,
            0xFF, 0x00, 0xFF, 0x00, 0xFF, 0x00, 0x00, 0xFF,
            0xFF, 0x00, 0xFF, 0x00, 0xFF, 0x00, 0x00, 0xFF,
            0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00, 0xFF,
            0xFF, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0xFF,
            0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00,
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00,
        ];
        using var image = InstallAsImage(SkImageInfo.MakeA8(8, 8), pixels, 8);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions(new SkCubicResampler { B = 1.0f / 3, C = 1.0f / 3 });
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xFF007F00, 0xFF7f007f })
        {
            paint.Color = color;
            canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), SkRect.MakeWH(32, 32), sampling, paint, SkCanvas.SrcRectConstraint.Strict);
            canvas.Translate(48.25f, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_saveLayer_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var blur = new SkPaint();
        using var filter = SkImageFilters.Blur(3, 3, null);
        blur.ImageFilter = filter;
        canvas.SaveLayer(SkRect.MakeWH(90, 90), blur);
        var rect = SkRect.MakeLTRB(25, 25, 50, 50);
        canvas.DrawRect(rect, paint);
        canvas.Translate(50, 50);
        paint.Color = SkColors.Red;
        canvas.DrawRect(rect, paint);
        canvas.Restore();
    }

    [Fiddle(256, 120)]
    static void Canvas_drawTextBlob_2(SkCanvas canvas)
    {
        using var textBlobBuilder = new SkTextBlobBuilder();
        using var font = Fiddle.Font(50);
        using var run = textBlobBuilder.AllocRun(font, 1, 20, 100);
        run.Glyphs = 20;
        using var blob = textBlobBuilder.Make() ?? throw new InvalidOperationException();
        using var paint = new SkPaint { Color = SkColors.Blue };
        canvas.DrawTextBlob(blob, 0, 0, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawAtlas(SkCanvas canvas)
    {
        ReadOnlySpan<SkRSXform> xforms = [SkRSXform.Make(.5f, 0, 0, 0), SkRSXform.Make(0, .5f, 200, 100)];
        ReadOnlySpan<SkRect> tex = [SkRect.MakeLTRB(0, 0, 250, 250), SkRect.MakeLTRB(0, 0, 250, 250)];
        ReadOnlySpan<uint> colors = [0x7f55aa00, 0x7f3333bf];
        var sampling = new SkSamplingOptions();
        canvas.DrawAtlas(Fiddle.Image, xforms, tex, colors, SkBlendMode.SrcOver, sampling, null, null);
    }

    static SkImage MakeNineImage(SkIRect center)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32Premul(60, 60));
        using (var bitCanvas = new SkCanvas(bitmap))
        {
            using var paint = new SkPaint();
            uint gray = 0xFF000000;
            var left = 0;
            foreach (var right in new[] { center.Left, center.Right, bitmap.Width })
            {
                var top = 0;
                foreach (var bottom in new[] { center.Top, center.Bottom, bitmap.Height })
                {
                    paint.Color = gray;
                    bitCanvas.DrawIRect(SkIRect.MakeLTRB(left, top, right, bottom), paint);
                    gray += 0x001f1f1f;
                    top = bottom;
                }
                left = right;
            }
        }
        return bitmap.AsImage()!;
    }

    [Fiddle(256, 128)]
    static void Canvas_drawImageNine(SkCanvas canvas)
    {
        var center = SkIRect.MakeLTRB(20, 10, 50, 40);
        using var image = MakeNineImage(center);
        foreach (var dest in new[] { 20, 30, 40, 60, 90 })
        {
            canvas.DrawImageNine(image, center, SkRect.MakeWH(dest, dest), SkFilterMode.Nearest, null);
            canvas.Translate(dest + 4, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_drawImageNine_2(SkCanvas canvas)
    {
        var center = SkIRect.MakeLTRB(20, 10, 50, 40);
        using var image = MakeNineImage(center);
        foreach (var dest in new[] { 20, 30, 40, 60, 90 })
        {
            canvas.DrawImageNine(image, center, SkRect.MakeWH(dest, 110 - dest), SkFilterMode.Nearest, null);
            canvas.Translate(dest + 4, 0);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_translate(SkCanvas canvas)
    {
        using var filledPaint = new SkPaint();
        using var outlinePaint = new SkPaint { Color = SkColors.Blue };
        outlinePaint.SetStyle(SkPaint.Style.Stroke);
        canvas.Save();
        canvas.Translate(50, 50);
        canvas.DrawCircle(28, 28, 15, outlinePaint);
        canvas.Scale(2, 1 / 2f);
        canvas.DrawCircle(28, 28, 15, filledPaint);
        canvas.Restore();
        filledPaint.Color = SkColors.Gray;
        outlinePaint.Color = SkColors.Red;
        canvas.Scale(2, 1 / 2f);
        canvas.DrawCircle(28, 28, 15, outlinePaint);
        canvas.Translate(50, 50);
        canvas.DrawCircle(28, 28, 15, filledPaint);
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImage_2(SkCanvas canvas)
    {
        var image = Fiddle.Image;
        canvas.DrawImage(image, 0, 0);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(image, 80, 0, sampling, paint);
        paint.Alpha = (byte)(0x80);
        canvas.DrawImage(image, 160, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPatch_2_b(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        ReadOnlySpan<SkPoint> cubics =
        [
            SkPoint.Make(3, 1), SkPoint.Make(4, 2), SkPoint.Make(5, 1), SkPoint.Make(7, 3),
            SkPoint.Make(6, 4), SkPoint.Make(7, 5), SkPoint.Make(5, 7),
            SkPoint.Make(4, 6), SkPoint.Make(3, 7), SkPoint.Make(1, 5),
            SkPoint.Make(2, 4), SkPoint.Make(1, 3),
        ];
        ReadOnlySpan<SkPoint> texCoords = [SkPoint.Make(0, 0), SkPoint.Make(0, 62), SkPoint.Make(62, 62), SkPoint.Make(62, 0)];
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        using var shader = Fiddle.Source.MakeShader(SkTileMode.Clamp, SkTileMode.Clamp, sampling);
        paint.Shader = shader;
        canvas.Scale(30, 30);
        canvas.DrawPatch(cubics, [], texCoords, SkBlendMode.Modulate, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPaint(SkCanvas canvas)
    {
        ReadOnlySpan<SkColor4f> colors = [SkColors4f.Red, SkColors4f.Green, SkColors4f.Blue];
        ReadOnlySpan<float> pos = [0, 1f / 2, 1];
        using var paint = new SkPaint();
        using var shader = SkShaders.SweepGradient(SkPoint.Make(256, 256), colors, pos, SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_PointMode(SkCanvas canvas)
    {
        using var paint = new SkPaint { StrokeWidth = 10 };
        paint.SetStyle(SkPaint.Style.Stroke);
        ReadOnlySpan<SkPoint> points = [SkPoint.Make(64, 32), SkPoint.Make(96, 96), SkPoint.Make(32, 96)];
        canvas.DrawPoints(SkCanvas.PointMode.Points, points, paint);
        canvas.Translate(128, 0);
        canvas.DrawPoints(SkCanvas.PointMode.Lines, points, paint);
        canvas.Translate(0, 128);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        using var path = SkPath.Polygon(points, false);
        canvas.Translate(-128, 0);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawRRect(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var outer = SkRect.MakeLTRB(30, 40, 210, 220);
        var radii = SkRect.MakeLTRB(30, 50, 70, 90);
        var rRect = SkRRect.Create();
        rRect.SetNinePatch(outer, radii.Left, radii.Top, radii.Right, radii.Bottom);
        canvas.DrawRRect(rRect, paint);
        paint.Color = SkColors.White;
        canvas.DrawLine(outer.Left + radii.Left, outer.Top, outer.Left + radii.Left, outer.Bottom, paint);
        canvas.DrawLine(outer.Right - radii.Right, outer.Top, outer.Right - radii.Right, outer.Bottom, paint);
        canvas.DrawLine(outer.Left, outer.Top + radii.Top, outer.Right, outer.Top + radii.Top, paint);
        canvas.DrawLine(outer.Left, outer.Bottom - radii.Bottom, outer.Right, outer.Bottom - radii.Bottom, paint);
    }

    [Fiddle(256, 100)]
    static void Canvas_save(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rect = SkRect.MakeLTRB(0, 0, 25, 25);
        canvas.DrawRect(rect, paint);
        canvas.Save();
        canvas.Translate(50, 50);
        canvas.DrawRect(rect, paint);
        canvas.Restore();
        paint.Color = SkColors.Red;
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_concat(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font(80);
        font.ScaleX = .3f;
        SkRect[] rect = [SkRect.MakeLTRB(10, 20, 90, 110), SkRect.MakeLTRB(40, 130, 140, 180)];
        canvas.DrawRect(rect[0], paint);
        canvas.DrawRect(rect[1], paint);
        paint.Color = SkColors.White;
        canvas.DrawString("Here", rect[0].Left + 10, rect[0].Bottom - 10, font, paint);
        canvas.Concat(SkMatrix.Rect2Rect(rect[0], rect[1])!.Value);
        canvas.DrawString("There", rect[0].Left + 10, rect[0].Bottom - 10, font, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawLine(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true, Color = 0xFF9a67be, StrokeWidth = 20 };
        canvas.Skew(1, 0);
        canvas.DrawLine(32, 96, 32, 160, paint);
        canvas.Skew(-2, 0);
        canvas.DrawLine(288, 96, 288, 160, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawRoundRect(SkCanvas canvas)
    {
        SkPoint[] radii = [SkPoint.Make(0, 20), SkPoint.Make(10, 10), SkPoint.Make(10, 20), SkPoint.Make(10, 40)];
        using var paint = new SkPaint { StrokeWidth = 15, StrokeJoin = SkPaint.Join.Round, AntiAlias = true };
        foreach (var style in new[] { SkPaint.Style.Stroke, SkPaint.Style.Fill })
        {
            paint.SetStyle(style);
            for (var i = 0; i < radii.Length; ++i)
            {
                canvas.DrawRoundRect(SkRect.MakeLTRB(10, 10, 60, 40), radii[i].X, radii[i].Y, paint);
                canvas.Translate(0, 60);
            }
            canvas.Translate(80, -240);
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_SrcRectConstraint(SkCanvas canvas)
    {
        using var redBorder = new SkBitmap();
        redBorder.AllocPixels(SkImageInfo.MakeN32Premul(4, 4));
        using (var checkRed = new SkCanvas(redBorder))
        {
            checkRed.Clear(SkColors.Red);
            ReadOnlySpan<uint> checkers = [SkColors.Black.Value, SkColors.White.Value, SkColors.White.Value, SkColors.Black.Value];
            unsafe
            {
                fixed (uint* p = checkers)
                {
                    checkRed.WritePixels(SkImageInfo.MakeN32Premul(2, 2), (nint)p, 8, 1, 1);
                }
            }
        }
        canvas.Scale(16, 16);
        using (var snapshot = redBorder.AsImage())
        {
            canvas.DrawImage(snapshot, 0, 0);
        }
        canvas.ResetMatrix();
        using var image = redBorder.AsImage();
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        foreach (var constraint in new[] { SkCanvas.SrcRectConstraint.Strict, SkCanvas.SrcRectConstraint.Fast })
        {
            canvas.Translate(80, 0);
            canvas.DrawImageRect(image, SkRect.MakeLTRB(1, 1, 3, 3), SkRect.MakeLTRB(16, 16, 48, 48), sampling, null, constraint);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawRect(SkCanvas canvas)
    {
        Span<SkPoint> rectPts = [SkPoint.Make(64, 48), SkPoint.Make(192, 160)];
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 20, StrokeJoin = SkPaint.Join.Round };
        paint.SetStyle(SkPaint.Style.Stroke);
        var rotator = new SkMatrix();
        rotator.SetRotate(30, 128, 128);
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Yellow, SkColors.Magenta })
        {
            paint.Color = color;
            var rect = new SkRect();
            rect.Set(rectPts[0], rectPts[1]);
            canvas.DrawRect(rect, paint);
            rotator.MapPoints(rectPts);
        }
    }

    [Fiddle(256, 160)]
    static void Canvas_scale(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rect = SkRect.MakeLTRB(10, 20, 60, 120);
        canvas.Translate(20, 20);
        canvas.DrawRect(rect, paint);
        canvas.Scale(2, .5f);
        paint.Color = SkColors.Gray;
        canvas.DrawRect(rect, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawCircle_2(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        canvas.DrawCircle(128, 128, 90, paint);
        paint.Color = SkColors.White;
        canvas.DrawCircle(SkPoint.Make(86, 86), 20, paint);
        canvas.DrawCircle(SkPoint.Make(160, 76), 20, paint);
        canvas.DrawCircle(SkPoint.Make(140, 150), 35, paint);
    }

    [Fiddle(256, 256)]
    static unsafe void Canvas_accessTopLayerPixels_b(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font(100);
        canvas.DrawString("ABC", 20, 160, font, paint);
        var layerBounds = SkRect.MakeXYWH(32, 32, 192, 192);
        canvas.SaveLayerAlpha(layerBounds, 128);
        canvas.Clear(SkColors.White);
        canvas.DrawString("DEF", 20, 160, font, paint);
        nuint rowBytes = 0;
        var origin = new SkIPoint();
        var access = (uint*)canvas.AccessTopLayerPixels(out var imageInfo, ref rowBytes, ref origin);
        if (access != null)
        {
            var h = imageInfo.Height;
            var v = imageInfo.Width;
            var rowWords = (int)rowBytes / sizeof(uint);
            for (var y = 0; y < h; ++y)
            {
                var newY = (y - h / 2) * 2 + h / 2;
                if (newY < 0 || newY >= h)
                {
                    continue;
                }
                for (var x = 0; x < v; ++x)
                {
                    var newX = (x - v / 2) * 2 + v / 2;
                    if (newX < 0 || newX >= v)
                    {
                        continue;
                    }
                    if (access[y * rowWords + x] == SkColors.Black.Value)
                    {
                        access[newY * rowWords + newX] = SkColors.Gray.Value;
                    }
                }
            }
        }
        canvas.Restore();
    }

    [Fiddle(256, 160)]
    static void Canvas_SaveLayerRec(SkCanvas canvas)
    {
        using var redPaint = new SkPaint { AntiAlias = true, Color = SkColors.Red };
        using var bluePaint = new SkPaint { Color = SkColors.Blue };
        canvas.DrawCircle(21, 21, 8, redPaint);
        canvas.DrawCircle(31, 21, 8, bluePaint);
        var matrix = new SkMatrix();
        matrix.SetScale(4, 4);
        var sampling = new SkSamplingOptions();
        using var scaler = SkImageFilters.MatrixTransform(matrix, sampling, null);
        using var saveLayerRec = new SkCanvas.SaveLayerRec { Backdrop = scaler };
        canvas.SaveLayer(saveLayerRec);
        canvas.DrawCircle(125, 85, 8, redPaint);
        canvas.Restore();
    }

    [Fiddle(256, 128)]
    static void Canvas_clipRRect(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);
        using var paint = new SkPaint { AntiAlias = true, Color = 0x8055aaff };
        var oval = SkRRect.Create();
        oval.SetOval(SkRect.MakeLTRB(10, 20, 90, 100));
        canvas.ClipRRect(oval, SkClipOp.Intersect, true);
        canvas.DrawCircle(70, 100, 60, paint);
    }

    [Fiddle(256, 90)]
    static void Clip(SkCanvas canvas)
    {
        using var redPaint = new SkPaint { AntiAlias = true, Color = SkColors.Red };
        using var scalePaint = new SkPaint();
        canvas.Save();
        foreach (var antialias in new[] { false, true })
        {
            canvas.Save();
            canvas.ClipRect(SkRect.MakeWH(19.5f, 11.5f), antialias);
            canvas.DrawCircle(17, 11, 8, redPaint);
            canvas.Restore();
            canvas.Translate(16, 0);
        }
        canvas.Restore();
        var matrix = new SkMatrix();
        matrix.SetScale(6, 6);
        var sampling = new SkSamplingOptions();
        using var filter = SkImageFilters.MatrixTransform(matrix, sampling, null);
        scalePaint.ImageFilter = filter;
        using var saveLayerRec = new SkCanvas.SaveLayerRec
        {
            Paint = scalePaint,
            SaveLayerFlags = SkCanvas.SaveLayerFlagsSet.InitWithPrevious,
        };
        canvas.SaveLayer(saveLayerRec);
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static void Canvas_drawImageRect_3(SkCanvas canvas)
    {
        var sampling = new SkSamplingOptions();
        foreach (var i in new[] { 20, 40, 80, 160 })
        {
            canvas.DrawImageRect(Fiddle.Image, SkRect.MakeXYWH(i, i, i, i), sampling);
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawBitmapRect(SkCanvas canvas)
    {
        byte[] pixels =
        [
            0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00, 0x00,
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00,
            0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0x00, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00,
        ];
        using var image = InstallAsImage(SkImageInfo.MakeA8(8, 8), pixels, 8);
        using var paint = new SkPaint();
        using var blur = SkMaskFilter.MakeBlur(SkBlurStyle.Solid, 6);
        paint.MaskFilter = blur;
        var sampling = new SkSamplingOptions();
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xFF007F00 })
        {
            paint.Color = color;
            canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), SkRect.MakeWH(32, 32), sampling, paint, SkCanvas.SrcRectConstraint.Strict);
            canvas.Translate(48, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_clipRegion(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        var iRect = SkIRect.MakeLTRB(30, 40, 120, 130);
        using var region = new SkRegion(iRect);
        canvas.Rotate(10);
        canvas.Save();
        canvas.ClipRegion(region, SkClipOp.Intersect);
        canvas.DrawCircle(50, 50, 45, paint);
        canvas.Restore();
        canvas.Translate(100, 100);
        canvas.ClipRect(SkRect.Make(iRect), SkClipOp.Intersect);
        canvas.DrawCircle(50, 50, 45, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPath(SkCanvas canvas)
    {
        using var builder = new SkPathBuilder();
        using var path = builder
            .MoveTo(20, 20)
            .QuadTo(60, 20, 60, 60)
            .Close()
            .MoveTo(60, 20)
            .QuadTo(60, 60, 20, 60)
            .Detach();
        using var paint = new SkPaint { StrokeWidth = 10, AntiAlias = true };
        paint.SetStyle(SkPaint.Style.Stroke);
        foreach (var join in new[] { SkPaint.Join.Bevel, SkPaint.Join.Round, SkPaint.Join.Miter })
        {
            paint.StrokeJoin = join;
            foreach (var cap in new[] { SkPaint.Cap.Butt, SkPaint.Cap.Square, SkPaint.Cap.Round })
            {
                paint.StrokeCap = cap;
                canvas.DrawPath(path, paint);
                canvas.Translate(80, 0);
            }
            canvas.Translate(-240, 60);
        }
        paint.SetStyle(SkPaint.Style.Fill);
        foreach (var fill in new[] { SkPathFillType.Winding, SkPathFillType.EvenOdd, SkPathFillType.InverseWinding })
        {
            path.FillType = fill;
            canvas.Save();
            canvas.ClipRect(SkRect.MakeLTRB(0, 10, 80, 70));
            canvas.DrawPath(path, paint);
            canvas.Restore();
            canvas.Translate(80, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_drawImageRect_2(SkCanvas canvas)
    {
        var sampling = new SkSamplingOptions();
        foreach (var i in new[] { 1, 2, 4, 8 })
        {
            canvas.DrawImageRect(Fiddle.Image, SkRect.MakeLTRB(0, 0, 100, 100), SkRect.MakeXYWH(i * 20, i * 20, i * 20, i * 20), sampling,
                null, SkCanvas.SrcRectConstraint.Strict);
        }
    }

    [Fiddle(256, 48)]
    static void Canvas_drawString(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font();
        canvas.DrawString("a small hello", 20, 20, font, paint);
    }

    [Fiddle(256, 212)]
    static void Canvas_clipPath_3(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        ReadOnlySpan<SkPoint> poly =
        [
            SkPoint.Make(20, 20), SkPoint.Make(80, 20), SkPoint.Make(80, 80), SkPoint.Make(40, 80),
            SkPoint.Make(40, 40), SkPoint.Make(100, 40), SkPoint.Make(100, 100), SkPoint.Make(20, 100),
        ];
        using var path = SkPath.Polygon(poly, true, SkPathFillType.Winding);
        canvas.Save();
        canvas.ClipPath(path, SkClipOp.Intersect);
        canvas.DrawCircle(50, 50, 45, paint);
        canvas.Restore();
        canvas.Translate(100, 100);
        path.FillType = SkPathFillType.EvenOdd;
        canvas.ClipPath(path, SkClipOp.Intersect);
        canvas.DrawCircle(50, 50, 45, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPatch(SkCanvas canvas)
    {
        using var paint = new SkPaint { AntiAlias = true };
        ReadOnlySpan<SkPoint> cubics =
        [
            SkPoint.Make(3, 1), SkPoint.Make(4, 2), SkPoint.Make(5, 1), SkPoint.Make(7, 3),
            SkPoint.Make(6, 4), SkPoint.Make(7, 5), SkPoint.Make(5, 7),
            SkPoint.Make(4, 6), SkPoint.Make(3, 7), SkPoint.Make(1, 5),
            SkPoint.Make(2, 4), SkPoint.Make(1, 3),
        ];
        ReadOnlySpan<SkColor> colors = [0xbfff0000, 0xbf0000ff, 0xbfff00ff, 0xbf00ffff];
        ReadOnlySpan<SkPoint> texCoords = [SkPoint.Make(-30, -30), SkPoint.Make(162, -30), SkPoint.Make(162, 162), SkPoint.Make(-30, 162)];
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        using var shader = Fiddle.Source.MakeShader(SkTileMode.Clamp, SkTileMode.Clamp, sampling);
        paint.Shader = shader;
        canvas.Scale(15, 15);
        foreach (var blend in new[] { SkBlendMode.SrcOver, SkBlendMode.Modulate, SkBlendMode.Xor })
        {
            canvas.DrawPatch(cubics, colors, texCoords, blend, paint);
            canvas.Translate(4, 4);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_destructor(SkCanvas canvas)
    {
        using var bitmap = new SkBitmap();
        bitmap.AllocPixels(SkImageInfo.MakeN32Premul(200, 200));
        using (var offscreen = new SkCanvas(bitmap))
        {
            using var paint = new SkPaint();
            using var font = Fiddle.Font(100);
            offscreen.DrawString("ABC", 20, 160, font, paint);
            var layerBounds = SkRect.MakeXYWH(32, 32, 192, 192);
            offscreen.SaveLayerAlpha(layerBounds, 128);
            offscreen.Clear(SkColors.White);
            offscreen.DrawString("DEF", 20, 160, font, paint);
        }
        using var image = bitmap.AsImage();
        canvas.DrawImage(image, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawString_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var text = "a small hello";
        using var defaultFont = Fiddle.Font();
        canvas.DrawString(text, 20, 20, defaultFont, paint);
    }

    [Fiddle(256, 100)]
    static void Canvas_drawDrawable_2(SkCanvas canvas)
    {
        using var drawable = MakeDrawable();
        canvas.DrawDrawable(drawable, 10, 10);
    }

    [Fiddle(256, 256)]
    static void Canvas_rotate(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Translate(128, 128);
        canvas.DrawCircle(0, 0, 60, paint);
        canvas.Save();
        canvas.Rotate(10 * 360 / 60);
        canvas.DrawLine(0, 0, 0, -50, paint);
        canvas.Restore();
        canvas.Rotate((5 + 10f / 60) * 360 / 12);
        canvas.DrawLine(0, 0, 0, -30, paint);
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImageRect_6(SkCanvas canvas)
    {
        uint[] pixels = [0x00000000, 0x55550000, 0xAAAA0000, 0xFFFF0000];
        using var image = InstallAsImage(SkImageInfo.MakeN32Premul(2, 2), pixels, 8);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.Scale(4, 4);
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Green })
        {
            using var filter = SkColorFilters.Blend(color, SkBlendMode.Plus);
            paint.ColorFilter = filter;
            canvas.DrawImageRect(image, SkRect.MakeWH(8, 8), sampling, paint);
            canvas.Translate(8, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Canvas_skew(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font(128);
        canvas.Translate(30, 130);
        canvas.Save();
        canvas.Skew(-.5f, 0);
        canvas.DrawString("A1", 0, 0, font, paint);
        canvas.Restore();
        canvas.Save();
        canvas.Skew(0, .5f);
        paint.Color = SkColors.Red;
        canvas.DrawString("A1", 0, 0, font, paint);
        canvas.Restore();
        canvas.Skew(-.5f, .5f);
        paint.Color = SkColors.Blue;
        canvas.DrawString("A1", 0, 0, font, paint);
    }

    [Fiddle(256, 192)]
    static void Canvas_rotate_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font(96);
        canvas.DrawString("A1", 130, 100, font, paint);
        canvas.Rotate(180, 130, 100);
        canvas.DrawString("A1", 130, 100, font, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawPicture_4(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var playback = RecordPicture(paint);
        var matrix = new SkMatrix();
        matrix.Reset();
        foreach (var alpha in new byte[] { 70, 140, 210 })
        {
            paint.Alpha = (byte)(alpha);
            canvas.DrawPicture(playback, matrix, paint);
            matrix.PreTranslate(70, 70);
        }
    }

    [Fiddle(256, 128)]
    static void Canvas_setMatrix(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font();
        canvas.Scale(4, 6);
        canvas.DrawString("truth", 2, 10, font, paint);
        var matrix = new SkMatrix();
        matrix.SetScale(2.8f, 6);
        canvas.SetMatrix(matrix);
        canvas.DrawString("consequences", 2, 20, font, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawTextRSXform(SkCanvas canvas)
    {
        const int iterations = 26;
        Span<SkRSXform> transforms = stackalloc SkRSXform[iterations];
        Span<byte> alphabet = stackalloc byte[iterations];
        float angle = 0;
        float scale = 1;
        for (var i = 0; i < transforms.Length; ++i)
        {
            var s = MathF.Sin(angle) * scale;
            var c = MathF.Cos(angle) * scale;
            transforms[i] = SkRSXform.Make(-c, -s, -s * 16, c * 16);
            angle += .45f;
            scale += .2f;
            alphabet[i] = (byte)('A' + i);
        }
        using var paint = new SkPaint();
        using var font = Fiddle.Font(20);
        using var spiral = SkTextBlob.MakeFromRSXform(alphabet, transforms, font);
        canvas.DrawTextBlob(spiral, 110, 138, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_saveLayer_3(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        using var rec = new SkCanvas.SaveLayerRec();
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.Plus);
        rec.SaveLayerFlags = SkCanvas.SaveLayerFlagsSet.InitWithPrevious;
        rec.Paint = paint;
        canvas.SaveLayer(rec);
        paint.SetBlendMode(SkBlendMode.Clear);
        canvas.DrawCircle(128, 128, 96, paint);
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static unsafe void Canvas_writePixels_2(SkCanvas canvas)
    {
        var imageInfo = SkImageInfo.MakeN32Premul(2, 2);
        using var bitmap = new SkBitmap();
        var pixels = stackalloc uint[4];
        bitmap.InstallPixels(imageInfo, (nint)pixels, imageInfo.MinRowBytes);
        for (var y = 0; y < 256; y += 2)
        {
            for (var x = 0; x < 256; x += 2)
            {
                pixels[0] = SkColor.FromRgb((byte)x, (byte)y, (byte)(x | y)).Value;
                pixels[1] = SkColor.FromRgb((byte)(x ^ y), (byte)y, (byte)x).Value;
                pixels[2] = SkColor.FromRgb((byte)x, (byte)(x & y), (byte)y).Value;
                pixels[3] = SkColor.FromRgb((byte)(~x & 0xFF), (byte)(~y & 0xFF), (byte)x).Value;
                canvas.WritePixels(bitmap, x, y);
            }
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawBitmap(SkCanvas canvas)
    {
        byte[] pixels =
        [
            0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00, 0x00,
            0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00,
            0xFF, 0xFF, 0x00, 0xFF, 0xFF, 0x00, 0xFF, 0xFF,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0x00,
            0x00, 0xFF, 0x00, 0xFF, 0xFF, 0x00, 0xFF, 0x00,
            0xFF, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0x00, 0xFF,
        ];
        using var image = InstallAsImage(SkImageInfo.MakeA8(8, 8), pixels, 8);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.Scale(4, 4);
        foreach (var color in new SkColor[] { SkColors.Red, SkColors.Blue, 0xFF007F00 })
        {
            paint.Color = color;
            canvas.DrawImage(image, 0, 0, sampling, paint);
            canvas.Translate(12, 0);
        }
    }

    [Fiddle(256, 64)]
    static void Canvas_drawImage(SkCanvas canvas)
    {
        var imagePtr = Fiddle.Image;
        canvas.DrawImage(imagePtr, 0, 0);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        canvas.DrawImage(imagePtr, 80, 0, sampling, paint);
        paint.Alpha = (byte)(0x80);
        canvas.DrawImage(imagePtr, 160, 0, sampling, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawOval(SkCanvas canvas)
    {
        canvas.Clear(0xFF3f5f9f);
        var kColor1 = SkColor4f.FromColor(SkColor.FromArgb(0xff, 0xff, 0x7f, 0));
        ReadOnlySpan<SkColor4f> g1Colors = [kColor1, kColor1.WithAlpha(0x20 / 255f)];
        ReadOnlySpan<float> pos = [0.2f, 1.0f];
        var bounds = SkRect.MakeWH(80, 70);
        using var paint = new SkPaint { AntiAlias = true };
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 100), g1Colors, pos, SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawOval(bounds, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawRegion(SkCanvas canvas)
    {
        using var region = new SkRegion();
        region.ApplyOp(SkIRect.MakeLTRB(10, 10, 50, 50), SkRegion.Op.Union);
        region.ApplyOp(SkIRect.MakeLTRB(10, 50, 90, 90), SkRegion.Op.Union);
        using var paint = new SkPaint { AntiAlias = true, StrokeWidth = 20, StrokeJoin = SkPaint.Join.Round };
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRegion(region, paint);
    }

    [Fiddle(256, 160)]
    static void Canvas_kInitWithPrevious_SaveLayerFlag(SkCanvas canvas)
    {
        using var redPaint = new SkPaint { Color = SkColors.Red };
        using var bluePaint = new SkPaint { Color = SkColors.Blue };
        using var scalePaint = new SkPaint();
        scalePaint.Alpha = (byte)(0x40);
        canvas.DrawCircle(21, 21, 8, redPaint);
        canvas.DrawCircle(31, 21, 8, bluePaint);
        var matrix = new SkMatrix();
        matrix.SetScale(4, 4);
        var sampling = new SkSamplingOptions();
        using var filter = SkImageFilters.MatrixTransform(matrix, sampling, null);
        scalePaint.ImageFilter = filter;
        using var saveLayerRec = new SkCanvas.SaveLayerRec
        {
            Paint = scalePaint,
            SaveLayerFlags = SkCanvas.SaveLayerFlagsSet.InitWithPrevious,
        };
        canvas.SaveLayer(saveLayerRec);
        canvas.Restore();
    }

    [Fiddle(256, 128)]
    static void Canvas_resetMatrix(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var font = Fiddle.Font();
        canvas.Scale(4, 6);
        canvas.DrawString("truth", 2, 10, font, paint);
        canvas.ResetMatrix();
        canvas.Scale(2.8f, 6);
        canvas.DrawString("consequences", 2, 20, font, paint);
    }

    [Fiddle(256, 256)]
    static void Clear(SkCanvas canvas)
    {
        canvas.SaveLayer(null, null);
        canvas.DrawColor(SkColors.Yellow, SkBlendMode.Clear);
        using var paint = new SkPaint();
        foreach (var color in new[] { SkColors4f.Red, SkColors4f.Blue, SkColors4f.Green })
        {
            ReadOnlySpan<SkColor4f> colors = [color, color.WithAlpha(0)];
            using var shader = SkShaders.RadialGradient(SkPoint.Make(64, 64), 100, colors, default, SkTileMode.Clamp);
            paint.Shader = shader;
            canvas.DrawCircle(64, 64, 100, paint);
            canvas.Translate(64, 64);
        }
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static void skcanvas_star(SkCanvas canvas)
    {
        const float scale = 256.0f;
        const float R = 0.45f * scale;
        const float TAU = 6.2831853f;
        using var path = new SkPathBuilder();
        path.MoveTo(R, 0.0f);
        for (var i = 1; i < 7; ++i)
        {
            var theta = 3 * i * TAU / 7;
            path.LineTo(R * MathF.Cos(theta), R * MathF.Sin(theta));
        }
        path.Close();
        using var p = new SkPaint { AntiAlias = true };
        canvas.Clear(SkColors.White);
        canvas.Translate(0.5f * scale, 0.5f * scale);
        using var star = path.Detach();
        canvas.DrawPath(star, p);
    }

    [Fiddle(256, 256)]
    static void skcanvas_paint(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.White);

        using var paint = new SkPaint { StrokeWidth = 4, Color = SkColors.Red };
        paint.SetStyle(SkPaint.Style.Stroke);

        var rect = SkRect.MakeXYWH(50, 50, 40, 60);
        canvas.DrawRect(rect, paint);

        var oval = SkRRect.Create();
        oval.SetOval(rect);
        oval.Offset(40, 60);
        paint.Color = SkColors.Blue;
        canvas.DrawRRect(oval, paint);

        paint.Color = SkColors.Cyan;
        canvas.DrawCircle(180, 50, 25, paint);

        rect.Offset(80, 0);
        paint.Color = SkColors.Yellow;
        canvas.DrawRoundRect(rect, 10, 10, paint);

        using var builder = new SkPathBuilder();
        using var path = builder.CubicTo(768, 0, -512, 256, 256, 256).Detach();
        paint.Color = SkColors.Green;
        canvas.DrawPath(path, paint);

        var sampling = new SkSamplingOptions();
        canvas.DrawImage(Fiddle.Image, 128, 128, sampling, paint);

        var rect2 = SkRect.MakeXYWH(0, 0, 40, 60);
        canvas.DrawImageRect(Fiddle.Image, rect2, sampling, paint);

        using var paint2 = new SkPaint();
        using var font = Fiddle.Font(18);
        using var text = SkTextBlob.MakeFromString("Hello, Skia!", font);
        canvas.DrawTextBlob(text, 50, 25, paint2);
    }

    [Fiddle(256, 160)]
    static void State_Stack_a(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        canvas.Save();
        canvas.ClipRect(SkRect.MakeWH(100, 100));
        canvas.Clear(SkColors.Red);
        canvas.Save();
        canvas.ClipRect(SkRect.MakeWH(50, 150));
        canvas.Clear(SkColors.Blue);
        canvas.Restore();
        canvas.DrawLine(20, 20, 150, 150, paint);
        canvas.Restore();
        canvas.DrawLine(150, 20, 50, 120, paint);
    }

    [Fiddle(256, 256)]
    static void skcanvas_square(SkCanvas canvas)
    {
        canvas.Save();
        canvas.Translate(128, 128);
        canvas.Rotate(45);
        var rect = SkRect.MakeXYWH(-90.5f, -90.5f, 181.0f, 181.0f);
        using var paint = new SkPaint { Color = SkColors.Blue };
        canvas.DrawRect(rect, paint);
        canvas.Restore();
    }

    [Fiddle(256, 128)]
    static void State_Stack_b(SkCanvas canvas)
    {
        canvas.ClipRect(SkRect.MakeWH(100, 100));
        canvas.Clear(SkColors.Red);
        canvas.Scale(.5f, .5f);
        canvas.ClipRect(SkRect.MakeWH(100, 100));
        canvas.Clear(SkColors.Blue);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawVertices(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        ReadOnlySpan<SkPoint> points = [SkPoint.Make(0, 0), SkPoint.Make(250, 0), SkPoint.Make(100, 100), SkPoint.Make(0, 250)];
        ReadOnlySpan<SkColor> colors = [SkColors.Red, SkColors.Blue, SkColors.Yellow, SkColors.Cyan];
        using var vertices = SkVertices.MakeCopy(SkVertices.VertexMode.TriangleFan, points, [], colors);
        canvas.DrawVertices(vertices, SkBlendMode.Dst, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_drawVertices_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        ReadOnlySpan<SkPoint> points = [SkPoint.Make(0, 0), SkPoint.Make(250, 0), SkPoint.Make(100, 100), SkPoint.Make(0, 250)];
        ReadOnlySpan<SkPoint> texs = [SkPoint.Make(0, 0), SkPoint.Make(0, 250), SkPoint.Make(250, 250), SkPoint.Make(250, 0)];
        ReadOnlySpan<SkColor> colors = [SkColors.Red, SkColors.Blue, SkColors.Yellow, SkColors.Cyan];
        Span<SkColor4f> c4 = stackalloc SkColor4f[4];
        for (var i = 0; i < 4; i++)
            c4[i] = SkColor4f.FromColor(colors[i]);
        using var shader = SkShaders.LinearGradient(points[0], points[1], c4, [], SkTileMode.Clamp);
        paint.Shader = shader;
        using var vertices = SkVertices.MakeCopy(SkVertices.VertexMode.TriangleFan, points, texs, colors);
        canvas.DrawVertices(vertices, SkBlendMode.Darken, paint);
    }

    [Fiddle(256, 256)]
    static void Canvas_getContext(SkCanvas canvas)
    {
        if (canvas.RecordingContext is { } context)
        {
            if (context.AsDirectContext() != null)
                canvas.Clear(SkColors.Red);
            else
                canvas.Clear(SkColors.Green);
        }
        else
        {
            canvas.Clear(SkColors.Blue);
        }
    }
}
