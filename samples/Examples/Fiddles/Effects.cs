// Ported from Skia's docs/examples (BSD 3-Clause, see samples/Examples/LICENSE-skia).
using System.Runtime.InteropServices;

namespace NSkia.Examples;

static class EffectsFiddles
{
    [Fiddle(256, 4352)]
    static void BlendModes(SkCanvas canvas)
    {
        static void DrawBG(SkCanvas canvas)
        {
            var white = new SkColor4f { R = 1, G = 1, B = 1, A = 1 };
            using var rad = SkShaders.RadialGradient(SkPoint.Make(128, 128), 128,
                [white, white, white with { A = 0 }], [], SkTileMode.Clamp);
            var rotMtx = SkMatrix.Create();
            rotMtx.SetRotate(-90, 128, 128);
            using var sweep = SkShaders.SweepGradient(SkPoint.Make(128, 128), 0, 360,
                [SkColors4f.Magenta, SkColors4f.Red, SkColors4f.Yellow, SkColors4f.Green, SkColors4f.Cyan, SkColors4f.Blue, SkColors4f.Magenta],
                [], SkTileMode.Clamp, localMatrix: rotMtx);
            using var comp = SkShaders.Blend(SkBlendMode.Modulate, rad, sweep);
            using var p = new SkPaint { Shader = comp };
            canvas.DrawPaint(p);
        }
        SkBlendMode[] blendModes =
        [
            SkBlendMode.Dst, SkBlendMode.Src, SkBlendMode.SrcOver, SkBlendMode.DstOver, SkBlendMode.SrcIn,
            SkBlendMode.DstIn, SkBlendMode.SrcOut, SkBlendMode.DstOut, SkBlendMode.SrcATop, SkBlendMode.DstATop,
            SkBlendMode.Xor, SkBlendMode.Plus, SkBlendMode.Modulate, SkBlendMode.Screen, SkBlendMode.Overlay,
            SkBlendMode.Darken, SkBlendMode.Lighten,
        ];
        using var labelPaint = new SkPaint { AntiAlias = true };
        using var font = Fiddle.Font(12);
        foreach (var mode in blendModes)
        {
            using var layerPaint = new SkPaint();
            layerPaint.SetBlendMode(mode);
            canvas.Save();
            canvas.ClipRect(SkRect.MakeWH(256, 256));
            DrawBG(canvas);
            canvas.SaveLayer(null, layerPaint);
            const float r = 80;
            using var discP = new SkPaint { AntiAlias = true };
            discP.SetBlendMode(SkBlendMode.Plus);
            discP.Color = SkColors.Green; canvas.DrawCircle(128, r, r, discP);
            discP.Color = SkColors.Red; canvas.DrawCircle(r, 256 - r, r, discP);
            discP.Color = SkColors.Blue; canvas.DrawCircle(256 - r, 256 - r, r, discP);
            canvas.Restore();
            canvas.DrawString(SkBlendModeFunctions.SkBlendModeName(mode), 10, 10, font, labelPaint);
            canvas.Restore();
            canvas.Translate(0, 256);
        }
    }

    [Fiddle(256, 256)]
    static void Blend_Mode_Methods(SkCanvas canvas)
    {
        using var normal = new SkPaint { Color = 0xFF58a889 };
        using var blender = new SkPaint { Color = 0xFF8958a8 };
        canvas.Clear(SkColors.Transparent);
        foreach (var m in new[] { SkBlendMode.SrcOver, SkBlendMode.SrcIn, SkBlendMode.SrcOut })
        {
            normal.SetBlendMode(SkBlendMode.SrcOver);
            canvas.DrawOval(SkRect.MakeXYWH(30, 30, 30, 80), normal);
            blender.SetBlendMode(m);
            canvas.DrawOval(SkRect.MakeXYWH(10, 50, 80, 30), blender);
            canvas.Translate(70, 70);
        }
    }

    [Fiddle(256, 256)]
    static void Darken(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.White, SkColors4f.Black], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = shader };
        paint.SetBlendMode(SkBlendMode.Darken);
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Dst(SkCanvas canvas)
    {
        ReadOnlySpan<SkRSXform> xforms = [SkRSXform.Make(.5f, 0, 0, 0), SkRSXform.Make(0, .5f, 125, 128)];
        ReadOnlySpan<SkRect> tex = [SkRect.MakeLTRB(0, 0, 250, 250), SkRect.MakeLTRB(0, 0, 250, 250)];
        ReadOnlySpan<uint> colors = [0x7f55aa00, 0x7f3333bf];
        var sampling = new SkSamplingOptions();
        canvas.DrawAtlas(Fiddle.Image, xforms, tex, colors, SkBlendMode.Src, sampling, null, null);
        canvas.Translate(128, 0);
        canvas.DrawAtlas(Fiddle.Image, xforms, tex, colors, SkBlendMode.Dst, sampling, null, null);
    }

    [Fiddle(256, 256)]
    static void Difference(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawImage(Fiddle.Image, 128, 0);
        canvas.DrawImage(Fiddle.Image, 0, 128);
        canvas.DrawImage(Fiddle.Image, 128, 128);
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(0x80bb9977, SkBlendMode.Difference);
    }

    [Fiddle(256, 256)]
    static void Dst_Over(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.DstOver);
    }

    [Fiddle(256, 256)]
    static void Dst_Atop(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.SrcATop);
    }

    [Fiddle(256, 256)]
    static void Lighten(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Black, SkColors4f.White], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = shader };
        paint.SetBlendMode(SkBlendMode.Lighten);
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Multiply(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawImage(Fiddle.Image, 128, 0);
        canvas.DrawImage(Fiddle.Image, 0, 128);
        canvas.DrawImage(Fiddle.Image, 128, 128);
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(0x80bb9977, SkBlendMode.Multiply);
    }

    [Fiddle(256, 256)]
    static void Dst_Out(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.DstOut);
    }

    [Fiddle(256, 256)]
    static void Modulate(SkCanvas canvas)
    {
        void DrawSquare(int dx, int dy, SkBlendMode mode, string label)
        {
            using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(128, 0),
                [SkColors4f.Black, SkColors4f.White], [], SkTileMode.Clamp);
            using var paint = new SkPaint { Shader = shader };
            paint.SetBlendMode(mode);
            canvas.Translate(dx, dy);
            canvas.DrawRect(SkRect.MakeLTRB(0, 0, 128, 128), paint);
            paint.SetBlendMode(SkBlendMode.Xor);
            using var font = Fiddle.Font();
            canvas.DrawString(label, 40, 100, font, paint);
        }
        DrawSquare(0, 0, SkBlendMode.Src, "destination");
        DrawSquare(128, 0, SkBlendMode.Src, "");
        DrawSquare(0, 128, SkBlendMode.Src, "");
        canvas.Translate(-128, -128);
        canvas.Rotate(90, 0, 128);
        DrawSquare(0, 0, SkBlendMode.Src, "source");
        DrawSquare(0, -128, SkBlendMode.Modulate, "modulate");
        DrawSquare(-128, 0, SkBlendMode.Multiply, "multiply");
    }

    [Fiddle(256, 256)]
    static void Dst_In(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.DstIn);
    }

    [Fiddle(256, 256)]
    static void Hue(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawColor(0xFF00FF00, SkBlendMode.Hue);
    }

    [Fiddle(256, 256)]
    static void Exclusion(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawImage(Fiddle.Image, 128, 0);
        canvas.DrawImage(Fiddle.Image, 0, 128);
        canvas.DrawImage(Fiddle.Image, 128, 128);
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var shader = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(0x80bb9977, SkBlendMode.Exclusion);
    }

    [Fiddle(256, 256)]
    static void Plus(SkCanvas canvas)
    {
        canvas.DrawColor(SkColors.Black);
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.Plus);
        foreach (var color in new[] { SkColors4f.Red, SkColors4f.Blue, SkColors4f.Green })
        {
            using var shader = SkShaders.RadialGradient(SkPoint.Make(64, 64), 100,
                [color, color.WithAlphaByte(192), color.WithAlphaByte(128), color.WithAlphaByte(0)], [], SkTileMode.Clamp);
            paint.Shader = shader;
            canvas.DrawCircle(64, 64, 100, paint);
            canvas.Translate(64, 64);
        }
    }

    [Fiddle(256, 256)]
    static void Overlay(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.Overlay);
    }

    [Fiddle(256, 256)]
    static void Luminosity(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawColor(0xFF00FF00, SkBlendMode.Luminosity);
    }

    [Fiddle(256, 256)]
    static void Screen(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstATop);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.Screen);
    }

    static SkShader MakeLinearImageShader()
    {
        var sampling = new SkSamplingOptions(SkFilterMode.Linear);
        return Fiddle.Image.MakeShader(SkTileMode.Clamp, SkTileMode.Clamp, sampling)!;
    }

    static SkRuntimeEffect MakeShaderEffect(string sksl)
    {
        using var result = SkRuntimeEffect.MakeForShader(sksl);
        return result.Effect ?? throw new InvalidOperationException(result.ErrorText);
    }

    static void SetUniform<T>(SkRuntimeEffect effect, Span<byte> uniforms, string name, ReadOnlySpan<T> value) where T : unmanaged
    {
        using var uniform = effect.FindUniform(name) ?? throw new ArgumentException(name);
        MemoryMarshal.AsBytes(value).CopyTo(uniforms[(int)uniform.Offset..]);
    }

    [Fiddle(128, 128)]
    static void SkSL_EvaluatingTwoShaders(SkCanvas canvas)
    {
        static SkShader? MakeGradientShader() => SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(128, 0),
            [SkColors4f.White, SkColors4f.Black], [], SkTileMode.Clamp);
        using var imageShader = MakeLinearImageShader();
        const string sksl =
            "uniform shader input_1;" +
            "uniform shader input_2;" +
            "half4 main(float2 coord) {" +
            "  return input_1.eval(coord) * input_2.eval(coord);" +
            "}";
        using var gradient = MakeGradientShader()!;
        using var effect = MakeShaderEffect(sksl);
        using var myShader = effect.MakeShader(null, [imageShader, gradient]);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }

    [Fiddle(128, 128)]
    static void SkSL_EvaluatingNestedShaders(SkCanvas canvas)
    {
        static SkShader? MakeGradientShader()
        {
            const string sksl =
                "half4 main(float2 coord) {" +
                "  float t = coord.x / 128;" +
                "  half4 white = half4(1);" +
                "  half4 black = half4(0,0,0,1);" +
                "  return mix(white, black, t);" +
                "}";
            using var effect = MakeShaderEffect(sksl);
            return effect.MakeShader(null, []);
        }
        using var imageShader = MakeLinearImageShader();
        const string sksl =
            "uniform shader input_1;" +
            "uniform shader input_2;" +
            "half4 main(float2 coord) {" +
            "  return input_1.eval(coord) * input_2.eval(coord);" +
            "}";
        using var gradient = MakeGradientShader()!;
        using var effect = MakeShaderEffect(sksl);
        using var myShader = effect.MakeShader(null, [imageShader, gradient]);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }

    [Fiddle(384, 128)]
    static void SkSL_RawImageShaders(SkCanvas canvas)
    {
        static SkImage? MakeImage(SkRuntimeEffect effect, SkImageInfo info)
        {
            using var surface = SkSurfaces.Raster(info)!;
            var canvas = surface.Canvas;
            using var shader = effect.MakeShader(null, []);
            if (shader == null) return null;
            using var paint = new SkPaint { Shader = shader };
            paint.SetBlendMode(SkBlendMode.Src);
            canvas.DrawPaint(paint);
            return surface.MakeImageSnapshot();
        }
        var imageInfo = SkImageInfo.MakeN32Premul(128, 128);
        using var imageShader = MakeShaderEffect("""
            vec4 main(vec2 p) {
              p = (p / 128) * 2 - 1;
              float len2 = dot(p, p);
              vec3 v = (len2 > 1) ? vec3(0, 0, 1) : vec3(p, sqrt(1 - len2));
              return (v * 0.5 + 0.5).xyz1;
            }
            """);
        using var normalImage = MakeImage(imageShader, imageInfo)!;
        using var litEffect = MakeShaderEffect("""
            uniform shader normals;
            vec4 main(vec2 p) {
              vec3 n = normalize(normals.eval(p).xyz * 2 - 1);
              vec3 l = normalize(vec3(-1, -1, 0.5));
              return saturate(dot(n, l)).xxx1;
            }
            """);
        using var paint = new SkPaint();
        var sampling = new SkSamplingOptions();
        // Children are passed to MakeShader; SkRuntimeShaderBuilder's child assignment is not bound.
        using (var normals = normalImage.MakeShader(SkTileMode.Clamp, SkTileMode.Clamp, sampling))
        using (var lit = litEffect.MakeShader(null, [normals!]))
            paint.Shader = lit;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 128, 128), paint);
        using var rec2020 = SkColorSpace.MakeCICP(SkNamedPrimaries.CicpId.Rec2020, SkNamedTransferFn.CicpId.IEC61966_2_1);
        var info = SkImageInfo.Make(128, 128, SkColorType.RGBA_F16, SkAlphaType.Premul, rec2020);
        using var surface = SkSurfaces.Raster(info)!;
        surface.Canvas.DrawPaint(paint);
        using (var snapshot = surface.MakeImageSnapshot())
            canvas.DrawImage(snapshot, 128, 0);
        using (var normals = normalImage.MakeRawShader(SkTileMode.Clamp, SkTileMode.Clamp, sampling))
        using (var lit = litEffect.MakeShader(null, [normals!]))
            paint.Shader = lit;
        surface.Canvas.DrawPaint(paint);
        using (var snapshot = surface.MakeImageSnapshot())
            canvas.DrawImage(snapshot, 256, 0);
    }

    [Fiddle(200, 200)]
    static void SkSL_PremultipliedAlpha(SkCanvas canvas)
    {
        const string sksl =
            "const half3 iColor = half3(0, 0.5, 0.75);" +
            "half4 main(float2 coord) {" +
            "  float alpha = 1 - (coord.y / 150);" +
            "  if (coord.x < 100) {" +
            "    /* Correctly premultiplied version of color */" +
            "    return iColor.rgb1 * alpha;" +
            "  } else {" +
            "    /* Returning an unpremultiplied color (just setting alpha) leads to over-bright colors. */" +
            "    return half4(iColor, alpha);" +
            "  }" +
            "}";
        using var effect = MakeShaderEffect(sksl);
        using var myShader = effect.MakeShader(null, []);
        canvas.DrawColor(SkColors.Gray);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }

    [Fiddle(256, 256)]
    static void Src(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.ClipRect(SkRect.MakeLTRB(50, 50, 200, 200));
        using var srcBlend = new SkPaint();
        srcBlend.SetBlendMode(SkBlendMode.Src);
        canvas.SaveLayer(null, srcBlend);
        canvas.DrawColor(SkColors.Transparent);
        using var transRed = new SkPaint { Color = SkColors.Red.WithAlpha(127) };
        canvas.DrawCircle(125, 125, 75, transRed);
        canvas.Restore();
    }

    [Fiddle(256, 256)]
    static void Src_Atop(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.SrcATop);
    }

    [Fiddle(256, 128)]
    static void SkSL_LinearSRGB(SkCanvas canvas)
    {
        using var litEffect = MakeShaderEffect("""
            layout(color) uniform vec3 surfaceColor;
            uniform int doLinearLighting;
            vec3 normal_at(vec2 p) {
              p = (p / 128) * 2 - 1;
              float len2 = dot(p, p);
              vec3 n = (len2 > 1) ? vec3(0, 0, 1) : vec3(p, sqrt(1 - len2));
              return normalize(n);
            }
            vec4 main(vec2 p) {
              vec3 n = normal_at(p);
              vec3 l = normalize(vec3(-1, -1, 0.5));
              vec3 C = surfaceColor;
              if (doLinearLighting != 0) { C = toLinearSrgb(C); }
              C *= saturate(dot(n, l));
              if (doLinearLighting != 0) { C = fromLinearSrgb(C); }
              return C.rgb1;
            }
            """);
        // Uniforms are written into an SkData; SkRuntimeShaderBuilder's uniform assignment is not bound.
        var uniforms = new byte[(int)litEffect.UniformSize];
        SetUniform<float>(litEffect, uniforms, "surfaceColor", [0.8f, 0.8f, 0.8f]);
        using var paint = new SkPaint();
        SetUniform<int>(litEffect, uniforms, "doLinearLighting", [0]);
        using (var data = SkData.MakeWithCopy(uniforms))
        using (var shader = litEffect.MakeShader(data, []))
            paint.Shader = shader;
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 128, 128), paint);
        SetUniform<int>(litEffect, uniforms, "doLinearLighting", [1]);
        using (var data = SkData.MakeWithCopy(uniforms))
        using (var shader = litEffect.MakeShader(data, []))
            paint.Shader = shader;
        canvas.Translate(128, 0);
        canvas.DrawRect(SkRect.MakeLTRB(0, 0, 128, 128), paint);
    }

    [Fiddle(256, 256)]
    static void Src_In(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.SrcIn);
    }

    [Fiddle(256, 256)]
    static void Saturation(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawColor(0xFF00FF00, SkBlendMode.Saturation);
    }

    [Fiddle(128, 128)]
    static void SkSL_EvaluatingImageShader(SkCanvas canvas)
    {
        using var imageShader = MakeLinearImageShader();
        const string sksl =
            "uniform shader image;" +
            "half4 main(float2 coord) {" +
            "  return image.eval(coord).bgra;" +
            "}";
        using var effect = MakeShaderEffect(sksl);
        using var myShader = effect.MakeShader(null, [imageShader]);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }

    [Fiddle(128, 64)]
    static void SkSL_Uniforms(SkCanvas canvas)
    {
        using var rec2020 = SkColorSpace.MakeCICP(SkNamedPrimaries.CicpId.Rec2020, SkNamedTransferFn.CicpId.Linear);
        var info = SkImageInfo.Make(128, 64, SkColorType.RGBA_F16, SkAlphaType.Premul, rec2020);
        using var surface = SkSurfaces.Raster(info)!;
        const string sksl = """
                              uniform vec4 not_a_color;
                layout(color) uniform vec4 color;
                vec4 main(vec2 xy) {
                  vec4 c = xy.y < 32 ? not_a_color : color;
                  return (c * (xy.x / 128)).rgb1;
                }
            """;
        using var effect = MakeShaderEffect(sksl);
        // Uniforms are written into an SkData; SkRuntimeShaderBuilder's uniform assignment is not bound.
        var uniforms = new byte[(int)effect.UniformSize];
        SetUniform<float>(effect, uniforms, "not_a_color", [1, 0, 0, 1]);
        SetUniform<float>(effect, uniforms, "color", [1, 0, 0, 1]);
        using var data = SkData.MakeWithCopy(uniforms);
        using var shader = effect.MakeShader(data, []);
        using var paint = new SkPaint { Shader = shader };
        surface.Canvas.DrawPaint(paint);
        using var snapshot = surface.MakeImageSnapshot();
        canvas.DrawImage(snapshot, 0, 0);
    }

    [Fiddle(256, 256)]
    static void Xor(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.Xor);
        foreach (var color in new[] { SkColors4f.Red, SkColors4f.Blue, SkColors4f.Green })
        {
            using var shader = SkShaders.RadialGradient(SkPoint.Make(64, 64), 100,
                [color, color.WithAlphaByte(192), color.WithAlphaByte(128), color.WithAlpha(0)], [], SkTileMode.Clamp);
            paint.Shader = shader;
            canvas.DrawCircle(64, 64, 100, paint);
            canvas.Translate(64, 64);
        }
    }

    [Fiddle(256, 256)]
    static void Hard_Light(SkCanvas canvas)
    {
        canvas.DrawImage(Fiddle.Image, 0, 0);
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.HardLight);
        using var shader = SkShaders.RadialGradient(SkPoint.Make(128, 128), 100,
            [new SkColor4f { R = 1, G = 1, B = 1, A = 1 }, new SkColor4f()], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.ClipRect(SkRect.MakeLTRB(0, 128, 256, 256));
        canvas.DrawPaint(paint);
    }

    [Fiddle(256, 256)]
    static void Soft_Light(SkCanvas canvas)
    {
        using var paint = new SkPaint();
        paint.SetBlendMode(SkBlendMode.SoftLight);
        using var shader = SkShaders.RadialGradient(SkPoint.Make(128, 128), 100,
            [new SkColor4f { R = 1, G = 1, B = 1, A = 1 }, new SkColor4f { R = 1, G = 1, B = 1, A = 0x3F / 255f }], [], SkTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawImage(Fiddle.Image, 0, 0);
        canvas.DrawCircle(128, 128, 100, paint);
    }

    [Fiddle(512, 256)]
    static void SkSL_ColorSpaces(SkCanvas canvas)
    {
        using var rec2020 = SkColorSpace.MakeCICP(SkNamedPrimaries.CicpId.Rec2020, SkNamedTransferFn.CicpId.IEC61966_2_1);
        canvas.DrawImage(Fiddle.Image, 0, 0);
        using var reinterpreted = Fiddle.Image.ReinterpretColorSpace(rec2020);
        canvas.DrawImage(reinterpreted, 256, 0);
    }

    [Fiddle(256, 256)]
    static void Src_Out(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.SrcOut);
    }

    [Fiddle(256, 256)]
    static void RuntimeEffect_ColorFilter_grid(SkCanvas canvas)
    {
        const int numColors = 8;
        static SkColorFilter? ColorFilter()
        {
            SkColor[] colors =
            [
                0x80FF0000, 0x8000FF00, 0x800000FF, 0x80FFFF00,
                0x8000FFFF, 0x80FF00FF, 0x80DDDDDD, 0x80333333,
            ];
            const string sksl =
                "uniform half4 color0, color1, color2, color3, color4, color5, color6, color7;" +
                "half4 main(half4 color) {" +
                "return color.a < (0.5 / 255.) ? color0" +
                ": color.a < (1.5 / 255.) ? color1" +
                ": color.a < (2.5 / 255.) ? color2" +
                ": color.a < (3.5 / 255.) ? color3" +
                ": color.a < (4.5 / 255.) ? color4" +
                ": color.a < (5.5 / 255.) ? color5" +
                ": color.a < (6.5 / 255.) ? color6" +
                ": color7;" +
                "}";
            using var result = SkRuntimeEffect.MakeForColorFilter(sksl);
            using var effect = result.Effect ?? throw new InvalidOperationException(result.ErrorText);
            // SkColor4f::premul() is not bound, so the premultiplied colors are computed here.
            var premul = new SkColor4f[numColors];
            for (var i = 0; i < numColors; i++)
            {
                var c = SkColor4f.FromColor(colors[i]);
                premul[i] = new SkColor4f { R = c.R * c.A, G = c.G * c.A, B = c.B * c.A, A = c.A };
            }
            using var data = SkData.MakeWithCopy(MemoryMarshal.AsBytes(premul.AsSpan()));
            return effect.MakeColorFilter(data);
        }
        const int width = 80;
        static SkBitmap MakeBitmap(byte alpha)
        {
            var info = SkImageInfo.MakeA8(width, width);
            var bitmap = new SkBitmap();
            bitmap.AllocPixels(info);
            bitmap.EraseARGB(alpha, 0, 0, 0);
            return bitmap;
        }
        var sampling = new SkSamplingOptions();
        using var filter = ColorFilter();
        using var paint = new SkPaint { ColorFilter = filter };
        for (var row = 0; row < 3; row++)
        {
            for (var col = 0; col < 3; col++)
            {
                using var bitmap = MakeBitmap((byte)(row * 3 + col));
                using var image = bitmap.AsImage();
                canvas.DrawImage(image, col * width, row * width, sampling, paint);
            }
        }
    }

    [Fiddle(128, 128)]
    static void SkSL_CoordinateSpaces(SkCanvas canvas)
    {
        const string sksl =
            "uniform shader image;" +
            "half4 main(float2 coord) {" +
            "  coord.x += sin(coord.y / 3) * 4;" +
            "  return image.eval(coord);" +
            "}";
        using var imageShader = MakeLinearImageShader();
        using var effect = MakeShaderEffect(sksl);
        using var myShader = effect.MakeShader(null, [imageShader]);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }

    [Fiddle(256, 256)]
    static void Src_Over(SkCanvas canvas)
    {
        using var horz = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(256, 0),
            [SkColors4f.Red, SkColors4f.Blue], [], SkTileMode.Clamp);
        using var paint = new SkPaint { Shader = horz };
        canvas.DrawPaint(paint);
        paint.SetBlendMode(SkBlendMode.DstIn);
        using var vert = SkShaders.LinearGradient(SkPoint.Make(0, 0), SkPoint.Make(0, 256),
            [SkColors4f.Black, SkColors4f.Transparent], [], SkTileMode.Clamp);
        paint.Shader = vert;
        canvas.DrawPaint(paint);
        canvas.ClipRect(SkRect.MakeLTRB(30, 30, 226, 226));
        canvas.DrawColor(SkColors.Green.WithAlpha(128), SkBlendMode.SrcOver);
    }

    [Fiddle(200, 200)]
    static void SkSL_MinifiedSkSL(SkCanvas canvas)
    {
        const string skslMinifiedGradientShader =
            "half4 main(float2 a){float b=1.-a.y*.006666667;if(a.x<100.)return half4(float4" +
            "(0.,.5,.75,1.)*b);else return half4(half3(0.,.5,.75),half(b));}";
        using var effect = MakeShaderEffect(skslMinifiedGradientShader);
        using var myShader = effect.MakeShader(null, []);
        canvas.DrawColor(SkColors.Gray);
        using var p = new SkPaint { Shader = myShader };
        canvas.DrawPaint(p);
    }
}
