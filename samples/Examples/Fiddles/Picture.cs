// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
namespace NSkia.Examples;

static class PictureFiddles
{
    static SkPicture RecordSquares(SkRect bounds)
    {
        using var recorder = new SkPictureRecorder();
        var pictureCanvas = recorder.BeginRecording(bounds)!;
        using var paint = new SkPaint();
        pictureCanvas.DrawRect(SkRect.MakeWH(200, 200), paint);
        paint.Color = SkColors.White;
        pictureCanvas.DrawRect(SkRect.MakeLTRB(20, 20, 180, 180), paint);
        return recorder.FinishRecordingAsPicture()!;
    }

    [Fiddle(256, 256)]
    static void Picture_MakeFromStream(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(0, 0, 256, 256));
        using var writableStream = new SkDynamicMemoryWStream();
        // The picture has no images, so the PNG image procs of the C++ example are left unset.
        using var sProcs = new SkSerialProcs();
        picture.Serialize(writableStream, sProcs);
        using var readableStream = writableStream.DetachAsStream();
        using var dProcs = new SkDeserialProcs();
        using var copy = SkPicture.MakeFromStream(readableStream, dProcs)!;
        copy.Playback(canvas);
    }

    [Fiddle(256, 256)]
    static void Picture_playback(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(0, 0, 256, 256));
        picture.Playback(canvas);
    }

    [Fiddle(256, 256)]
    static void picture_shader(SkCanvas canvas)
    {
        static void DrawCentered(string s, SkFont font, SkColor color, SkPoint xy, SkCanvas c)
        {
            using var b = SkTextBlob.MakeFromString(s, font)!;
            var bounds = b.Bounds;
            xy -= SkPoint.Make(bounds.CenterX, bounds.CenterY);
            using var p = new SkPaint { Color = color };
            c.DrawTextBlob(b, xy.X, xy.Y, p);
        }
        static SkPoint FromPolarDeg(float r, float d)
        {
            var a = d * 0.017453292519943295f;
            return SkPoint.Make(r * MathF.Cos(a), r * MathF.Sin(a));
        }
        static void DrawWheel(SkCanvas c)
        {
            const float scale = 512;
            var saveCount = c.Save();
            c.Translate(0.5f * scale, 0.5f * scale);
            using var p = new SkPaint { AntiAlias = true, Color = SkColors.White };
            c.DrawCircle(0.0f, 0.0f, scale * 0.475f, p);
            var rot = SkMatrix.Create();
            rot.SetRotate(90.0f);
            using var sweep = SkShaders.SweepGradient(SkPoint.Make(0, 0), 0, 360,
                [SkColors4f.Red, SkColors4f.Yellow, SkColors4f.Green, SkColors4f.Cyan,
                 SkColors4f.Blue, SkColors4f.Magenta, SkColors4f.Red], [], SkTileMode.Clamp, localMatrix: rot);
            p.Shader = sweep;
            p.StrokeWidth = 0.05f * scale;
            p.SetStyle(SkPaint.Style.Stroke);
            c.DrawCircle(0.0f, 0.0f, 0.475f * scale, p);
            using var f = Fiddle.Font(0.28125f * scale);
            DrawCentered("K", f, SkColors.Black, SkPoint.Make(0.0f, 0.0f), c);
            DrawCentered("R", f, SkColors.Red, FromPolarDeg(0.3f * scale, 90), c);
            DrawCentered("G", f, SkColors.Green, FromPolarDeg(0.3f * scale, 210), c);
            DrawCentered("B", f, SkColors.Blue, FromPolarDeg(0.3f * scale, 330), c);
            DrawCentered("C", f, SkColors.Cyan, FromPolarDeg(0.3f * scale, 270), c);
            DrawCentered("M", f, SkColors.Magenta, FromPolarDeg(0.3f * scale, 30), c);
            DrawCentered("Y", f, SkColors.Yellow, FromPolarDeg(0.3f * scale, 150), c);
            c.RestoreToCount(saveCount);
        }
        canvas.Clear(SkColors.White);
        var matrix = SkMatrix.Create();
        matrix.SetScale(0.25f, 0.25f);
        matrix.PreRotate(30.0f);
        using var paint = new SkPaint();
        using var rec = new SkPictureRecorder();
        DrawWheel(rec.BeginRecording(512, 512)!);
        using var picture = rec.FinishRecordingAsPicture()!;
        using var shader = picture.MakeShader(SkTileMode.Repeat, SkTileMode.Repeat, SkFilterMode.Nearest, matrix, null);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Picture_serialize(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(0, 0, 256, 256));
        using var sProcs = new SkSerialProcs();
        using var readableData = picture.Serialize(sProcs)!;
        using var copy = SkPicture.MakeFromData(readableData.ByteSpan)!;
        copy.Playback(canvas);
    }

    [Fiddle(256, 256)]
    static void Picture_MakeFromData(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(0, 0, 256, 256));
        using var writableStream = new SkDynamicMemoryWStream();
        // The picture has no images, so the PNG image procs of the C++ example are left unset.
        using var sProcs = new SkSerialProcs();
        picture.Serialize(writableStream, sProcs);
        using var readableData = writableStream.DetachAsData();
        using var dProcs = new SkDeserialProcs();
        using var copy = SkPicture.MakeFromData(readableData, dProcs)!;
        copy.Playback(canvas);
    }

    [Fiddle(256, 256)]
    static void Picture_cullRect(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(64, 64, 192, 192));
        picture.Playback(canvas);
        using var paint = new SkPaint { Color = 0x40404040 };
        paint.SetBlendMode(SkBlendMode.Modulate);
        canvas.DrawRect(picture.CullRect, paint);
    }

    [Fiddle(256, 256)]
    static void Picture_serialize_2(SkCanvas canvas)
    {
        using var picture = RecordSquares(SkRect.MakeLTRB(0, 0, 256, 256));
        using var writableStream = new SkDynamicMemoryWStream();
        using var sProcs = new SkSerialProcs();
        picture.Serialize(writableStream, sProcs);
        using var readableData = writableStream.DetachAsData()!;
        using var copy = SkPicture.MakeFromData(readableData.ByteSpan)!;
        copy.Playback(canvas);
    }
}
