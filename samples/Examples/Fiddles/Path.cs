// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
using System.Globalization;

namespace Avalonia.NSkia.Examples;

static class PathFiddles
{
    static SkPoint P(float x, float y) => new() { X = x, Y = y };

    static SkRect R(float l, float t, float r, float b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    static SkPath Star()
    {
        const float R = 115.2f, C = 128.0f;
        using var path = new SkPathBuilder();
        path.MoveTo(C + R, C);
        for (int i = 1; i < 8; ++i)
        {
            float a = 2.6927937f * i;
            path.LineTo(C + R * MathF.Cos(a), C + R * MathF.Sin(a));
        }
        return path.Detach();
    }

    static float DegreesToRadians(float degrees) => degrees * (MathF.PI / 180);

    [Fiddle(256, 256)]
    static void bezier_curves(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.White);

        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 8;
        paint.Color = 0xff4285F4;
        paint.AntiAlias = true;
        paint.StrokeCap = SkPaint.Cap.Round;

        using var path = new SkPathBuilder();
        path.MoveTo(10, 10);
        path.QuadTo(256, 64, 128, 128);
        path.QuadTo(10, 192, 250, 250);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 256)]
    static void cubics_are_horrible(SkCanvas canvas)
    {
        canvas.Scale(0.4f, 0.4f);
        canvas.Translate(175, 175);

        using var p = new SkPaint();
        p.Color = SkColors.Black;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 400;

        var p1 = SkPoint.Make(60, -40);
        var p2 = SkPoint.Make(120, 150);
        var p3 = SkPoint.Make(180, 60);

        using var path = new SkPathBuilder()
            .MoveTo(20, 60)
            .CubicTo(p1, p2, p3)
            .Detach();

        using var fillpath = SkPathUtils.FillPathWithPaint(path, p);
        using var fillp = new SkPaint();
        fillp.Color = SkColors.Magenta;
        fillp.AntiAlias = true;
        fillp.SetStyle(SkPaint.Style.Stroke);
        fillp.StrokeWidth = 0;

        canvas.DrawPath(path, p);
        canvas.DrawPath(fillpath, fillp);
    }

    [Fiddle(256, 256)]
    static void convex_overstroke_linear_approx_curve(SkCanvas canvas)
    {
        const float SCALE = 1;
        const int WIDTH = 150;

        const float PI = 3.1415926f;

        canvas.Scale(SCALE, SCALE);
        canvas.Translate(50, 50);

        var p1 = SkPoint.Make(50, 50);
        var p2 = SkPoint.Make(80, 50);

        var points = new SkPoint[10];

        for (int i = 0; i < 10; i++)
        {
            points[i] = SkPoint.Make(65 + 15 * MathF.Cos(i * PI / 10), 50 - 15 * MathF.Sin(i * PI / 10));
        }

        using var builder = new SkPathBuilder();
        builder.MoveTo(p1);
        builder.LineTo(p2);

        for (int i = 0; i < 10; i++)
        {
            builder.LineTo(points[i]);
        }
        builder.LineTo(p1);
        using var path = builder.Detach();

        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = WIDTH;

        canvas.DrawPath(path, p);

        using var fillpath = SkPathUtils.FillPathWithPaint(path, p);

        using var fillp = new SkPaint();
        fillp.Color = SkColors.Black;
        fillp.AntiAlias = true;
        fillp.SetStyle(SkPaint.Style.Stroke);
        fillp.StrokeWidth = 1;

        canvas.DrawPath(fillpath, fillp);
    }

    [Fiddle(256, 256)]
    static void drawarcs(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 8;

        var rng = new Random(0);
        float RandScalar(float min, float max) => min + (float)rng.NextDouble() * (max - min);
        SkColor RandOpaqueColor() => (uint)rng.Next(0, 0x1000000) | 0xFF000000;

        for (int i = 0; i < 100; ++i)
        {
            float x = RandScalar(0, 200);
            float y = RandScalar(0, 200);

            using var path = new SkPathBuilder()
                .AddArc(SkRect.MakeXYWH(x, y, 70, 70), RandScalar(0, 360), RandScalar(0, 360))
                .Detach();
            paint.Color = RandOpaqueColor();
            canvas.DrawPath(path, paint);
        }
    }

    [Fiddle(256, 128)]
    static void fivearcs(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));
        using var ovalPaint = new SkPaint();
        ovalPaint.AntiAlias = true;
        ovalPaint.SetStyle(SkPaint.Style.Stroke);
        using var arcPaint = ovalPaint.Clone();
        arcPaint.StrokeWidth = 5;
        arcPaint.Color = SkColors.Blue;
        var oval = R(8, 8, 56, 56);

        canvas.DrawOval(oval, ovalPaint);
        var arcPath = new SkPathBuilder().ArcTo(oval, 0, 90, false).Detach();
        canvas.DrawPath(arcPath, arcPaint);

        canvas.Translate(64, 0);
        canvas.DrawOval(oval, ovalPaint);
        canvas.DrawArc(oval, 0, 90, false, arcPaint);

        canvas.Translate(64, 0);
        canvas.DrawOval(oval, ovalPaint);
        arcPath = new SkPathBuilder().AddArc(oval, 0, 90).Detach();
        canvas.DrawPath(arcPath, arcPaint);

        canvas.Translate(-96, 64);
        canvas.DrawOval(oval, ovalPaint);
        arcPath = new SkPathBuilder()
            .MoveTo(P(56, 32))
            .ArcTo(P(56, 56), P(32, 56), 24)
            .Detach();
        canvas.DrawPath(arcPath, arcPaint);

        canvas.Translate(64, 0);
        canvas.DrawOval(oval, ovalPaint);
        arcPath = new SkPathBuilder()
            .MoveTo(P(56, 32))
            .ArcTo(P(24, 24), 0, SkPathBuilder.ArcSize.Small, SkPathDirection.CW, P(32, 56))
            .Detach();
        canvas.DrawPath(arcPath, arcPaint);
    }

    [Fiddle(256, 192)]
    static void FillPathWithPaint(SkCanvas canvas)
    {
        using var strokePaint = new SkPaint();
        strokePaint.AntiAlias = true;
        strokePaint.SetStyle(SkPaint.Style.Stroke);
        strokePaint.StrokeWidth = .1f;
        var strokePath = new SkPathBuilder()
            .MoveTo(.08f, .08f)
            .QuadTo(.09f, .08f, .17f, .17f)
            .Detach();
        using var fillPath = new SkPathBuilder();
        using var outlinePaint = strokePaint.Clone();
        outlinePaint.StrokeWidth = 2;
        var scale = SkMatrix.Scale(300, 300);
        foreach (var precision in new[] { 0.01f, .1f, 1.0f, 10.0f, 100.0f })
        {
            SkPathUtils.FillPathWithPaint(strokePath, strokePaint, fillPath, null,
                                          SkMatrix.Scale(precision, precision));
            fillPath.Transform(scale);
            canvas.DrawPath(fillPath.Detach(), outlinePaint);
            canvas.Translate(60, 0);
            if (1.0f == precision) canvas.Translate(-180, 100);
        }
        strokePath = strokePath.MakeTransform(scale);
        strokePaint.StrokeWidth = 30;
        canvas.DrawPath(strokePath, strokePaint);
    }

    [Fiddle(256, 160)]
    static void Path_addPath_3(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        using var dest = new SkPathBuilder();
        using var path = SkPath.Oval(R(20, 20, 200, 120), SkPathDirection.CW, 1);
        for (int i = 0; i < 6; i++)
        {
            var matrix = new SkMatrix();
            matrix.Reset();
            matrix.PerspX = i / 400.0f;
            dest.AddPath(path, matrix);
        }
        canvas.DrawPath(dest.Detach(), paint);
    }

    [Fiddle(256, 80)]
    static void Path_addPath_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        using var dest = new SkPathBuilder();
        using var path = SkPath.Oval(R(-80, 20, 0, 60), SkPathDirection.CW, 1);
        for (int i = 0; i < 2; i++)
        {
            dest.AddPath(path, SkPath.AddPathMode.Extend);
            dest.Offset(100, 0);
        }
        canvas.DrawPath(dest.Detach(), paint);
    }

    [Fiddle(256, 160)]
    static void Path_ArcSize(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        foreach (var sweep in new[] { SkPathDirection.CW, SkPathDirection.CCW })
        {
            foreach (var arcSize in new[] { SkPathBuilder.ArcSize.Small, SkPathBuilder.ArcSize.Large })
            {
                using var path = new SkPathBuilder()
                    .MoveTo(P(120, 50))
                    .ArcTo(P(70, 40), 30, arcSize, sweep, P(156, 100))
                    .Detach();
                if (SkPathDirection.CCW == sweep && SkPathBuilder.ArcSize.Large == arcSize)
                {
                    paint.Color = SkColors.Blue;
                    paint.StrokeWidth = 3;
                }
                canvas.DrawPath(path, paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Path_quadTo_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.AntiAlias = true;
        using var path = new SkPathBuilder();
        SkPoint[] pts = [P(128, 10), P(10, 214), P(236, 214)];
        path.MoveTo(pts[1]);
        for (int i = 0; i < 3; ++i)
        {
            path.QuadTo(pts[i % 3], pts[(i + 2) % 3]);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(50, 50)]
    static void Path_setIsVolatile(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        var path = new SkPath();
        path.SetIsVolatile(true);
        path = new SkPathBuilder().LineTo(40, 40).Detach();
        canvas.DrawPath(path, paint);
        path = SkPath.Line(P(0, 40), P(40, 0));
        canvas.DrawPath(path, paint);
    }

    [Fiddle(400, 200)]
    static void maddash(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 380;

        using var effect = SkDashPathEffect.Make([2.5f, 10000], 0);
        p.PathEffect = effect;

        canvas.DrawCircle(0, 100, 200, p);
    }

    [Fiddle(256, 256)]
    static void Path_addArc(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        foreach (var start in new[] { 0, 90, 135, 180, 270 })
        {
            foreach (var sweep in new[] { -450.0f, -180.0f, -90.0f, 90.0f, 180.0f, 360.1f })
            {
                using var path = new SkPathBuilder()
                    .AddArc(R(10, 10, 35, 45), start, sweep)
                    .Detach();
                canvas.DrawPath(path, paint);
                canvas.Translate(252 / 6, 0);
            }
            canvas.Translate(-252, 255 / 5);
        }
    }

    [Fiddle(1000, 600)]
    static void pathops(SkCanvas canvas)
    {
        static void MakePaint(SkPaint paint, SkColor color)
        {
            paint.AntiAlias = true;
            paint.SetStyle(SkPaint.Style.Fill);
            paint.Color = color;
        }

        static SkColor Blend(SkColor one, SkColor two)
        {
            using var temp = new SkBitmap();
            temp.AllocN32Pixels(1, 1);
            using var canvas = new SkCanvas(temp);
            canvas.DrawColor(one);
            canvas.DrawColor(two);
            return temp.GetColor(0, 0);
        }

        using var fOnePaint = new SkPaint();
        using var fTwoPaint = new SkPaint();
        using var fOutlinePaint = new SkPaint();
        var fOpPaint = new SkPaint[SkPathOp.ReverseDifference - SkPathOp.Difference + 1];
        for (int i = 0; i < fOpPaint.Length; i++) fOpPaint[i] = new SkPaint();

        const uint oneColor = 0xFF8080FF;
        const uint twoColor = 0x807F1f1f;
        var blendColor = Blend(oneColor, twoColor);
        MakePaint(fOnePaint, oneColor);
        MakePaint(fTwoPaint, twoColor);
        MakePaint(fOpPaint[(int)SkPathOp.Difference], oneColor);
        MakePaint(fOpPaint[(int)SkPathOp.Intersect], blendColor);
        MakePaint(fOpPaint[(int)SkPathOp.Union], 0xFFc0FFc0);
        MakePaint(fOpPaint[(int)SkPathOp.ReverseDifference], twoColor);
        MakePaint(fOpPaint[(int)SkPathOp.XOR], 0xFFa0FFe0);
        MakePaint(fOutlinePaint, 0xFF000000);
        fOutlinePaint.SetStyle(SkPaint.Style.Stroke);

        int yPos = 0;
        for (int oneFill = 0; oneFill <= 1; ++oneFill)
        {
            var oneF = oneFill != 0 ? SkPathFillType.InverseEvenOdd : SkPathFillType.EvenOdd;
            for (int twoFill = 0; twoFill <= 1; ++twoFill)
            {
                var twoF = twoFill != 0 ? SkPathFillType.InverseEvenOdd : SkPathFillType.EvenOdd;
                using var one = new SkPathBuilder(oneF)
                    .MoveTo(10, 10)
                    .ConicTo(0, 90, 50, 50, 3)
                    .ConicTo(90, 0, 90, 90, 2)
                    .Close()
                    .Detach();

                using var two = SkPath.Rect(R(40, 40, 100, 100), twoF);
                canvas.Save();
                canvas.Translate(0, yPos);
                canvas.ClipRect(SkRect.MakeWH(110, 110), SkClipOp.Intersect, true);
                canvas.DrawPath(one, fOnePaint);
                canvas.DrawPath(one, fOutlinePaint);
                canvas.DrawPath(two, fTwoPaint);
                canvas.DrawPath(two, fOutlinePaint);
                canvas.Restore();
                int xPos = 150;
                for (var op = SkPathOp.Difference; op <= SkPathOp.ReverseDifference; ++op)
                {
                    using var result = SkPathOps.Op(one, two, op) ?? new SkPath();
                    canvas.Save();
                    canvas.Translate(xPos, yPos);
                    canvas.ClipRect(SkRect.MakeWH(110, 110), SkClipOp.Intersect, true);
                    canvas.DrawPath(result, fOpPaint[(int)op]);
                    canvas.DrawPath(result, fOutlinePaint);
                    canvas.Restore();
                    xPos += 150;
                }
                yPos += 150;
            }
        }
        foreach (var paint in fOpPaint) paint.Dispose();
    }

    [Fiddle(256, 64)]
    static void Path_setFillType(SkCanvas canvas)
    {
        using var path = new SkPath();
        path.FillType = SkPathFillType.InverseWinding;
        using var paint = new SkPaint();
        paint.Color = SkColors.Blue;
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Path_addRoundRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        foreach (var xradius in new[] { 0, 7, 13, 20 })
        {
            foreach (var yradius in new[] { 0, 9, 18, 40 })
            {
                using var path = SkPath.RRect(SkRRect.MakeRectXY(R(10, 10, 36, 46), xradius, yradius));
                var unused = new SkRect();
                paint.Color = path.IsRect(ref unused) ? SkColors.Red : path.IsOval(ref unused) ?
                              SkColors.Blue : path.IsConvex ? SkColors.Gray : SkColors.Green;
                canvas.DrawPath(path, paint);
                canvas.Translate(64, 0);
            }
            canvas.Translate(-256, 64);
        }
    }

    [Fiddle(256, 140)]
    static void Path_conservativelyContainsRect(SkCanvas canvas)
    {
        using var path = SkPath.RRect(R(10, 20, 54, 120), 10, 20);
        SkRect[] tests =
        [
            R(10, 40, 54, 80),
            R(25, 20, 39, 120),
            R(15, 25, 49, 115),
            R(13, 27, 51, 113),
        ];
        for (int i = 0; i < tests.Length; ++i)
        {
            using var paint = new SkPaint();
            paint.Color = SkColors.Red;
            canvas.DrawPath(path, paint);
            bool rectInPath = path.ConservativelyContainsRect(tests[i]);
            paint.Color = rectInPath ? SkColors.Blue : SkColors.Black;
            canvas.DrawRect(tests[i], paint);
            canvas.Translate(64, 0);
        }
    }

    [Fiddle(256, 256)]
    static void Path_isRRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var path = SkPath.RRect(SkRRect.MakeRectXY(R(20, 20, 220, 220), 30, 50));
        var rrect = new SkRRect();
        if (path.IsRRect(ref rrect))
        {
            var bounds = rrect.Rect;
            paint.Color = 0xFF9FBFFF;
            canvas.DrawRect(bounds, paint);
        }
        paint.Color = 0x3f000000;
        canvas.DrawPath(path, paint);
    }

    [Fiddle(140, 100)]
    static void Path_moveTo(SkCanvas canvas)
    {
        var rect = R(20, 20, 120, 80);
        using var path = new SkPathBuilder();
        path.AddRect(rect);
        path.MoveTo(rect.Left, rect.Top);
        path.LineTo(rect.Right, rect.Bottom);
        path.MoveTo(rect.Left, rect.Bottom);
        path.LineTo(rect.Right, rect.Top);
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 180)]
    static void Path_AddPathMode(SkCanvas canvas)
    {
        using var path = new SkPathBuilder();
        path.MoveTo(20, 20)
            .LineTo(20, 40)
            .LineTo(40, 20);
        using var path2 = new SkPathBuilder()
            .MoveTo(60, 60)
            .LineTo(80, 60)
            .LineTo(80, 40)
            .Detach();
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        for (int i = 0; i < 2; i++)
        {
            foreach (var addPathMode in new[] { SkPath.AddPathMode.Append, SkPath.AddPathMode.Extend })
            {
                using var test = path.Clone()
                    .AddPath(path2, addPathMode)
                    .Detach();
                canvas.DrawPath(test, paint);
                canvas.Translate(100, 0);
            }
            canvas.Translate(-200, 100);
            path.Close();
        }
    }

    [Fiddle(256, 256)]
    static void Path_rQuadTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        using var path = new SkPathBuilder();
        path.MoveTo(128, 20);
        path.RQuadTo(-6, 10, -7, 10);
        for (int i = 1; i < 32; i += 4)
        {
            path.RQuadTo(10 + i, 10 + i, 10 + i * 4, 10);
            path.RQuadTo(-10 - i, 10 + i, -10 - (i + 2) * 4, 10);
        }
        path.QuadTo(92, 220, 128, 215);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 128)]
    static void Path_addRect_2(SkCanvas canvas)
    {
        SkPoint[] arrow = [P(5, -5), P(15, -5), P(20, 0), P(15, 5), P(5, 5), P(10, 0)];
        var rect = R(10, 10, 54, 54);
        using var rectPaint = new SkPaint();
        rectPaint.AntiAlias = true;
        rectPaint.SetStyle(SkPaint.Style.Stroke);
        using var arrowPaint = rectPaint.Clone();
        using var arrowPath = SkPath.Polygon(arrow, true);
        using var effect = SkPath1DPathEffect.Make(arrowPath, 176, 0, SkPath1DPathEffect.Style.Rotate);
        arrowPaint.PathEffect = effect;
        foreach (var direction in new[] { SkPathDirection.CW, SkPathDirection.CCW })
        {
            foreach (uint start in new uint[] { 0, 1, 2, 3 })
            {
                using var path = SkPath.Rect(rect, direction, start);
                canvas.DrawPath(path, rectPaint);
                canvas.DrawPath(path, arrowPaint);
                canvas.Translate(64, 0);
            }
            canvas.Translate(-256, 64);
        }
    }

    [Fiddle(256, 84)]
    static void Path_cubicTo_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        SkPoint[] pts = [P(20, 20), P(300, 80), P(-140, 90), P(220, 10)];
        using var path = new SkPathBuilder()
            .MoveTo(pts[0])
            .CubicTo(pts[1], pts[2], pts[3])
            .Detach();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Path_close(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Round;
        using var path = new SkPathBuilder();
        SkPoint[] points = [P(20, 20), P(70, 20), P(40, 90)];
        path.AddPolygon(points, false);
        for (int loop = 0; loop < 2; ++loop)
        {
            foreach (var style in new[] { SkPaint.Style.Stroke, SkPaint.Style.Fill, SkPaint.Style.StrokeAndFill })
            {
                paint.SetStyle(style);
                canvas.DrawPath(path.Snapshot(), paint);
                canvas.Translate(85, 0);
            }
            path.Close();
            canvas.Translate(-255, 128);
        }
    }

    [Fiddle(256, 256)]
    static void compose_path(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var dash = SkDashPathEffect.Make([10.0f, 5.0f, 2.0f, 5.0f], 0.0f);
        using var discrete = SkDiscretePathEffect.Make(10.0f, 4.0f);
        using var effect = SkPathEffect.MakeCompose(dash, discrete);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4285F4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Path_addPoly(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Round;
        SkPoint[] points = [P(20, 20), P(70, 20), P(40, 90)];
        foreach (var close in new[] { false, true })
        {
            using var path = SkPath.Polygon(points, close);
            foreach (var style in new[] { SkPaint.Style.Stroke, SkPaint.Style.Fill, SkPaint.Style.StrokeAndFill })
            {
                paint.SetStyle(style);
                canvas.DrawPath(path, paint);
                canvas.Translate(85, 0);
            }
            canvas.Translate(-255, 128);
        }
    }

    [Fiddle(256, 256)]
    static void Path_addRoundRect_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        SkPoint[] radii = [P(80, 100), P(0, 0), P(40, 60), P(0, 0)];
        var rr = new SkRRect();
        rr.SetRectRadii(R(10, 10, 110, 110), radii);

        using var path = new SkPathBuilder();
        var rotate90 = new SkMatrix();
        rotate90.SetRotate(90, 128, 128);
        for (int i = 0; i < 4; ++i)
        {
            path.AddRRect(rr);
            path.Transform(rotate90);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 256)]
    static void Path_quadTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder();
        path.MoveTo(0, -10);
        for (int i = 0; i < 128; i += 16)
        {
            path.QuadTo(10 + i, -10 - i, 10 + i, 0);
            path.QuadTo(14 + i, 14 + i, 0, 14 + i);
            path.QuadTo(-18 - i, 18 + i, -18 - i, 0);
            path.QuadTo(-22 - i, -22 - i, 0, -22 - i);
        }
        path.Offset(128, 128);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 200)]
    static void Path_arcTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 4;
        var path = new SkPathBuilder()
            .MoveTo(0, 0)
            .ArcTo(R(20, 20, 120, 120), -90, 90, false)
            .Detach();
        canvas.DrawPath(path, paint);
        path = new SkPathBuilder()
            .ArcTo(R(120, 20, 220, 120), -90, 90, false)
            .Detach();
        canvas.DrawPath(path, paint);
        path = new SkPathBuilder()
            .MoveTo(0, 0)
            .ArcTo(R(20, 120, 120, 220), -90, 90, true)
            .Detach();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Path_rCubicTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder();
        path.MoveTo(24, 108);
        for (int i = 0; i < 16; i++)
        {
            float sx = MathF.Sin(i * MathF.PI / 8),
                  sy = MathF.Cos(i * MathF.PI / 8);
            path.RCubicTo(40 * sx, 4 * sy, 4 * sx, 40 * sy, 40 * sx, 40 * sy);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 160)]
    static void Path_conicTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        SkPoint[] conicPts = [P(20, 150), P(120, 10), P(220, 150)];
        canvas.DrawLine(conicPts[0], conicPts[1], paint);
        canvas.DrawLine(conicPts[1], conicPts[2], paint);
        SkColor[] colors = [0xff88ff00, 0xff0088bb, 0xff6600cc, 0xffbb3377];
        paint.StrokeWidth = 3;
        float weight = 0.5f;
        for (int i = 0; i < colors.Length; ++i)
        {
            using var path = new SkPathBuilder()
                .MoveTo(conicPts[0])
                .ConicTo(conicPts[1], conicPts[2], weight)
                .Detach();
            paint.Color = colors[i];
            canvas.DrawPath(path, paint);
            weight += 0.25f;
        }
    }

    [Fiddle(256, 60)]
    static void Path_interpolate(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder()
            .MoveTo(20, 20)
            .LineTo(40, 40)
            .LineTo(20, 40)
            .LineTo(40, 20)
            .Close()
            .Detach();
        using var path2 = SkPath.Rect(R(20, 20, 40, 40));
        for (float i = 0; i <= 1; i += 1.0f / 6)
        {
            using var interp = new SkPath();
            path.Interpolate(path2, i, interp);
            canvas.DrawPath(interp, paint);
            canvas.Translate(30, 0);
        }
    }

    [Fiddle(256, 140)]
    static void Path_rConicTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder();
        path.MoveTo(20, 80);
        path.RConicTo(60, 0, 60, 60, 0.707107f);
        path.RConicTo(0, -60, 60, -60, 0.707107f);
        path.RConicTo(-60, 0, -60, -60, 0.707107f);
        path.RConicTo(0, 60, -60, 60, 0.707107f);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 200)]
    static void Path_transform(SkCanvas canvas)
    {
        using var pattern = new SkPathBuilder()
            .MoveTo(100, 100)
            .LineTo(100, 20)
            .LineTo(20, 100)
            .Detach();
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        for (int i = 0; i < 10; i++)
        {
            var matrix = new SkMatrix();
            matrix.SetRotate(36 * i, 100, 100);
            using var path = pattern.MakeTransform(matrix);
            canvas.DrawPath(path, paint);
        }
    }

    [Fiddle(128, 128)]
    static void Path_moveTo_2(SkCanvas canvas)
    {
        SkPoint[][] data =
        [
            [P(30, 40), P(60, 60), P(90, 30)], [P(30, 120), P(60, 100), P(90, 120)],
            [P(60, 100), P(60, 40), P(70, 30)], [P(60, 40), P(50, 20), P(70, 30)],
        ];
        using var path = new SkPathBuilder();
        for (int i = 0; i < data.Length; ++i)
        {
            path.MoveTo(data[i][0]);
            path.LineTo(data[i][1]);
            path.LineTo(data[i][2]);
        }
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 128)]
    static void Path_rLineTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder();
        path.MoveTo(10, 98);
        float x = 0, y = 0;
        for (int i = 10; i < 100; i += 5)
        {
            x += i * ((i & 2) - 1);
            y += i * (((i + 1) & 2) - 1);
            path.RLineTo(x, y);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 120)]
    static void Path_addOval(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var oval = SkPath.Oval(R(20, 20, 160, 80));
        canvas.DrawPath(oval, paint);
    }

    [Fiddle(512, 512)]
    static void SkPath_arcTo_example(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.5f;

        var oval = R(64, 64, 448, 448);
        canvas.DrawOval(oval, paint);
        float startAngle = 0;
        float sweepAngle = 60;

        using var arc = new SkPathBuilder().ArcTo(oval, startAngle, sweepAngle, false).Detach();

        paint.StrokeWidth = 5;
        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        canvas.DrawPath(arc, paint);
    }

    [Fiddle(256, 256)]
    static void convex_overstroke_quad(SkCanvas canvas)
    {
        const float SCALE = 1;
        const int WIDTH = 100;

        canvas.Scale(SCALE, SCALE);
        canvas.Translate(30, 30);

        var p1 = SkPoint.Make(50, 50);
        var p2 = SkPoint.Make(80, 50);

        var p3 = SkPoint.Make(65, 30);

        using var path = new SkPathBuilder()
            .MoveTo(p1)
            .LineTo(p2)
            .QuadTo(p3, p1)
            .Detach();

        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = WIDTH;

        using var fillpath = SkPathUtils.FillPathWithPaint(path, p);

        using var fillp = new SkPaint();
        fillp.Color = SkColors.Black;
        fillp.AntiAlias = true;
        fillp.SetStyle(SkPaint.Style.Stroke);

        canvas.DrawPath(path, p);
        canvas.DrawPath(fillpath, fillp);
    }

    static SkPoint Conic(SkPoint p0, SkPoint p1, SkPoint p2, float w, float t)
    {
        float s = 1 - t;
        return P(((s * s * p0.X) + (2 * s * t * w * p1.X) + (t * t * p2.X)) /
                     ((s * s) + (w * 2 * s * t) + (t * t)),
                 ((s * s * p0.Y) + (2 * s * t * w * p1.Y) + (t * t * p2.Y)) /
                     ((s * s) + (w * 2 * s * t) + (t * t)));
    }

    [Fiddle(512, 512)]
    static void SkPath_arcto_conic_parametric(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.5f;

        var center = P(256, 256);
        float r = 192;
        var oval = R(center.X - r, center.Y - r, center.X + r, center.Y + r);
        canvas.DrawOval(oval, paint);
        float startAngle = 0;
        float sweepAngle = 179;

        using var arc = new SkPathBuilder().ArcTo(oval, startAngle, sweepAngle, false).Detach();

        paint.StrokeWidth = 5;
        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        canvas.DrawPath(arc, paint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;
        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);

        float finalAngle = startAngle + sweepAngle;
        float middleAngle = startAngle + 0.5f * sweepAngle;
        float weight = MathF.Cos(DegreesToRadians(sweepAngle) / 2);
        var p0 = P(r * MathF.Cos(DegreesToRadians(startAngle)),
                   r * MathF.Sin(DegreesToRadians(startAngle)));
        float d = r / weight;
        var p1 = P(d * MathF.Cos(DegreesToRadians(middleAngle)),
                   d * MathF.Sin(DegreesToRadians(middleAngle)));
        var p2 = P(r * MathF.Cos(DegreesToRadians(finalAngle)),
                   r * MathF.Sin(DegreesToRadians(finalAngle)));
        p0 += center;
        p1 += center;
        p2 += center;

        const int N = 8;
        for (int i = 0; i <= N; ++i)
        {
            var p = Conic(p0, p1, p2, weight, (float)i / N);
            canvas.DrawPoint(p.X, p.Y, pointPaint);
        }
        pointPaint.Color = SkColor.FromArgb(255, 255, 0, 0);
        canvas.DrawPoint(p0.X, p0.Y, pointPaint);
        canvas.DrawPoint(p1.X, p1.Y, pointPaint);
        canvas.DrawPoint(p2.X, p2.Y, pointPaint);

        using var weightedQuadratic = new SkPathBuilder();
        weightedQuadratic.MoveTo(p0);
        weightedQuadratic.ConicTo(p1, p2, weight);
        paint.Color = SkColors.Cyan;
        paint.StrokeWidth = 1;
        canvas.DrawPath(weightedQuadratic.Detach(), paint);
    }

    static SkPoint Quad(SkPoint p0, SkPoint p1, SkPoint p2, float t)
    {
        float s = 1 - t;
        return P((s * s * p0.X) + (2 * s * t * p1.X) + (t * t * p2.X),
                 (s * s * p0.Y) + (2 * s * t * p1.Y) + (t * t * p2.Y));
    }

    [Fiddle(512, 512)]
    static void SkPath_quadTo_example_parametric(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 5;

        var a = P(100, 100);
        var b = P(200, 400);
        var c = P(300, 100);

        using var twoSegments = new SkPathBuilder();
        twoSegments.MoveTo(a);
        twoSegments.LineTo(b);
        twoSegments.LineTo(c);

        canvas.DrawPath(twoSegments.Detach(), paint);

        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var quadraticCurve = new SkPathBuilder();
        quadraticCurve.MoveTo(a);
        quadraticCurve.QuadTo(b, c);
        canvas.DrawPath(quadraticCurve.Detach(), paint);

        using var font = Fiddle.Font(32);
        using var textPaint = new SkPaint();
        textPaint.AntiAlias = true;
        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X + 20, b.Y + 20, font, textPaint);
        canvas.DrawString("c", c.X, c.Y, font, textPaint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;
        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        int N = 15;
        for (int i = 0; i <= N; ++i)
        {
            var p = Quad(a, b, c, (float)i / N);
            canvas.DrawPoint(p.X, p.Y, pointPaint);
        }
    }

    static SkPoint Interpolate(SkPoint a, SkPoint b, float t) =>
        P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    [Fiddle(512, 512)]
    static void SkPath_quadTo_example_parametric_animated(SkCanvas canvas)
    {
        const double frame = 0.5;
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 5;

        var a = P(10, 100);
        var b = P(200, 400);
        var c = P(390, 100);

        var ab = Interpolate(a, b, (float)frame);
        var bc = Interpolate(b, c, (float)frame);

        canvas.DrawLine(a.X, a.Y, b.X, b.Y, paint);
        canvas.DrawLine(b.X, b.Y, c.X, c.Y, paint);

        paint.StrokeWidth = 1;
        canvas.DrawLine(ab.X, ab.Y, bc.X, bc.Y, paint);
        paint.StrokeWidth = 5;

        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var quadraticCurve = new SkPathBuilder();
        quadraticCurve.MoveTo(a);
        quadraticCurve.QuadTo(b, c);
        canvas.DrawPath(quadraticCurve.Detach(), paint);

        using var textPaint = new SkPaint();
        using var font = Fiddle.Font(32);
        textPaint.AntiAlias = true;
        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X + 20, b.Y + 20, font, textPaint);
        canvas.DrawString("c", c.X, c.Y, font, textPaint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;
        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        var q = Quad(a, b, c, (float)frame);
        canvas.DrawPoint(q.X, q.Y, pointPaint);
    }

    [Fiddle(256, 256)]
    static void Path_addRRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var rrect = new SkRRect();
        SkPoint[] radii = [P(50, 50), P(0, 0), P(0, 0), P(50, 50)];
        rrect.SetRectRadii(R(10, 10, 110, 110), radii);
        using var path = new SkPathBuilder();
        var rotate90 = new SkMatrix();
        rotate90.SetRotate(90, 128, 128);
        for (int i = 0; i < 4; ++i)
        {
            path.AddRRect(rrect);
            path.Transform(rotate90);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(512, 512)]
    static void SkPath_cubicTo_example(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));
        using var font = Fiddle.Font(32);

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 5;

        var a = P(128, 64);
        var b = P(448, 448);
        var c = P(64, 448);
        var d = P(384, 64);

        using var threeSegments = new SkPathBuilder();
        threeSegments.MoveTo(a);
        threeSegments.LineTo(b);
        threeSegments.LineTo(c);
        threeSegments.LineTo(d);

        canvas.DrawPath(threeSegments.Detach(), paint);

        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var cubicCurve = new SkPathBuilder();
        cubicCurve.MoveTo(a);
        cubicCurve.CubicTo(b, c, d);
        canvas.DrawPath(cubicCurve.Detach(), paint);

        using var textPaint = new SkPaint();
        textPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        textPaint.AntiAlias = true;
        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X, b.Y, font, textPaint);
        canvas.DrawString("c", c.X - 20, c.Y, font, textPaint);
        canvas.DrawString("d", d.X, d.Y, font, textPaint);
    }

    [Fiddle(256, 256)]
    static void star2(SkCanvas canvas)
    {
        using var paint = new SkPaint();

        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4281A4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void star(SkCanvas canvas)
    {
        using var paint = new SkPaint();

        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4281A4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void sum_path_effect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var first = SkDiscretePathEffect.Make(10.0f, 4.0f);
        using var second = SkDiscretePathEffect.Make(10.0f, 4.0f, 1245u);
        using var effect = SkPathEffect.MakeSum(first, second);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4285F4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(512, 512)]
    static void SkPath_quadTo_example(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 5;

        var a = P(100, 100);
        var b = P(200, 400);
        var c = P(300, 100);

        using var twoSegments = new SkPathBuilder();
        twoSegments.MoveTo(a);
        twoSegments.LineTo(b);
        twoSegments.LineTo(c);

        canvas.DrawPath(twoSegments.Detach(), paint);

        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var quadraticCurve = new SkPathBuilder();
        quadraticCurve.MoveTo(a);
        quadraticCurve.QuadTo(b, c);
        canvas.DrawPath(quadraticCurve.Detach(), paint);

        using var font = Fiddle.Font(32);
        using var textPaint = new SkPaint();
        textPaint.AntiAlias = true;
        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X + 20, b.Y + 20, font, textPaint);
        canvas.DrawString("c", c.X, c.Y, font, textPaint);
    }

    [Fiddle(256, 60)]
    static void Path_offset(SkCanvas canvas)
    {
        using var pattern = new SkPathBuilder();
        pattern.MoveTo(20, 20);
        pattern.LineTo(20, 40);
        pattern.LineTo(40, 20);
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        for (int i = 0; i < 10; i++)
        {
            using var path = pattern.Snapshot().MakeOffset(20 * i, 0);
            canvas.DrawPath(path, paint);
        }
    }

    [Fiddle(256, 128)]
    static void FillPathWithPaint_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 10;
        using var strokePath = SkPath.Line(P(20, 20), P(100, 100));
        canvas.DrawPath(strokePath, paint);
        using var fillPath = SkPathUtils.FillPathWithPaint(strokePath, paint);
        paint.StrokeWidth = 2;
        canvas.Translate(40, 0);
        canvas.DrawPath(fillPath, paint);
    }

    [Fiddle(256, 256)]
    static void discrete_path(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var effect = SkDiscretePathEffect.Make(10.0f, 4.0f);
        paint.PathEffect = effect;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 2.0f;
        paint.AntiAlias = true;
        paint.Color = 0xff4285F4;
        canvas.Clear(SkColors.White);
        using var path = Star();
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void stroke_closed_degenerate_path(SkCanvas canvas)
    {
        using var path = SkPath.Rect(R(50.0f, 50.0f, 50.0f, 50.0f));

        using var joinStroke = new SkPaint();
        joinStroke.Color = SkColors.Green;
        joinStroke.StrokeWidth = 10.0f;
        joinStroke.SetStyle(SkPaint.Style.Stroke);
        joinStroke.StrokeJoin = SkPaint.Join.Round;
        canvas.DrawPath(path, joinStroke);

        canvas.Translate(100.0f, 0);

        using var capStroke = new SkPaint();
        capStroke.Color = SkColors.Red;
        capStroke.StrokeWidth = 10.0f;
        capStroke.SetStyle(SkPaint.Style.Stroke);
        capStroke.StrokeCap = SkPaint.Cap.Round;
        canvas.DrawPath(path, capStroke);
    }

    static SkPoint Cubic(SkPoint p0, SkPoint p1, SkPoint p2, SkPoint p3, float t)
    {
        float s = 1 - t;
        return P((s * s * s * p0.X) + (3 * s * s * t * p1.X) + (3 * s * t * t * p2.X) +
                     (t * t * t * p3.X),
                 (s * s * s * p0.Y) + (3 * s * s * t * p1.Y) + (3 * s * t * t * p2.Y) +
                     (t * t * t * p3.Y));
    }

    [Fiddle(512, 512)]
    static void SkPath_cubicTo_example_parametric(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));
        using var font = Fiddle.Font(32);

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 5;

        var a = P(136, 64);
        var b = P(448, 448);
        var c = P(64, 448);
        var d = P(376, 64);

        using var threeSegments = new SkPathBuilder();
        threeSegments.MoveTo(a);
        threeSegments.LineTo(b);
        threeSegments.LineTo(c);
        threeSegments.LineTo(d);

        canvas.DrawPath(threeSegments.Detach(), paint);

        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var cubicCurve = new SkPathBuilder();
        cubicCurve.MoveTo(a);
        cubicCurve.CubicTo(b, c, d);
        canvas.DrawPath(cubicCurve.Detach(), paint);

        using var textPaint = new SkPaint();
        textPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        textPaint.AntiAlias = true;
        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X, b.Y, font, textPaint);
        canvas.DrawString("c", c.X - 20, c.Y, font, textPaint);
        canvas.DrawString("d", d.X, d.Y, font, textPaint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;
        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        const int N = 16;
        for (int i = 0; i <= N; ++i)
        {
            var p = Cubic(a, b, c, d, (float)i / N);
            canvas.DrawPoint(p.X, p.Y, pointPaint);
        }
        pointPaint.Color = SkColor.FromArgb(255, 255, 0, 0);
    }

    [Fiddle(512, 512)]
    static void SkPath_cubicTo_example_parametric_animated(SkCanvas canvas)
    {
        const double frame = 0.5;
        const float t = (float)frame;
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        var a = P(136, 64);
        var b = P(448, 448);
        var c = P(64, 448);
        var d = P(376, 64);

        var ab = Interpolate(a, b, t);
        var bc = Interpolate(b, c, t);
        var cd = Interpolate(c, d, t);
        var abc = Interpolate(ab, bc, t);
        var bcd = Interpolate(bc, cd, t);

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 1;

        canvas.DrawLine(ab, bc, paint);
        canvas.DrawLine(bc, cd, paint);
        canvas.DrawLine(abc, bcd, paint);

        paint.StrokeWidth = 3;
        canvas.DrawLine(a, b, paint);
        canvas.DrawLine(b, c, paint);
        canvas.DrawLine(c, d, paint);

        paint.StrokeWidth = 5;
        paint.Color = SkColor.FromArgb(255, 0, 0, 255);
        using var cubicCurve = new SkPathBuilder();
        cubicCurve.MoveTo(a);
        cubicCurve.CubicTo(b, c, d);
        canvas.DrawPath(cubicCurve.Detach(), paint);

        using var font = Fiddle.Font(32);
        using var textPaint = new SkPaint();
        textPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        textPaint.AntiAlias = true;

        canvas.DrawString("a", a.X, a.Y, font, textPaint);
        canvas.DrawString("b", b.X, b.Y, font, textPaint);
        canvas.DrawString("c", c.X - 20, c.Y, font, textPaint);
        canvas.DrawString("d", d.X, d.Y, font, textPaint);
        var msg = frame.ToString("F4", CultureInfo.InvariantCulture);
        textPaint.Color = SkColor.FromArgb(255, 204, 204, 204);
        canvas.DrawString(msg, 4, 36, font, textPaint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;

        pointPaint.Color = SkColor.FromArgb(255, 255, 0, 0);
        canvas.DrawPoint(Interpolate(abc, bcd, t), pointPaint);

        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);
        pointPaint.StrokeWidth = 7;
        canvas.DrawPoint(Cubic(a, b, c, d, t), pointPaint);
    }

    [Fiddle(256, 160)]
    static void Path_Effect_Methods(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 16;
        using var effect = SkDashPathEffect.Make([30, 10], 1);
        paint.PathEffect = effect;
        canvas.DrawRoundRect(R(20, 20, 120, 120), 20, 20, paint);
    }

    [Fiddle(256, 128)]
    static void Path_conicTo_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        var oval = R(0, 20, 120, 140);
        using var path = new SkPathBuilder();
        for (int i = 0; i < 4; ++i)
        {
            path.MoveTo(oval.CenterX, oval.Top);
            path.ArcTo(oval, -90, 90 - 20 * i, false);
            oval.Inset(15, 15);
        }
        path.Offset(100, 0);
        float[] conicWeights = [0.707107f, 0.819152f, 0.906308f, 0.965926f];
        SkPoint[][] conicPts =
        [
            [P(40, 20), P(100, 20), P(100, 80)],
            [P(40, 35), P(71.509f, 35), P(82.286f, 64.6091f)],
            [P(40, 50), P(53.9892f, 50), P(62.981f, 60.7164f)],
            [P(40, 65), P(44.0192f, 65), P(47.5f, 67.0096f)],
        ];
        for (int i = 0; i < 4; ++i)
        {
            path.MoveTo(conicPts[i][0]);
            path.ConicTo(conicPts[i][1], conicPts[i][2], conicWeights[i]);
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 256)]
    static void zero_off_dashing(SkCanvas canvas)
    {
        const float kPi = 3.14159265358979323846f;
        using var p = new SkPaint();
        canvas.DrawCircle(128, 128, 60, p);

        p.Color = 0x88FF0000;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeCap = SkPaint.Cap.Square;
        p.StrokeWidth = 80;
        using var dash = SkDashPathEffect.Make([120 * kPi / 6 - 0.05f, 0.0000f], 0.5f);
        p.PathEffect = dash;

        using var path = SkPath.Circle(128, 128, 60);
        canvas.DrawPath(path, p);

        p.Color = 0x8800FF00;
        using var dash2 = SkDashPathEffect.Make([120 * kPi / 6 - 0.05f, 10000.0000f], 0);
        p.PathEffect = dash2;
        canvas.DrawPath(path, p);

        using var path2 = SkPathUtils.FillPathWithPaint(path, p);
        p.Color = 0xFF000000;
        p.StrokeWidth = 0;
        p.PathEffect = null;
        canvas.DrawPath(path2, p);
    }

    [Fiddle(256, 128)]
    static void Path_addRect_3(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Square;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var effect = SkDashPathEffect.Make([5, 21.75f], 0);
        paint.PathEffect = effect;
        foreach (var direction in new[] { SkPathDirection.CW, SkPathDirection.CCW })
        {
            using var path = SkPath.Rect(R(20, 20, 100, 100), direction);
            canvas.DrawPath(path, paint);
            canvas.Translate(128, 0);
        }
    }

    [Fiddle(256, 192)]
    static void Path_incReserve(SkCanvas canvas)
    {
        static void AddPoly(int sides, float size, SkPathBuilder path)
        {
            path.MoveTo(size, 0);
            for (int i = 1; i < sides; i++)
            {
                float rad = MathF.PI * 2 * i / sides;
                path.LineTo(MathF.Cos(rad) * size, MathF.Sin(rad) * size);
            }
            path.Close();
        }
        using var path = new SkPathBuilder();
        path.IncReserve(3 + 4 + 5 + 6 + 7 + 8 + 9);
        for (int sides = 3; sides < 10; ++sides)
        {
            AddPoly(sides, sides, path);
        }
        var matrix = new SkMatrix();
        matrix.SetScale(10, 10, -10, -10);
        path.Transform(matrix);
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 256)]
    static void Path_addCircle(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 10;
        for (int size = 10; size < 300; size += 20)
        {
            using var path = SkPath.Circle(128, 128, size, SkPathDirection.CW);
            canvas.DrawPath(path, paint);
        }
    }

    [Fiddle(256, 256)]
    static void Path_addRRect_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        var rrect = new SkRRect();
        rrect.SetRectXY(R(40, 40, 215, 215), 50, 50);
        using var path = SkPath.RRect(rrect);
        canvas.DrawPath(path, paint);
        for (int start = 0; start < 8; ++start)
        {
            using var textPath = SkPath.RRect(rrect, SkPathDirection.CW, (uint)start);
            using var pathMeasure = new SkPathMeasure(textPath, false);
            var position = new SkPoint();
            var tangent = new SkPoint();
            if (!pathMeasure.GetPosTan(0, ref position, ref tangent))
            {
                continue;
            }
            var rsxForm = SkRSXform.Make(tangent.X, tangent.Y,
                position.X + tangent.Y * 5, position.Y - tangent.X * 5);
            using var font = Fiddle.Font(12);
            using var labels = SkTextBlob.MakeFromRSXform("01234567"u8.Slice(start, 1), [rsxForm], font);
            canvas.DrawTextBlob(labels, 0, 0, paint);
        }
    }

    [Fiddle(384, 170)]
    static void Miter_Limit(SkCanvas canvas)
    {
        SkPoint[] pts = [P(10, 50), P(110, 80), P(10, 110)];
        SkPoint[] v = [pts[0] - pts[1], pts[2] - pts[1]];
        float angle1 = MathF.Atan2(v[0].Y, v[0].X);
        float angle2 = MathF.Atan2(v[1].Y, v[1].X);
        const float strokeWidth = 20;
        float miterLimit = 1 / MathF.Sin((angle2 - angle1) / 2);
        float miterLength = strokeWidth * miterLimit;
        using var path = SkPath.Polygon(pts, false);
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeMiter = miterLimit;
        paint.StrokeWidth = strokeWidth;
        canvas.DrawPath(path, paint);
        paint.StrokeWidth = 1;
        canvas.DrawLine(pts[1].X - miterLength / 2, pts[1].Y + 50,
                        pts[1].X + miterLength / 2, pts[1].Y + 50, paint);
        canvas.Translate(200, 0);
        miterLimit *= 0.99f;
        paint.StrokeMiter = miterLimit;
        paint.StrokeWidth = strokeWidth;
        canvas.DrawPath(path, paint);
        paint.StrokeWidth = 1;
        canvas.DrawLine(pts[1].X - miterLength / 2, pts[1].Y + 50,
                        pts[1].X + miterLength / 2, pts[1].Y + 50, paint);
    }

    [Fiddle(256, 256)]
    static void Path_addPoly_2(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Round;
        foreach (var close in new[] { false, true })
        {
            using var path = SkPath.Polygon([P(20, 20), P(70, 20), P(40, 90)], close);
            foreach (var style in new[] { SkPaint.Style.Stroke, SkPaint.Style.Fill, SkPaint.Style.StrokeAndFill })
            {
                paint.SetStyle(style);
                canvas.DrawPath(path, paint);
                canvas.Translate(85, 0);
            }
            canvas.Translate(-255, 128);
        }
    }

    [Fiddle(256, 128)]
    static void Path_addRect(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.StrokeWidth = 15;
        paint.StrokeCap = SkPaint.Cap.Square;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var effect = SkDashPathEffect.Make([5, 21.75f], 0);
        paint.PathEffect = effect;
        var path = SkPath.Rect(R(20, 20, 100, 100), SkPathDirection.CW);
        canvas.DrawPath(path, paint);
        path = SkPath.Rect(R(140, 20, 220, 100), SkPathDirection.CCW);
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 100)]
    static void Path_FillType_a(SkCanvas canvas)
    {
        using var path = new SkPathBuilder()
            .AddRect(R(10, 10, 30, 30), SkPathDirection.CW)
            .AddRect(R(20, 20, 40, 40), SkPathDirection.CW)
            .AddRect(R(10, 60, 30, 80), SkPathDirection.CW)
            .AddRect(R(20, 70, 40, 90), SkPathDirection.CCW)
            .Detach();
        using var strokePaint = new SkPaint();
        strokePaint.SetStyle(SkPaint.Style.Stroke);
        var clipRect = R(0, 0, 51, 100);
        canvas.DrawPath(path, strokePaint);
        using var fillPaint = new SkPaint();
        foreach (var fillType in new[] { SkPathFillType.Winding, SkPathFillType.EvenOdd,
                                         SkPathFillType.InverseWinding, SkPathFillType.InverseEvenOdd })
        {
            canvas.Translate(51, 0);
            canvas.Save();
            canvas.ClipRect(clipRect);
            path.FillType = fillType;
            canvas.DrawPath(path, fillPaint);
            canvas.Restore();
        }
    }

    [Fiddle(256, 256)]
    static void Path_ConvertConicToQuads(SkCanvas canvas)
    {
        using var conicPaint = new SkPaint();
        conicPaint.AntiAlias = true;
        conicPaint.SetStyle(SkPaint.Style.Stroke);
        using var quadPaint = conicPaint.Clone();
        quadPaint.Color = SkColors.Red;
        SkPoint[] conic = [P(20, 170), P(80, 170), P(80, 230)];
        Span<SkPoint> quads = stackalloc SkPoint[5];
        foreach (var weight in new[] { .25f, .5f, .707f, .85f, 1.0f })
        {
            SkPath.ConvertConicToQuads(conic[0], conic[1], conic[2], weight, ref quads[0], 1);
            var path = new SkPathBuilder()
                .MoveTo(conic[0])
                .ConicTo(conic[1], conic[2], weight)
                .Detach();
            canvas.DrawPath(path, conicPaint);
            path = new SkPathBuilder()
                .MoveTo(quads[0])
                .QuadTo(quads[1], quads[2])
                .QuadTo(quads[3], quads[4])
                .Detach();
            canvas.DrawPath(path, quadPaint);
            canvas.Translate(50, -50);
        }
    }

    [Fiddle(256, 100)]
    static void Path_lineTo_2(SkCanvas canvas)
    {
        using var path = new SkPathBuilder();
        SkPoint[] oxo =
        [
            P(25, 25), P(35, 35), P(25, 35), P(35, 25),
            P(40, 20), P(40, 80), P(60, 20), P(60, 80),
            P(20, 40), P(80, 40), P(20, 60), P(80, 60),
        ];
        for (int i = 0; i < oxo.Length; i += 2)
        {
            path.MoveTo(oxo[i]);
            path.LineTo(oxo[i + 1]);
        }
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 160)]
    static void Path_arcTo_4(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        foreach (var sweep in new[] { SkPathDirection.CW, SkPathDirection.CCW })
        {
            foreach (var arcSize in new[] { SkPathBuilder.ArcSize.Small, SkPathBuilder.ArcSize.Large })
            {
                using var path = new SkPathBuilder()
                    .MoveTo(P(120, 50))
                    .ArcTo(P(70, 40), 30, arcSize, sweep, P(120.1f, 50))
                    .Detach();
                if (SkPathDirection.CCW == sweep && SkPathBuilder.ArcSize.Large == arcSize)
                {
                    paint.Color = SkColors.Blue;
                    paint.StrokeWidth = 3;
                }
                canvas.DrawPath(path, paint);
            }
        }
    }

    [Fiddle(256, 256)]
    static void Path_isOval(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var path = SkPath.Oval(R(20, 20, 220, 220));
        var bounds = new SkRect();
        if (path.IsOval(ref bounds))
        {
            paint.Color = 0xFF9FBFFF;
            canvas.DrawRect(bounds, paint);
        }
        paint.Color = 0x3f000000;
        canvas.DrawPath(path, paint);
    }

    [Fiddle(256, 256)]
    static void Path_cubicTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        using var path = new SkPathBuilder();
        path.MoveTo(0, -10);
        for (int i = 0; i < 128; i += 16)
        {
            float c = i * 0.5f;
            path.CubicTo(10 + c, -10 - i, 10 + i, -10 - c, 10 + i, 0);
            path.CubicTo(14 + i, 14 + c, 14 + c, 14 + i, 0, 14 + i);
            path.CubicTo(-18 - c, 18 + i, -18 - i, 18 + c, -18 - i, 0);
            path.CubicTo(-22 - i, -22 - c, -22 - c, -22 - i, 0, -22 - i);
        }
        path.Offset(128, 128);
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 108)]
    static void Path_rArcTo(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        using var path = new SkPathBuilder();
        SkPoint[] starts = [P(20, 20), P(120, 20), P(70, 60)];
        foreach (var start in starts)
        {
            path.MoveTo(start.X, start.Y);
            path.RArcTo(P(20, 20), 0, SkPathBuilder.ArcSize.Small, SkPathDirection.CCW, P(60, 0));
        }
        canvas.DrawPath(path.Detach(), paint);
    }

    [Fiddle(256, 60)]
    static void Path_offset_2(SkCanvas canvas)
    {
        using var path = new SkPathBuilder();
        path.MoveTo(20, 20);
        path.LineTo(20, 40);
        path.LineTo(40, 20);
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        for (int i = 0; i < 10; i++)
        {
            canvas.DrawPath(path.Snapshot(), paint);
            path.Offset(20, 0);
        }
    }

    [Fiddle(256, 200)]
    static void Path_transform_2(SkCanvas canvas)
    {
        var path = new SkPathBuilder()
            .MoveTo(100, 100)
            .QuadTo(100, 20, 20, 100)
            .Detach();
        using var paint = new SkPaint();
        paint.SetStyle(SkPaint.Style.Stroke);
        for (int i = 0; i < 10; i++)
        {
            var matrix = new SkMatrix();
            matrix.SetRotate(36, 100, 100);
            path = path.MakeTransform(matrix);
            canvas.DrawPath(path, paint);
        }
    }

    [Fiddle(512, 512)]
    static void SkPath_arcto_conic_parametric2(SkCanvas canvas)
    {
        canvas.Clear(SkColor.FromArgb(255, 255, 255, 255));

        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 1;

        var center = P(256, 256);
        float r = 192;
        var oval = R(center.X - r, center.Y - r, center.X + r, center.Y + r);
        canvas.DrawOval(oval, paint);
        float startAngle = 15;
        float sweepAngle = 75;

        using var arc = new SkPathBuilder().ArcTo(oval, startAngle, sweepAngle, false).Detach();

        using var arcPaint = paint.Clone();
        arcPaint.StrokeWidth = 5;
        arcPaint.Color = SkColor.FromArgb(255, 0, 0, 255);
        canvas.DrawPath(arc, arcPaint);

        using var pointPaint = new SkPaint();
        pointPaint.AntiAlias = true;
        pointPaint.StrokeWidth = 8;
        pointPaint.StrokeCap = SkPaint.Cap.Round;
        pointPaint.Color = SkColor.FromArgb(255, 0, 255, 0);

        float finalAngle = startAngle + sweepAngle;
        float middleAngle = startAngle + 0.5f * sweepAngle;
        float weight = MathF.Cos(DegreesToRadians(sweepAngle) / 2);
        var p0 = P(r * MathF.Cos(DegreesToRadians(startAngle)),
                   r * MathF.Sin(DegreesToRadians(startAngle)));
        float d = r / weight;
        var p1 = P(d * MathF.Cos(DegreesToRadians(middleAngle)),
                   d * MathF.Sin(DegreesToRadians(middleAngle)));
        var p2 = P(r * MathF.Cos(DegreesToRadians(finalAngle)),
                   r * MathF.Sin(DegreesToRadians(finalAngle)));
        p0 += center;
        p1 += center;
        p2 += center;

        canvas.DrawLine(p0.X, p0.Y, p1.X, p1.Y, paint);
        canvas.DrawLine(p1.X, p1.Y, p2.X, p2.Y, paint);

        const int N = 16;
        for (int i = 0; i <= N; ++i)
        {
            var p = Conic(p0, p1, p2, weight, (float)i / N);
            canvas.DrawPoint(p.X, p.Y, pointPaint);
        }
        pointPaint.Color = SkColor.FromArgb(255, 255, 0, 0);
        canvas.DrawPoint(p0.X, p0.Y, pointPaint);
        canvas.DrawPoint(p1.X, p1.Y, pointPaint);
        canvas.DrawPoint(p2.X, p2.Y, pointPaint);

        using var weightedQuadratic = new SkPathBuilder();
        weightedQuadratic.MoveTo(p0);
        weightedQuadratic.ConicTo(p1, p2, weight);
        paint.Color = SkColors.Yellow;
        paint.StrokeWidth = 2.5f;
        canvas.DrawPath(weightedQuadratic.Detach(), paint);
    }

    [Fiddle(256, 170)]
    static void Stroke_Width(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        foreach (var antialias in new[] { false, true })
        {
            paint.AntiAlias = antialias;
            for (int width = 0; width <= 4; ++width)
            {
                float offset = (antialias ? 100 : 0) + width * 20;
                paint.StrokeWidth = width * 0.25f;
                canvas.DrawLine(10 + offset, 10, 20 + offset, 60, paint);
                canvas.DrawLine(10 + offset, 110, 60 + offset, 160, paint);
            }
        }
    }

    [Fiddle(1400, 740)]
    static void strokerect_gm(SkCanvas canvas)
    {
        const float kStrokeWidth = 20;
        const float FLT_EPSILON = 1.1920929e-7f;
        SkPaint.Join[] gJoins = [SkPaint.Join.Miter, SkPaint.Join.Round, SkPaint.Join.Bevel];
        const float W = 80;
        const float H = 80;
        SkRect[] gRects =
        [
            R(0, 0, W, H),
            R(W, 0, 0, H),
            R(0, H, W, 0),
            R(0, 0, kStrokeWidth, H),
            R(0, 0, W, kStrokeWidth),
            R(0, 0, kStrokeWidth / 2, kStrokeWidth / 2),
            R(0, 0, W, 0),
            R(0, 0, 0, H),
            R(0, 0, 0, 0),
            R(0, 0, W, FLT_EPSILON),
            R(0, 0, FLT_EPSILON, H),
            R(0, 0, FLT_EPSILON, FLT_EPSILON),
        ];
        canvas.Translate(kStrokeWidth * 3 / 2, kStrokeWidth * 3 / 2);
        for (int doFill = 0; doFill <= 1; ++doFill)
        {
            var style = doFill != 0 ? SkPaint.Style.StrokeAndFill : SkPaint.Style.Stroke;
            for (int i = 0; i < gJoins.Length; ++i)
            {
                var join = gJoins[i];
                for (int j = 0; j < gRects.Length; ++j)
                {
                    using var acr = new SkAutoCanvasRestore(canvas, true);
                    canvas.Translate(
                        j * (W + 2 * kStrokeWidth),
                        (i + doFill * gJoins.Length) * (H + 2 * kStrokeWidth));
                    var rect = gRects[j];

                    using var path = SkPath.Rect(rect);
                    using var paint = new SkPaint();

                    paint.StrokeWidth = kStrokeWidth;
                    paint.SetStyle(style);
                    paint.StrokeJoin = join;
                    using var fillPath = SkPathUtils.FillPathWithPaint(path, paint);

                    paint.AntiAlias = true;
                    paint.Color = 0xFF8C8A8C;
                    canvas.DrawRect(rect, paint);

                    paint.SetStyle(SkPaint.Style.Stroke);
                    paint.StrokeWidth = 0;
                    paint.Color = SkColors.Red;
                    canvas.DrawPath(fillPath, paint);

                    paint.StrokeWidth = 3;
                    paint.StrokeJoin = SkPaint.Join.Miter;
                    int n = fillPath.CountPoints();
                    var points = new SkPoint[n];
                    fillPath.GetPoints(points);
                    canvas.DrawPoints(SkCanvas.PointMode.Points, points, paint);
                }
            }
        }
    }

    struct TurtleState { public float X, Y, H; public bool P; }

    const string TurtleInput = "uf100+91dr180|f3+2|+89uf60+90r2$f20-90dr60|f1+6|u-90f20$-90f50-90f30d+180f60uf1000";

    static char At(int i) => i < TurtleInput.Length ? TurtleInput[i] : '\0';

    static int Atoi(int i)
    {
        int n = 0;
        while (At(i) is >= '0' and <= '9') n = n * 10 + (At(i++) - '0');
        return n;
    }

    static int Eval(SkCanvas canvas, SkPaint paint, ref TurtleState t, int s, char e, ref float dist, ref float l, bool pt)
    {
        while (At(s) != e)
        {
            switch (At(s++))
            {
                case 'u': t.P = false; break;
                case 'd': t.P = true; break;
                case '+': t.H += Atoi(s); break;
                case '-': t.H -= Atoi(s); break;
                case 'f':
                {
                    float d = Atoi(s);
                    d = MathF.Min(d, l);
                    dist += d; l -= d;
                    float r = t.H * 0.01745329f;
                    var nt = new TurtleState { X = t.X + MathF.Sin(r) * d, Y = t.Y - MathF.Cos(r) * d, H = t.H, P = t.P };
                    if (pt && t.P) canvas.DrawLine(t.X, t.Y, nt.X, nt.Y, paint);
                    t = nt;
                    break;
                }
                case 'r':
                {
                    int c = Atoi(s);
                    while (At(s) is >= '0' and <= '9') { ++s; }
                    var n = s + 1;
                    for (int i = 0; i < c; ++i) { n = Eval(canvas, paint, ref t, s + 1, At(s), ref dist, ref l, pt); }
                    s = n;
                    break;
                }
            }
        }
        return s + 1;
    }

    [Fiddle(256, 256)]
    static void Turtle(SkCanvas canvas)
    {
        const double frame = 0.5;
        canvas.Clear(SkColors.White);

        using var paint = new SkPaint();
        paint.Color = SkColors.Black;
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeWidth = 0;

        var t = new TurtleState { X = 128, Y = 128, H = 0, P = true };
        float totalDist = 0;
        float l = 1E9f;
        Eval(canvas, paint, ref t, 0, '\0', ref totalDist, ref l, false);

        l = (float)frame * totalDist;
        t = new TurtleState { X = 128, Y = 128, H = 0, P = true };
        Eval(canvas, paint, ref t, 0, '\0', ref totalDist, ref l, true);
    }

    struct Scratch { public SkPoint A, B, C, R, P; }

    static SkPath MakeCubicSplineInterpolation(ReadOnlySpan<SkPoint> pts)
    {
        int N = pts.Length;
        using var path = new SkPathBuilder();
        if (N < 2)
        {
            return path.Detach();
        }
        if (N == 2)
        {
            path.MoveTo(pts[0]);
            path.LineTo(pts[1]);
            return path.Detach();
        }
        int n = N - 1;
        var s = new Scratch[n];
        s[0].A = P(0, 0);
        s[0].B = P(2, 2);
        s[0].C = P(1, 1);
        s[0].R = P(pts[0].X + 2 * pts[1].X, pts[0].Y + 2 * pts[1].Y);
        for (int i = 1; i < n - 1; ++i)
        {
            s[i].A = P(1, 1);
            s[i].B = P(4, 4);
            s[i].C = P(1, 1);
            s[i].R = P(4 * pts[i].X + 2 * pts[i + 1].X, 4 * pts[i].Y + 2 * pts[i + 1].Y);
        }
        s[n - 1].A = P(2, 2);
        s[n - 1].B = P(7, 7);
        s[n - 1].C = P(0, 0);
        s[n - 1].R = P(8 * pts[n - 1].X + pts[N - 1].X, 8 * pts[n - 1].Y + pts[N - 1].Y);
        for (int i = 1; i < n; i++)
        {
            float mx = s[i].A.X / s[i - 1].B.X;
            float my = s[i].A.Y / s[i - 1].B.Y;
            s[i].B -= P(mx * s[i - 1].C.X, my * s[i - 1].C.Y);
            s[i].R -= P(mx * s[i - 1].R.X, my * s[i - 1].R.Y);
        }
        s[n - 1].P = P(s[n - 1].R.X / s[n - 1].B.X, s[n - 1].R.Y / s[n - 1].B.Y);
        for (int i = N - 3; i >= 0; --i)
        {
            s[i].P = P((s[i].R.X - s[i].C.X * s[i + 1].P.X) / s[i].B.X,
                       (s[i].R.Y - s[i].C.Y * s[i + 1].P.Y) / s[i].B.Y);
        }

        path.MoveTo(pts[0]);
        for (int i = 0; i < n - 1; i++)
        {
            var q = P(2 * pts[i + 1].X - s[i + 1].P.X, 2 * pts[i + 1].Y - s[i + 1].P.Y);
            path.CubicTo(s[i].P, q, pts[i + 1]);
        }
        var last = P(0.5f * (pts[N - 1].X + s[n - 1].P.X),
                     0.5f * (pts[N - 1].Y + s[n - 1].P.Y));
        path.CubicTo(s[n - 1].P, last, pts[n]);
        return path.Detach();
    }

    [Fiddle(1024, 1024)]
    static void SmoothBezierSplineInterpolation(SkCanvas canvas)
    {
        using var p = new SkPaint();
        p.Color = SkColors.Red;
        p.AntiAlias = true;
        p.SetStyle(SkPaint.Style.Stroke);
        p.StrokeWidth = 3;
        p.StrokeCap = SkPaint.Cap.Round;

        SkPoint[] pts =
        [
            P(62, 511), P(162, 605), P(262, 610), P(362, 402), P(462, 959),
            P(562, 58), P(662, 272), P(762, 99), P(862, 759), P(962, 945),
        ];

        using var spline = MakeCubicSplineInterpolation(pts);
        canvas.DrawPath(spline, p);

        p.StrokeWidth = 10;
        p.Color = SkColors.Black;
        canvas.DrawPoints(SkCanvas.PointMode.Points, pts, p);
    }

    [Fiddle(256, 256)]
    static void SkParsePath_FromSVGString(SkCanvas canvas)
    {
        const string pathString =
            "M 243 128 " +
            "L 24 178 " +
            "L 200 38 " +
            "L 102 240 " +
            "L 102 16 " +
            "L 200 218 " +
            "L 24 78 " +
            "Z";
        using var path = SkParsePath.FromSVGString(pathString) ?? new SkPath();
        using var paint = new SkPaint();
        paint.AntiAlias = true;
        paint.SetStyle(SkPaint.Style.Stroke);
        paint.StrokeCap = SkPaint.Cap.Round;
        paint.StrokeWidth = 2;
        canvas.DrawPath(path, paint);
    }
}
