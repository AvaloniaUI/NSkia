using SkiaSharp;

namespace Avalonia.NSkia.Benchmarks;

/// <summary>
/// The scenarios <see cref="Compare"/> runs. Each one is written twice, with each library's usual API, and both
/// versions draw the same thing (<c>--verify</c> checks it).
/// </summary>
public static class Scenarios
{
    static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "DejaVuSans.ttf");
    const string Text = "The quick brown fox jumps over the lazy dog";

    static byte[]? s_png;

    /// <summary>A 256 x 256 PNG, encoded once and decoded by both libraries.</summary>
    static byte[] Png => s_png ??= MakePng();

    /// <summary>Results that must not be optimized away.</summary>
    public static float Sink;

    static byte[] MakePng()
    {
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(256, 256, SkColorSpace.SRGB))!;
        var canvas = surface.Canvas;
        using var paint = new SkPaint { AntiAlias = true };
        using (var shader = SkShaders.LinearGradient(new SkPoint(), new SkPoint { X = 256, Y = 256 },
                   [SkColor.FromRgb(0x42, 0x85, 0xF4), SkColor.FromRgb(0xFB, 0xBC, 0x05)], [], SkTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawPaint(paint);
        }
        paint.Shader = null;
        paint.Color = SkColor.FromRgb(0xEA, 0x43, 0x35);
        canvas.DrawCircle(96, 96, 64, paint);
        using var image = surface.MakeImageSnapshot()!;
        using var options = new SkPngEncoder.Options();
        using var data = SkPngEncoder.Encode(null, image, options)!;
        return data.ByteSpan.ToArray();
    }

    static (float L, float T) Cell(int i) => ((i * 37) % 488, (i * 91) % 488);

    public static IReadOnlyList<Scenario> All { get; } =
    [
        new("DrawRects", true,
            n =>
            {
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColor.FromArgb(160, 200, 30, 30) });
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 1000; i++)
                    {
                        var (l, t) = Cell(i);
                        canvas.DrawRect(new SkRect { Left = l, Top = t, Right = l + 24, Bottom = t + 24 }, paint);
                    }
                };
            },
            s =>
            {
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = new SKColor(200, 30, 30, 160) });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 1000; i++)
                    {
                        var (l, t) = Cell(i);
                        canvas.DrawRect(new SKRect(l, t, l + 24, t + 24), paint);
                    }
                };
            }),

        new("DrawCircles", true,
            n =>
            {
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColor.FromArgb(160, 30, 120, 200) });
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 500; i++)
                    {
                        var (l, t) = Cell(i);
                        canvas.DrawCircle(l + 12, t + 12, 4 + i % 9, paint);
                    }
                };
            },
            s =>
            {
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = new SKColor(30, 120, 200, 160) });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 500; i++)
                    {
                        var (l, t) = Cell(i);
                        canvas.DrawCircle(l + 12, t + 12, 4 + i % 9, paint);
                    }
                };
            }),

        new("DrawPath", true,
            n =>
            {
                using var builder = new SkPathBuilder();
                builder.MoveTo(256, 56);
                for (var i = 1; i <= 10; i++)
                {
                    var a = i * MathF.PI / 5;
                    var r = i % 2 == 0 ? 200 : 80;
                    builder.CubicTo(256, 256, 256 + r * MathF.Sin(a) * 0.5f, 256 - r * MathF.Cos(a) * 0.5f, 256 + r * MathF.Sin(a), 256 - r * MathF.Cos(a));
                }
                builder.Close();
                var path = n.Own(builder.Detach());
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColor.FromArgb(40, 20, 140, 60), StrokeWidth = 3 });
                paint.SetStyle(SkPaint.Style.Stroke);
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 50; i++)
                    {
                        canvas.Save();
                        canvas.Rotate(i * 7.2f, 256, 256);
                        canvas.DrawPath(path, paint);
                        canvas.Restore();
                    }
                };
            },
            s =>
            {
                using var builder = new SKPathBuilder();
                builder.MoveTo(256, 56);
                for (var i = 1; i <= 10; i++)
                {
                    var a = i * MathF.PI / 5;
                    var r = i % 2 == 0 ? 200 : 80;
                    builder.CubicTo(256, 256, 256 + r * MathF.Sin(a) * 0.5f, 256 - r * MathF.Cos(a) * 0.5f, 256 + r * MathF.Sin(a), 256 - r * MathF.Cos(a));
                }
                builder.Close();
                var path = s.Own(builder.Detach());
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = new SKColor(20, 140, 60, 40), StrokeWidth = 3, Style = SKPaintStyle.Stroke });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 50; i++)
                    {
                        canvas.Save();
                        canvas.RotateDegrees(i * 7.2f, 256, 256);
                        canvas.DrawPath(path, paint);
                        canvas.Restore();
                    }
                };
            }),

        new("BuildPath", false,
            n =>
            {
                var builder = n.Own(new SkPathBuilder());
                n.Run = () =>
                {
                    builder.MoveTo(0, 0);
                    for (var i = 0; i < 100; i++) builder.LineTo(i, i * 2).QuadTo(i, 0, i + 1, i);
                    using var path = builder.Detach();
                };
            },
            s =>
            {
                var builder = s.Own(new SKPathBuilder());
                s.Run = () =>
                {
                    builder.MoveTo(0, 0);
                    for (var i = 0; i < 100; i++)
                    {
                        builder.LineTo(i, i * 2);
                        builder.QuadTo(i, 0, i + 1, i);
                    }
                    using var path = builder.Detach();
                };
            }),

        new("PaintSetters", false,
            n =>
            {
                var paint = n.Own(new SkPaint());
                n.Run = () =>
                {
                    for (var i = 0; i < 100; i++)
                    {
                        paint.Color = new SkColor((uint)i | 0xFF000000);
                        paint.StrokeWidth = i;
                        paint.AntiAlias = (i & 1) == 0;
                    }
                };
            },
            s =>
            {
                var paint = s.Own(new SKPaint());
                s.Run = () =>
                {
                    for (var i = 0; i < 100; i++)
                    {
                        paint.Color = new SKColor((uint)i | 0xFF000000);
                        paint.StrokeWidth = i;
                        paint.IsAntialias = (i & 1) == 0;
                    }
                };
            }),

        new("ObjectChurn", false,
            n => n.Run = () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    using var paint = new SkPaint { Color = new SkColor((uint)i | 0xFF000000) };
                }
            },
            s => s.Run = () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    using var paint = new SKPaint { Color = new SKColor((uint)i | 0xFF000000) };
                }
            }),

        new("DrawText", true,
            n =>
            {
                var typeface = SkFontMgr.Default.MakeFromFile(FontPath) ?? throw new InvalidOperationException(FontPath);
                var font = n.Own(new SkFont(typeface, 18));
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColors.Black });
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 20; i++) canvas.DrawString(Text, 8, 24 + i * 24, font, paint);
                };
            },
            s =>
            {
                var typeface = s.Own(SKTypeface.FromFile(FontPath) ?? throw new InvalidOperationException(FontPath));
                var font = s.Own(new SKFont(typeface, 18));
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = SKColors.Black });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 20; i++) canvas.DrawText(Text, 8, 24 + i * 24, SKTextAlign.Left, font, paint);
                };
            }),

        new("MakeTextBlob", false,
            n =>
            {
                var typeface = SkFontMgr.Default.MakeFromFile(FontPath) ?? throw new InvalidOperationException(FontPath);
                var font = n.Own(new SkFont(typeface, 18));
                n.Run = () =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        using var blob = SkTextBlob.MakeFromString(Text, font);
                    }
                };
            },
            s =>
            {
                var typeface = s.Own(SKTypeface.FromFile(FontPath) ?? throw new InvalidOperationException(FontPath));
                var font = s.Own(new SKFont(typeface, 18));
                s.Run = () =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        using var blob = SKTextBlob.Create(Text, font);
                    }
                };
            }),

        new("LinearGradient", true,
            n =>
            {
                var paint = n.Own(new SkPaint());
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        using var shader = SkShaders.LinearGradient(new SkPoint { X = i }, new SkPoint { X = 512, Y = 512 - i },
                            [SkColor.FromRgb(255, 0, 0), SkColor.FromRgb(0, 255, 0), SkColor.FromRgb(0, 0, 255)], [], SkTileMode.Clamp);
                        paint.Shader = shader;
                        canvas.DrawRect(new SkRect { Right = 512, Bottom = 512 }, paint);
                    }
                };
            },
            s =>
            {
                var paint = s.Own(new SKPaint());
                var colors = new[] { new SKColor(255, 0, 0), new SKColor(0, 255, 0), new SKColor(0, 0, 255) };
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        using var shader = SKShader.CreateLinearGradient(new SKPoint(i, 0), new SKPoint(512, 512 - i), colors, null, SKShaderTileMode.Clamp);
                        paint.Shader = shader;
                        canvas.DrawRect(new SKRect(0, 0, 512, 512), paint);
                    }
                };
            }),

        new("DrawImageScaled", true,
            n =>
            {
                using var data = SkData.MakeWithCopy(Png)!;
                using var deferred = SkImages.DeferredFromEncodedData(data) ?? throw new InvalidOperationException("decode");
                var image = n.Own(deferred.MakeRasterImage(null) ?? throw new InvalidOperationException("raster"));
                var sampling = new SkSamplingOptions(SkFilterMode.Linear);
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 10; i++) canvas.DrawImageRect(image, new SkRect { Right = 512, Bottom = 512 }, sampling);
                };
            },
            s =>
            {
                var image = s.Own(SKImage.FromEncodedData(Png).ToRasterImage(true));
                var sampling = new SKSamplingOptions(SKFilterMode.Linear);
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 10; i++) canvas.DrawImage(image, new SKRect(0, 0, 512, 512), sampling);
                };
            }),

        new("BlurLayer", true,
            n =>
            {
                var blur = n.Own(SkImageFilters.Blur(4, 4, null) ?? throw new InvalidOperationException("blur"));
                var layer = n.Own(new SkPaint { ImageFilter = blur });
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(120, 40, 160) });
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    canvas.SaveLayer(null, layer);
                    for (var i = 0; i < 20; i++) canvas.DrawCircle(40 + i * 22, 256, 18, paint);
                    canvas.Restore();
                };
            },
            s =>
            {
                var blur = s.Own(SKImageFilter.CreateBlur(4, 4));
                var layer = s.Own(new SKPaint { ImageFilter = blur });
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = new SKColor(120, 40, 160) });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    canvas.SaveLayer(layer);
                    for (var i = 0; i < 20; i++) canvas.DrawCircle(40 + i * 22, 256, 18, paint);
                    canvas.Restore();
                };
            }),

        new("EncodePng", false,
            n =>
            {
                using var data = SkData.MakeWithCopy(Png)!;
                using var deferred = SkImages.DeferredFromEncodedData(data) ?? throw new InvalidOperationException("decode");
                var image = n.Own(deferred.MakeRasterImage(null) ?? throw new InvalidOperationException("raster"));
                n.Run = () =>
                {
                    using var options = new SkPngEncoder.Options();
                    using var png = SkPngEncoder.Encode(null, image, options);
                };
            },
            s =>
            {
                var image = s.Own(SKImage.FromEncodedData(Png).ToRasterImage(true));
                s.Run = () =>
                {
                    using var png = image.Encode(SKEncodedImageFormat.Png, 100);
                };
            }),

        new("DecodePng", false,
            n => n.Run = () =>
            {
                using var data = SkData.MakeWithCopy(Png)!;
                using var deferred = SkImages.DeferredFromEncodedData(data);
                using var raster = deferred?.MakeRasterImage(null);
            },
            s => s.Run = () =>
            {
                using var deferred = SKImage.FromEncodedData(Png);
                using var raster = deferred?.ToRasterImage(true);
            }),

        new("ReadPixels", false,
            n =>
            {
                var surface = n.Surface;
                var pixels = new byte[Workload.Size * Workload.Size * 4];
                var info = SkImageInfo.MakeN32Premul(Workload.Size, Workload.Size, SkColorSpace.SRGB);
                n.Run = () =>
                {
                    unsafe
                    {
                        fixed (byte* p = pixels) surface.ReadPixels(info, (nint)p, Workload.Size * 4, 0, 0);
                    }
                };
            },
            s =>
            {
                var surface = s.Surface;
                var pixels = new byte[Workload.Size * Workload.Size * 4];
                var info = new SKImageInfo(Workload.Size, Workload.Size, SKImageInfo.PlatformColorType, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
                s.Run = () =>
                {
                    unsafe
                    {
                        fixed (byte* p = pixels) surface.ReadPixels(info, (nint)p, Workload.Size * 4, 0, 0);
                    }
                };
            }),

        new("SaveRestore", false,
            n =>
            {
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    for (var i = 0; i < 1000; i++)
                    {
                        canvas.Save();
                        canvas.Translate(i, i);
                        canvas.Rotate(i);
                        canvas.Scale(1.5f, 1.5f);
                        canvas.Restore();
                    }
                };
            },
            s =>
            {
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    for (var i = 0; i < 1000; i++)
                    {
                        canvas.Save();
                        canvas.Translate(i, i);
                        canvas.RotateDegrees(i);
                        canvas.Scale(1.5f, 1.5f);
                        canvas.Restore();
                    }
                };
            }),

        new("MatrixMath", false,
            n =>
            {
                var step = SkMatrix.Concat(SkMatrix.RotateDeg(3), SkMatrix.Scale(1.001f, 0.999f));
                n.Run = () =>
                {
                    var m = new SkMatrix();
                    var p = new SkPoint { X = 1, Y = 1 };
                    for (var i = 0; i < 100; i++)
                    {
                        m = SkMatrix.Concat(m, step);
                        p = m.MapPoint(p);
                    }
                    Sink = p.X;
                };
            },
            s =>
            {
                var step = SKMatrix.Concat(SKMatrix.CreateRotationDegrees(3), SKMatrix.CreateScale(1.001f, 0.999f));
                s.Run = () =>
                {
                    var m = SKMatrix.Identity;
                    var p = new SKPoint(1, 1);
                    for (var i = 0; i < 100; i++)
                    {
                        m = SKMatrix.Concat(m, step);
                        p = m.MapPoint(p);
                    }
                    Sink = p.X;
                };
            }),

        new("PathOpUnion", true,
            n =>
            {
                using var a = new SkPathBuilder();
                a.AddCircle(new SkPoint { X = 220, Y = 256 }, 120);
                using var b = new SkPathBuilder();
                b.AddCircle(new SkPoint { X = 300, Y = 256 }, 120);
                var one = n.Own(a.Detach());
                var two = n.Own(b.Detach());
                var paint = n.Own(new SkPaint { AntiAlias = true, Color = SkColor.FromRgb(60, 60, 60) });
                var canvas = n.Canvas;
                n.Run = () =>
                {
                    using var union = SkPathOps.Op(one, two, SkPathOp.Union);
                    if (union != null) canvas.DrawPath(union, paint);
                };
            },
            s =>
            {
                using var a = new SKPathBuilder();
                a.AddCircle(220, 256, 120);
                using var b = new SKPathBuilder();
                b.AddCircle(300, 256, 120);
                var one = s.Own(a.Detach());
                var two = s.Own(b.Detach());
                var paint = s.Own(new SKPaint { IsAntialias = true, Color = new SKColor(60, 60, 60) });
                var canvas = s.Canvas;
                s.Run = () =>
                {
                    using var union = one.Op(two, SKPathOp.Union);
                    if (union != null) canvas.DrawPath(union, paint);
                };
            }),
    ];
}
