// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace NSkia.Examples;

static class GeometryFiddles
{
    static SkPoint P(float x, float y) => new() { X = x, Y = y };

    static SkIPoint IP(int x, int y) => new() { X = x, Y = y };

    static SkRect R(float l, float t, float r, float b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    static SkIRect IR(int l, int t, int r, int b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    static SkPoint[] Star13() =>
    [
        P(3, 1), P(4, 2), P(5, 1), P(7, 3),
        P(6, 4), P(7, 5), P(5, 7),
        P(4, 6), P(3, 7), P(1, 5),
        P(2, 4), P(1, 3), P(3, 1),
    ];

    static void DrawLines(SkCanvas canvas, ReadOnlySpan<SkIPoint> pts, SkPaint paint)
    {
        for (int i = 0; i < pts.Length - 1; ++i)
        {
            SkPoint p0 = default, p1 = default;
            p0.Iset(pts[i]);
            p1.Iset(pts[i + 1]);
            canvas.DrawLine(p0, p1, paint);
        }
    }

    [Fiddle(256, 64)]
    static void IPoint_addto_operator(SkCanvas canvas)
    {
        SkIPoint[] points = [IP(3, 1), IP(4, 2), IP(5, 1), IP(7, 3)];
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(30, 15);
        DrawLines(canvas, points, paint);
        points[1] += IP(1, 1);
        points[2] += IP(-1, -1);
        paint.Color = SkColors.Red;
        DrawLines(canvas, points, paint);
    }

    [Fiddle(256, 256)]
    static void homogeneous(SkCanvas canvas)
    {
        SkPoint3[] src =
        [
            SkPoint3.Make(3, 3, 1), SkPoint3.Make(8, 2, 2), SkPoint3.Make(5, 0, 4), SkPoint3.Make(0, 1, 3),
            SkPoint3.Make(3, 7, 1), SkPoint3.Make(8, 6, 2), SkPoint3.Make(5, 4, 4), SkPoint3.Make(0, 5, 3),
        ];
        int[] lines = [0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4, 0, 4, 1, 5, 2, 6, 3, 7];
        void Debugster(SkPoint3[] src)
        {
            for (int i = 0; i < lines.Length; i += 2)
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

    [Fiddle(256, 64)]
    static void IPoint_subtractfrom_operator(SkCanvas canvas)
    {
        SkIPoint[] points = [IP(3, 1), IP(4, 2), IP(5, 1), IP(7, 3)];
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(30, 15);
        DrawLines(canvas, points, paint);
        points[1] -= IP(1, 1);
        points[2] -= IP(-1, -1);
        paint.Color = SkColors.Red;
        DrawLines(canvas, points, paint);
    }

    [Fiddle(256, 128)]
    static void IPoint_add_operator(SkCanvas canvas)
    {
        SkIPoint[] points = [IP(3, 1), IP(4, 2), IP(5, 1), IP(7, 3)];
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(30, 15);
        DrawLines(canvas, points, paint);
        var mod = IP(4, 1);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = points[i] + mod;
            mod.X -= 1;
            mod.Y += 1;
        }
        paint.Color = SkColors.Red;
        DrawLines(canvas, points, paint);
    }

    static void PaintOctopus(float x, float y, int sizeBase, SkColor color, SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.Color = color;
        int radius = 3 * sizeBase;
        canvas.DrawCircle(x, y, radius, paint);
        for (int leg = 0; leg < 8; ++leg)
        {
            canvas.DrawCircle(x - radius + (2 * radius / 7.5f * leg),
                              y + radius - MathF.Pow(Math.Abs(4 - leg), 2), sizeBase / 2 + 2, paint);
        }
        paint.Color = SkColor.FromRgb((byte)Math.Min(255, color.R + 20),
                                      (byte)Math.Min(255, color.G + 20),
                                      (byte)Math.Min(255, color.B + 20));
        canvas.DrawCircle(x - sizeBase, y + sizeBase, sizeBase / 2, paint);
        canvas.DrawCircle(x + sizeBase, y + sizeBase, sizeBase / 2, paint);
    }

    [Fiddle(256, 256)]
    static void Octopus_Generator(SkCanvas canvas)
    {
        var rng = new Random(0);
        float RandScalar(float min, float max) => min + (float)rng.NextDouble() * (max - min);
        SkColor RandOpaqueColor() => (uint)rng.Next(0, 0x1000000) | 0xFF000000;

        const int numOctopods = 400;
        for (int i = 0; i < numOctopods; ++i)
        {
            PaintOctopus(RandScalar(0, 256), RandScalar(0, 256),
                         (int)RandScalar(6, 12), RandOpaqueColor(), canvas);
        }
    }

    [Fiddle(256, 160)]
    static void Cubic(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        SkPoint[] cubicPts = [P(20, 150), P(90, 10), P(160, 150), P(230, 10)];
        uint[] colors = [0xff88ff00, 0xff0088bb, 0xff6600cc, 0xffbb3377];
        for (int i = 0; i < colors.Length; ++i)
        {
            paint.Color = 0x7fffffff & colors[i];
            paint.StrokeWidth = 1;
            for (int j = 0; j < 3; ++j)
            {
                canvas.DrawLine(cubicPts[j], cubicPts[j + 1], paint);
            }
            using var path = new SkPathBuilder()
                .MoveTo(cubicPts[0])
                .CubicTo(cubicPts[1], cubicPts[2], cubicPts[3])
                .Detach();
            paint.StrokeWidth = 3;
            paint.Color = colors[i];
            canvas.DrawPath(path, paint);
            cubicPts[1].Y += 30;
            cubicPts[2].X += 30;
        }
    }

    [Fiddle(256, 128)]
    static void measure_text_bounds(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        using var font = new SkFont(Fiddle.Typeface, 64, 1.25f, -0.25f);

        float x = 32.0f;
        float y = 88.0f;
        const string text = "Skia";

        var bounds = new SkRect();
        font.MeasureText("Skia"u8, SkTextEncoding.UTF8, ref bounds);

        canvas.DrawRect(bounds.MakeOffset(x, y), paint);

        paint.Color = SkColors.White;
        canvas.DrawString(text, x, y, font, paint);
    }

    [Fiddle(256, 256)]
    static void Point_scale(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint point = P(40, -15), scaled = default;
        var origin = P(30, 110);
        foreach (var scale in new[] { 1, 2, 3, 5 })
        {
            paint.StrokeWidth = scale * 5;
            paint.SetARGB(0x7f, 0x9f, 0xbf, (uint)(0x33 * scale));
            point.Scale(scale, ref scaled);
            canvas.DrawLine(origin, origin + scaled, paint);
        }
    }

    [Fiddle(256, 256)]
    static void Point_scale_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var point = P(40, -15);
        var origin = P(30, 110);
        foreach (var scale in new[] { 1, 2, 3, 5 })
        {
            paint.StrokeWidth = scale * 5;
            paint.SetARGB(0x7f, 0x9f, 0xbf, (uint)(0x33 * scale));
            point.Scale(scale);
            canvas.DrawLine(origin, origin + point, paint);
        }
    }

    [Fiddle(256, 256)]
    static void Octopus_Generator_Animated(SkCanvas canvas)
    {
        const double frame = 0.5;
        var rng = new Random(0);
        float RandScalar(float min, float max) => min + (float)rng.NextDouble() * (max - min);
        int RandInt(int min, int max) => rng.Next(min, max + 1);
        SkColor RandOpaqueColor() => (uint)rng.Next(0, 0x1000000) | 0xFF000000;

        const int numOctopods = 20;
        for (int i = 0; i < numOctopods; ++i)
        {
            float x = RandScalar(0, 256);
            float y = RandScalar(0, 256);
            int s = RandInt(6, 12);
            var c = RandOpaqueColor();
            float radius = RandScalar(0, 40);
            float angle = (RandScalar(0, 1) + (float)frame) * 6.28319f;
            x += radius * MathF.Cos(angle);
            y += radius * MathF.Sin(angle);
            PaintOctopus(x, y, s, c, canvas);
        }
    }

    [Fiddle(256, 256)]
    static void Point_Offset_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        SkPoint.Offset(points, 1, 9);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 90)]
    static void Region_translate(SkCanvas canvas)
    {
        using var test = new SkRegion();
        SkIRect[] rects = [IR(40, 20, 50, 30), IR(70, 40, 80, 50), IR(60, 10, 70, 20)];
        test.SetRects(rects);
        using var paint = new SkPaint();
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Green, SkColors.Magenta })
        {
            paint.Color = color;
            canvas.DrawRegion(test, paint);
            test.Translate(10, 10);
        }
    }

    [Fiddle(256, 110)]
    static void Quad_a(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        SkPoint[] quadPts = [P(20, 90), P(120, 10), P(220, 90)];
        canvas.DrawLine(quadPts[0], quadPts[1], paint);
        canvas.DrawLine(quadPts[1], quadPts[2], paint);
        using var path = new SkPathBuilder()
            .MoveTo(quadPts[0])
            .QuadTo(quadPts[1], quadPts[2])
            .Detach();
        paint.StrokeWidth = 3;
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 110)]
    static void RRect_copy_operator(SkCanvas canvas)
    {
        var rrect = SkRRect.MakeRect(R(40, 40, 100, 70));
        var rrect2 = rrect;
        rrect2.Inset(-20, -20);
        using var p = new SkPaint();
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawRRect(rrect, p);
        canvas.DrawRRect(rrect2, p);
    }

    [Fiddle(256, 60)]
    static void RRect_copy_const_SkRRect(SkCanvas canvas)
    {
        var rrect = SkRRect.MakeRect(R(10, 10, 100, 50));
        var rrect2 = rrect;
        rrect2.Inset(20, 20);
        using var p = new SkPaint();
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawRRect(rrect, p);
        canvas.DrawRRect(rrect2, p);
    }

    [Fiddle(256, 60)]
    static void RRect_empty_constructor(SkCanvas canvas)
    {
        var rrect = SkRRect.Create();
        using var p = new SkPaint();
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 10;
        canvas.DrawRRect(rrect, p);
        rrect.Rect = R(10, 10, 100, 50);
        canvas.DrawRRect(rrect, p);
    }

    [Fiddle(256, 70)]
    static void RRect_MakeRectXY(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRectXY(R(30, 10, 100, 60), 20, 20);
        canvas.DrawRRect(rrect, paint);
        rrect.Rect = rrect.Bounds;
        paint.Color = SkColors.Blue;
        paint.SetBlendMode(SkBlendMode.Modulate);
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 128)]
    static void Point_multiply_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(15, 10);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = points[i] * 1.5f;
        }
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 128)]
    static void RRect_setRectRadii(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Square;
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var effect = SkDashPathEffect.Make([5, 21.75f], 0);
        paint.PathEffect = effect;
        var rrect = new SkRRect();
        SkPoint[] corners = [P(15, 17), P(17, 19), P(19, 15), P(15, 15)];
        rrect.SetRectRadii(R(20, 20, 100, 100), corners);
        var path = SkPath.RRect(rrect, SkPathDirection.CW);
        canvas.DrawPath(path, paint);
        path = SkPath.RRect(rrect, SkPathDirection.CCW, 1);
        canvas.Translate(120, 0);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 128)]
    static void Point_multiplyby_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(15, 10);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] *= 2;
        }
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 90)]
    static void RRect_setRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRect(R(30, 10, 100, 60));
        canvas.DrawRRect(rrect, paint);
        rrect.Rect = R(60, 30, 120, 80);
        paint.Color = SkColors.Blue;
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 256)]
    static void incomplete(SkCanvas canvas)
    {
    }

    [Fiddle(256, 160)]
    static void Point_setLength_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint[] points = [P(60, -110), P(90, 10), P(120, -110), P(180, -50)];
        var origin = P(0, 0);
        canvas.Translate(30, 140);
        foreach (var point in points)
        {
            paint.StrokeWidth = 1;
            paint.Color = SkColors.Black;
            canvas.DrawLine(origin, point, paint);
            var normal = new SkPoint();
            normal.SetLength(point.X, point.Y, 100);
            paint.StrokeWidth = 10;
            paint.Color = 0x3fbf4512;
            canvas.DrawLine(origin, normal, paint);
        }
    }

    [Fiddle(256, 160)]
    static void Point_setLength(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint[] points = [P(60, -110), P(90, 10), P(120, -110), P(180, -50)];
        var origin = P(0, 0);
        canvas.Translate(30, 140);
        foreach (var point in points)
        {
            paint.StrokeWidth = 1;
            paint.Color = SkColors.Black;
            canvas.DrawLine(origin, point, paint);
            var normal = point;
            normal.SetLength(100);
            paint.StrokeWidth = 10;
            paint.Color = 0x3f45bf12;
            canvas.DrawLine(origin, normal, paint);
        }
    }

    [Fiddle(256, 100)]
    static void Region_readFromMemory(SkCanvas canvas)
    {
        using var region = new SkRegion(IR(20, 20, 80, 80));
        var size = region.WriteToMemory(0);
        using var data = SkData.MakeUninitialized(size)!;
        region.WriteToMemory(data.WritableData());
        using var copy = new SkRegion();
        copy.ReadFromMemory(data.ByteSpan);
        using var paint = new SkPaint();
        canvas.DrawRegion(copy, paint);
    }

    [Fiddle(256, 256)]
    static void RRect_offset(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(100, 20, 140, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect.Offset(3, 3);
        }
    }

    [Fiddle(256, 256)]
    static void Point_subtract_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        points[1] += points[0] - points[2];
        points[2] -= points[3] - points[5];
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 64)]
    static void IPoint_subtract_operator(SkCanvas canvas)
    {
        SkIPoint[] points = [IP(3, 1), IP(4, 2), IP(5, 1), IP(7, 3)];
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.Scale(30, 15);
        DrawLines(canvas, points, paint);
        points[1] += points[0] - points[3];
        points[2] -= points[1] - points[0];
        paint.Color = SkColors.Red;
        DrawLines(canvas, points, paint);
    }

    [Fiddle(256, 70)]
    static void RRect_MakeRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRect(R(30, 10, 100, 60));
        canvas.DrawRRect(rrect, paint);
        rrect.SetOval(rrect.Bounds);
        paint.Color = SkColors.Blue;
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 100)]
    static void Region_getBoundaryPath(SkCanvas canvas)
    {
        using var region = new SkRegion();
        region.SetRect(IR(10, 20, 90, 60));
        region.ApplyOp(IR(30, 40, 60, 80), SkRegion.Op.XOR);
        using var paint = new SkPaint();
        canvas.DrawRegion(region, paint);
        using var path = region.GetBoundaryPath();
        using var offset = path.MakeOffset(100, 0);
        canvas.DrawPath(offset, paint);
    }

    [Fiddle(256, 70)]
    static void Region_setRects(SkCanvas canvas)
    {
        SkIRect[] rects = [IR(10, 10, 40, 40), IR(20, 20, 50, 50), IR(30, 30, 60, 60)];
        using var region = new SkRegion();
        region.SetRects(rects);
        using var paint = new SkPaint();
        canvas.DrawRegion(region, paint);
        region.SetEmpty();
        foreach (var add in rects)
        {
            region.ApplyOp(add, SkRegion.Op.Union);
        }
        region.Translate(100, 0);
        canvas.DrawRegion(region, paint);
    }

    [Fiddle(256, 256)]
    static void shapes_with_motion(SkCanvas canvas)
    {
        const double frame = 0.5;
        float p = 0.5f * (1 - MathF.Cos(6.28318548f * (float)frame));
        canvas.DrawColor(SkColors.White);

        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Fill);
        paint.AntiAlias = true;
        paint.StrokeWidth = 4;
        paint.Color = 0xffFE938C;

        var rect = SkRect.MakeXYWH(10, 10, 100, 160);
        canvas.DrawRect(rect, paint);

        var oval = new SkRRect();
        oval.SetOval(rect);
        oval.Offset(40, p * 80);
        paint.Color = 0xffE6B89C;
        canvas.DrawRRect(oval, paint);

        paint.Color = 0xff9CAFB7;
        canvas.DrawCircle(180 * p, 50, 25, paint);

        rect.Offset(80, 50);
        paint.Color = 0xff4281A4;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRoundRect(rect, 10, 10, paint);
    }

    [Fiddle(256, 256)]
    static void Region_translate_2(SkCanvas canvas)
    {
        using var test = new SkRegion();
        SkIRect[] rects = [IR(40, 20, 50, 30), IR(70, 40, 80, 50), IR(60, 10, 70, 20)];
        test.SetRects(rects);
        using var paint = new SkPaint();
        foreach (var color in new[] { SkColors.Red, SkColors.Blue, SkColors.Green, SkColors.Magenta })
        {
            paint.Color = color;
            canvas.DrawRegion(test, paint);
            using var second = new SkRegion();
            test.Translate(10, test.Bounds.Bottom, second);
            test.ApplyOp(second, SkRegion.Op.XOR);
            test.Translate(30, 0);
        }
    }

    static void DrawCornerLines(SkCanvas canvas, in SkRRect rrect, SkPaint paint)
    {
        var r = rrect.Bounds;
        canvas.DrawLine(r.Left, r.Top + rrect.Radii(SkRRect.Corner.UpperLeft).Y,
                        r.Right, r.Top + rrect.Radii(SkRRect.Corner.UpperRight).Y, paint);
        canvas.DrawLine(r.Left, r.Bottom - rrect.Radii(SkRRect.Corner.LowerLeft).Y,
                        r.Right, r.Bottom - rrect.Radii(SkRRect.Corner.LowerRight).Y, paint);
        canvas.DrawLine(r.Left + rrect.Radii(SkRRect.Corner.UpperLeft).X, r.Top,
                        r.Left + rrect.Radii(SkRRect.Corner.LowerLeft).X, r.Bottom, paint);
        canvas.DrawLine(r.Right - rrect.Radii(SkRRect.Corner.UpperRight).X, r.Top,
                        r.Right - rrect.Radii(SkRRect.Corner.LowerRight).X, r.Bottom, paint);
    }

    [Fiddle(256, 70)]
    static void RRect_Corner(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var rrect = new SkRRect();
        SkPoint[] corners = [P(25, 17), P(17, 19), P(19, 15), P(15, 15)];
        rrect.SetRectRadii(R(30, 10, 100, 60), corners);
        canvas.DrawRRect(rrect, paint);
        paint.Color = SkColors.White;
        DrawCornerLines(canvas, rrect, paint);
    }

    [Fiddle(256, 80)]
    static void RRect_setEmpty(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRect(R(30, 10, 100, 60));
        canvas.DrawRRect(rrect, paint);
        rrect.SetEmpty();
        paint.Color = SkColors.Blue;
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 70)]
    static void RRect_setRectXY(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRectXY(R(30, 10, 100, 60), 20, 20);
        canvas.DrawRRect(rrect, paint);
        rrect.SetRectXY(rrect.Bounds, 5, 5);
        paint.Color = SkColors.White;
        paint.SetBlendMode(SkBlendMode.Exclusion);
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 256)]
    static void RRect_inset_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(10, 20, 180, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect.Inset(3, 3);
        }
    }

    [Fiddle(256, 256)]
    static void RRect_outset(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(100, 20, 140, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect.Outset(-3, 3, ref rrect);
        }
    }

    [Fiddle(256, 70)]
    static void RRect_MakeOval(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeOval(R(30, 10, 100, 60));
        canvas.DrawRRect(rrect, paint);
        rrect.Rect = rrect.Bounds;
        paint.Color = SkColors.Blue;
        paint.SetBlendMode(SkBlendMode.Difference);
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 70)]
    static void RRect_setNinePatch(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var rrect = new SkRRect();
        rrect.SetNinePatch(R(30, 10, 100, 60), 10, 20, 20, 10);
        canvas.DrawRRect(rrect, paint);
        paint.Color = SkColors.White;
        DrawCornerLines(canvas, rrect, paint);
    }

    [Fiddle(256, 256)]
    static void mapradius(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var matrix = SkMatrix.Create();
        var center = P(128, 103);
        matrix.SetScale(2, .5f, center.X, center.Y);
        matrix.PostRotate(45, center.X, center.Y);
        const float circleRadius = 60;
        float mappedRadius = matrix.MapRadius(circleRadius);
        var minorAxis = matrix.MapVector(P(0, circleRadius));
        var majorAxis = matrix.MapVector(P(circleRadius, 0));
        paint.Color = SkColors.Red;
        canvas.DrawLine(40, 240, 40 + minorAxis.Length(), 240, paint);
        canvas.DrawLine(42 + minorAxis.Length(), 240, 42 + minorAxis.Length() + majorAxis.Length(),
                        240, paint);
        paint.Color = SkColors.Black;
        canvas.DrawLine(center.X, center.Y, center.X + mappedRadius, center.Y, paint);
        canvas.DrawLine(center.X, center.Y, center.X, center.Y + mappedRadius, paint);
        canvas.DrawLine(40, 220, 40 + mappedRadius, 220, paint);
        canvas.DrawLine(42 + mappedRadius, 220, 42 + mappedRadius * 2, 220, paint);
        canvas.Concat(matrix);
        canvas.DrawCircle(center.X, center.Y, circleRadius, paint);
        paint.Color = SkColors.Red;
        canvas.DrawLine(center.X, center.Y, center.X + circleRadius, center.Y, paint);
        canvas.DrawLine(center.X, center.Y, center.X, center.Y + circleRadius, paint);
    }

    [Fiddle(256, 256)]
    static void shapes(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.White);

        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Fill);
        paint.AntiAlias = true;
        paint.StrokeWidth = 4;
        paint.Color = 0xff4285F4;

        var rect = SkRect.MakeXYWH(10, 10, 100, 160);
        canvas.DrawRect(rect, paint);

        var oval = new SkRRect();
        oval.SetOval(rect);
        oval.Offset(40, 80);
        paint.Color = 0xffDB4437;
        canvas.DrawRRect(oval, paint);

        paint.Color = 0xff0F9D58;
        canvas.DrawCircle(180, 50, 25, paint);

        rect.Offset(80, 50);
        paint.Color = 0xffF4B400;
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawRoundRect(rect, 10, 10, paint);
    }

    [Fiddle(256, 256)]
    static void Point_Offset(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        SkPoint.Offset(points, P(1, 9));
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 128)]
    static void Point_addto_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        points[1] += P(1, 1);
        points[2] += P(-1, -1);
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 256)]
    static void Point_normalize_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint[][] lines = [[P(30, 110), P(190, 30)],
                             [P(120, 140), P(30, 220)]];
        foreach (var line in lines)
        {
            canvas.DrawLine(line[0], line[1], paint);
            var vector = line[1] - line[0];
            if (vector.Normalize())
            {
                var rotate90 = P(-vector.Y, vector.X);
                rotate90 *= 10.0f;
                canvas.DrawLine(line[0] - rotate90, line[0] + rotate90, paint);
                canvas.DrawLine(line[1] - rotate90, line[1] + rotate90, paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Point_add_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        var mod = P(1, 1);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = points[i] + mod;
            mod.X *= 1.1f;
            mod.Y += .2f;
        }
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 128)]
    static void Point_subtractfrom_operator(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        points[1] -= P(1, 1);
        points[2] -= P(-1, -1);
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 256)]
    static void Point_setNormalize(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint[] points = [P(60, -110), P(90, 10), P(120, -110), P(180, -50)];
        var origin = P(0, 0);
        canvas.Translate(30, 140);
        foreach (var point in points)
        {
            paint.StrokeWidth = 1;
            paint.Color = SkColors.Black;
            canvas.DrawLine(origin, point, paint);
            var normal = new SkPoint();
            normal.SetNormalize(point.X, point.Y);
            normal *= 100;
            paint.StrokeWidth = 10;
            paint.Color = 0x3f4512bf;
            canvas.DrawLine(origin, normal, paint);
        }
    }

    [Fiddle(256, 128)]
    static void Point_offset_3(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var points = Star13();
        canvas.Scale(30, 15);
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
        points[1].Offset(1, 1);
        paint.Color = SkColors.Red;
        canvas.DrawPoints(SkCanvas.PointMode.Polygon, points, paint);
    }

    [Fiddle(256, 256)]
    static void RRect_makeOffset(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(100, 20, 140, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect = rrect.MakeOffset(-3, 3);
        }
    }

    [Fiddle(256, 160)]
    static void Quad_b(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        SkPoint[] quadPts = [P(20, 150), P(120, 10), P(220, 150)];
        uint[] colors = [0xff88ff00, 0xff0088bb, 0xff6600cc, 0xffbb3377];
        for (int i = 0; i < colors.Length; ++i)
        {
            paint.Color = 0x7fffffff & colors[i];
            paint.StrokeWidth = 1;
            canvas.DrawLine(quadPts[0], quadPts[1], paint);
            canvas.DrawLine(quadPts[1], quadPts[2], paint);
            using var path = new SkPathBuilder()
                .MoveTo(quadPts[0])
                .QuadTo(quadPts[1], quadPts[2])
                .Detach();
            paint.StrokeWidth = 3;
            paint.Color = colors[i];
            canvas.DrawPath(path, paint);
            quadPts[1].Y += 30;
        }
    }

    [Fiddle(256, 256)]
    static void RRect_inset(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(100, 20, 140, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect.Inset(-3, 3, ref rrect);
        }
    }

    [Fiddle(256, 70)]
    static void RRect_setOval(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRectXY(R(30, 10, 100, 60), 20, 20);
        canvas.DrawRRect(rrect, paint);
        rrect.SetOval(rrect.Bounds);
        paint.Color = SkColors.White;
        paint.SetBlendMode(SkBlendMode.Exclusion);
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 120)]
    static void RRect_getBounds(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        var rrect = SkRRect.MakeRectXY(R(20, 20, 220, 100), 15, 15);
        canvas.DrawRRect(rrect, paint);
        paint.Color = SkColors.White;
        rrect = SkRRect.MakeOval(rrect.Bounds);
        canvas.DrawRRect(rrect, paint);
    }

    [Fiddle(256, 256)]
    static void RRect_outset_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var rrect = SkRRect.MakeRectXY(R(100, 20, 140, 220), 50, 100);
        for (int index = 0; index < 25; ++index)
        {
            canvas.DrawRRect(rrect, paint);
            rrect.Outset(3, 3);
        }
    }

    [Fiddle(256, 256)]
    static void weird_RRect_bug(SkCanvas canvas)
    {
        canvas.Clear(SkColors.White);

        using var p = new SkPaint();
        p.AntiAlias = false;
        p.StrokeWidth = 3;
        p.SetStyle(SkPaint.Style.Stroke);

        var r = SkRect.MakeXYWH(20, 20, 20, 20);

        var rr = SkRRect.MakeRectXY(r, 5, 5);

        canvas.DrawRRect(rr, p);
    }
}
