using System.Runtime.InteropServices;
using NSkia.Runtime;

namespace NSkia.Interop
{
    public static unsafe partial class Native
    {
        /// <summary>Hand-written thunks in native/manual that the generator cannot express.</summary>
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_SkShaders_LinearGradient")]
            public static partial nint SkShaders_LinearGradient(SkPoint* pts, SkColor4f* colors, float* pos, nuint count, SkTileMode tileMode,
                nint colorSpace, SkGradient.Interpolation* interp, SkMatrix* localMatrix);

            [LibraryImport(Library, EntryPoint = "nskia_manual_SkShaders_RadialGradient")]
            public static partial nint SkShaders_RadialGradient(SkPoint* center, float radius, SkColor4f* colors, float* pos, nuint count,
                SkTileMode tileMode, nint colorSpace, SkGradient.Interpolation* interp, SkMatrix* localMatrix);

            [LibraryImport(Library, EntryPoint = "nskia_manual_SkShaders_TwoPointConicalGradient")]
            public static partial nint SkShaders_TwoPointConicalGradient(SkPoint* start, float startRadius, SkPoint* end, float endRadius,
                SkColor4f* colors, float* pos, nuint count, SkTileMode tileMode, nint colorSpace, SkGradient.Interpolation* interp, SkMatrix* localMatrix);

            [LibraryImport(Library, EntryPoint = "nskia_manual_SkShaders_SweepGradient")]
            public static partial nint SkShaders_SweepGradient(SkPoint* center, float startAngle, float endAngle, SkColor4f* colors, float* pos,
                nuint count, SkTileMode tileMode, nint colorSpace, SkGradient.Interpolation* interp, SkMatrix* localMatrix);
        }
    }
}

namespace NSkia
{
    /// <summary>Gradient shaders built from color spans in one native call (the C++ descriptor keeps spans, so it is not exposed).</summary>
    public static unsafe partial class SkShaders
    {
        const int StackColors = 32;

        static ReadOnlySpan<float> CheckPositions(int colors, ReadOnlySpan<float> positions)
        {
            if (positions.Length != 0 && positions.Length != colors)
                throw new ArgumentException("Positions must be empty or have one entry per color.", nameof(positions));
            return positions;
        }

        static Span<SkColor4f> ToColor4f(ReadOnlySpan<SkColor> colors, Span<SkColor4f> buffer)
        {
            for (var i = 0; i < colors.Length; i++) buffer[i] = colors[i].ToColor4f();
            return buffer.Slice(0, colors.Length);
        }

        /// <summary>A linear gradient between <paramref name="start"/> and <paramref name="end"/>.</summary>
        public static SkShader? LinearGradient(SkPoint start, SkPoint end, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => SkShader.Adopt(LinearHandle(start, end, colors, positions, mode, colorSpace, interpolation, localMatrix));

        /// <summary>A linear gradient written into <paramref name="destination"/> (zero-allocation path).</summary>
        public static bool LinearGradientInto(SkShader destination, SkPoint start, SkPoint end, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
        {
            ArgumentNullException.ThrowIfNull(destination);
            return destination.Reset(LinearHandle(start, end, colors, positions, mode, colorSpace, interpolation, localMatrix));
        }

        /// <summary>A linear gradient from 32-bit colors.</summary>
        public static SkShader? LinearGradient(SkPoint start, SkPoint end, ReadOnlySpan<SkColor> colors, ReadOnlySpan<float> positions, SkTileMode mode, SkMatrix? localMatrix = null)
        {
            Span<SkColor4f> buffer = colors.Length <= StackColors ? stackalloc SkColor4f[colors.Length] : new SkColor4f[colors.Length];
            return LinearGradient(start, end, ToColor4f(colors, buffer), positions, mode, null, default, localMatrix);
        }

        /// <summary>A linear gradient from 32-bit colors written into <paramref name="destination"/>.</summary>
        public static bool LinearGradientInto(SkShader destination, SkPoint start, SkPoint end, ReadOnlySpan<SkColor> colors, ReadOnlySpan<float> positions, SkTileMode mode, SkMatrix? localMatrix = null)
        {
            Span<SkColor4f> buffer = colors.Length <= StackColors ? stackalloc SkColor4f[colors.Length] : new SkColor4f[colors.Length];
            return LinearGradientInto(destination, start, end, ToColor4f(colors, buffer), positions, mode, null, default, localMatrix);
        }

        static nint LinearHandle(SkPoint start, SkPoint end, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions, SkTileMode mode,
            SkColorSpace? colorSpace, SkGradient.Interpolation interpolation, SkMatrix? localMatrix)
        {
            positions = CheckPositions(colors.Length, positions);
            var pts = stackalloc SkPoint[2] { start, end };
            var lm = localMatrix.GetValueOrDefault();
            nint r;
            fixed (SkColor4f* c = colors)
            fixed (float* p = positions)
                r = Interop.Native.Manual.SkShaders_LinearGradient(pts, c, positions.Length == 0 ? null : p, (nuint)colors.Length, mode,
                    SkObject.HandleOrNull(colorSpace), &interpolation, localMatrix.HasValue ? &lm : null);
            GC.KeepAlive(colorSpace);
            return r;
        }

        /// <summary>A radial gradient.</summary>
        public static SkShader? RadialGradient(SkPoint center, float radius, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
        {
            positions = CheckPositions(colors.Length, positions);
            var lm = localMatrix.GetValueOrDefault();
            nint r;
            fixed (SkColor4f* c = colors)
            fixed (float* p = positions)
                r = Interop.Native.Manual.SkShaders_RadialGradient(&center, radius, c, positions.Length == 0 ? null : p, (nuint)colors.Length, mode,
                    SkObject.HandleOrNull(colorSpace), &interpolation, localMatrix.HasValue ? &lm : null);
            GC.KeepAlive(colorSpace);
            return SkShader.Adopt(r);
        }

        /// <summary>A radial gradient from 32-bit colors.</summary>
        public static SkShader? RadialGradient(SkPoint center, float radius, ReadOnlySpan<SkColor> colors, ReadOnlySpan<float> positions, SkTileMode mode, SkMatrix? localMatrix = null)
        {
            Span<SkColor4f> buffer = colors.Length <= StackColors ? stackalloc SkColor4f[colors.Length] : new SkColor4f[colors.Length];
            return RadialGradient(center, radius, ToColor4f(colors, buffer), positions, mode, null, default, localMatrix);
        }

        /// <summary>A two-point conical gradient.</summary>
        public static SkShader? TwoPointConicalGradient(SkPoint start, float startRadius, SkPoint end, float endRadius, ReadOnlySpan<SkColor4f> colors,
            ReadOnlySpan<float> positions, SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
        {
            positions = CheckPositions(colors.Length, positions);
            var lm = localMatrix.GetValueOrDefault();
            nint r;
            fixed (SkColor4f* c = colors)
            fixed (float* p = positions)
                r = Interop.Native.Manual.SkShaders_TwoPointConicalGradient(&start, startRadius, &end, endRadius, c, positions.Length == 0 ? null : p,
                    (nuint)colors.Length, mode, SkObject.HandleOrNull(colorSpace), &interpolation, localMatrix.HasValue ? &lm : null);
            GC.KeepAlive(colorSpace);
            return SkShader.Adopt(r);
        }

        /// <summary>A sweep gradient between <paramref name="startAngle"/> and <paramref name="endAngle"/> degrees.</summary>
        public static SkShader? SweepGradient(SkPoint center, float startAngle, float endAngle, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
        {
            positions = CheckPositions(colors.Length, positions);
            var lm = localMatrix.GetValueOrDefault();
            nint r;
            fixed (SkColor4f* c = colors)
            fixed (float* p = positions)
                r = Interop.Native.Manual.SkShaders_SweepGradient(&center, startAngle, endAngle, c, positions.Length == 0 ? null : p, (nuint)colors.Length,
                    mode, SkObject.HandleOrNull(colorSpace), &interpolation, localMatrix.HasValue ? &lm : null);
            GC.KeepAlive(colorSpace);
            return SkShader.Adopt(r);
        }
    }
}
