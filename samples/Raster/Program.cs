using Avalonia.NSkia;

// Draws a scene to a raster surface and writes it as PNG. No windowing dependency.
var output = args.Length > 0 ? args[0] : "out.png";

var info = SkImageInfo.MakeN32Premul(512, 384, SkColorSpace.SRGB);
using var surface = SkSurfaces.Raster(info) ?? throw new InvalidOperationException("Could not create a raster surface");
var canvas = surface.Canvas;
canvas.Clear(SkColor.FromRgb(250, 248, 240));

using var paint = new SkPaint { AntiAlias = true };

// Linear gradient background band.
using var gradient = SkShaders.LinearGradient(
    new SkPoint { X = 0, Y = 0 }, new SkPoint { X = 512, Y = 0 },
    [SkColor.FromRgb(0x1E, 0x88, 0xE5), SkColor.FromRgb(0x8E, 0x24, 0xAA)],
    [], SkTileMode.Clamp);
paint.Shader = gradient;
canvas.DrawRect(new SkRect { Left = 0, Top = 0, Right = 512, Bottom = 96 }, paint);
paint.Shader = null;

// Shapes.
paint.Color = SkColor.FromRgb(0xE5, 0x39, 0x35);
canvas.DrawCircle(110, 220, 70, paint);

paint.Color = SkColor.FromRgb(0x43, 0xA0, 0x47);
canvas.DrawRoundRect(new SkRect { Left = 210, Top = 150, Right = 350, Bottom = 290 }, 24, 24, paint);

using var builder = new SkPathBuilder();
builder.MoveTo(420, 150).LineTo(490, 290).LineTo(350 + 5, 290).Close();
using var path = builder.Detach();
paint.Color = SkColor.FromRgb(0xFB, 0x8C, 0x00);
canvas.DrawPath(path, paint);

// Stroke.
paint.SetStyle(SkPaint.Style.Stroke);
paint.StrokeWidth = 6;
paint.Color = SkColor.FromRgb(0x21, 0x21, 0x21);
canvas.DrawLine(30, 330, 482, 330, paint);
paint.SetStyle(SkPaint.Style.Fill);

// Text with the default font manager.
using var font = new SkFont(SkTypeface.Default, 28);
paint.Color = SkColor.FromRgb(255, 255, 255);
canvas.DrawString("NSkia", 24, 60, font, paint);

using var image = surface.MakeImageSnapshot() ?? throw new InvalidOperationException("Snapshot failed");
using var options = new SkPngEncoder.Options();
using var png = SkPngEncoder.Encode(null, image, options) ?? throw new InvalidOperationException("PNG encoding failed");
File.WriteAllBytes(output, png.ByteSpan);
Console.WriteLine($"Wrote {output} ({png.Size} bytes)");
