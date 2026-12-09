namespace Avalonia.NSkia
{
    /// <summary>
    /// Gradient conveniences over the generated factories: start and end points, 32-bit colors, a checked
    /// positions length, and defaults for the color space, interpolation and local matrix.
    /// </summary>
    public static partial class SkShaders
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
            => LinearGradient([start, end], colors, CheckPositions(colors.Length, positions), mode, colorSpace, interpolation, localMatrix);

        /// <summary>A linear gradient written into <paramref name="destination"/> (zero-allocation path).</summary>
        public static bool LinearGradientInto(SkShader destination, SkPoint start, SkPoint end, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => LinearGradientInto(destination, [start, end], colors, CheckPositions(colors.Length, positions), mode, colorSpace, interpolation, localMatrix);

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

        /// <summary>A radial gradient.</summary>
        public static SkShader? RadialGradient(SkPoint center, float radius, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => RadialGradient(in center, radius, colors, CheckPositions(colors.Length, positions), mode, colorSpace, in interpolation, localMatrix);

        /// <summary>A radial gradient from 32-bit colors.</summary>
        public static SkShader? RadialGradient(SkPoint center, float radius, ReadOnlySpan<SkColor> colors, ReadOnlySpan<float> positions, SkTileMode mode, SkMatrix? localMatrix = null)
        {
            Span<SkColor4f> buffer = colors.Length <= StackColors ? stackalloc SkColor4f[colors.Length] : new SkColor4f[colors.Length];
            return RadialGradient(center, radius, ToColor4f(colors, buffer), positions, mode, null, default, localMatrix);
        }

        /// <summary>A two-point conical gradient.</summary>
        public static SkShader? TwoPointConicalGradient(SkPoint start, float startRadius, SkPoint end, float endRadius, ReadOnlySpan<SkColor4f> colors,
            ReadOnlySpan<float> positions, SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => TwoPointConicalGradient(in start, startRadius, in end, endRadius, colors, CheckPositions(colors.Length, positions), mode, colorSpace,
                in interpolation, localMatrix);

        /// <summary>A sweep gradient between <paramref name="startAngle"/> and <paramref name="endAngle"/> degrees.</summary>
        public static SkShader? SweepGradient(SkPoint center, float startAngle, float endAngle, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions,
            SkTileMode mode, SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => SweepGradient(in center, startAngle, endAngle, colors, CheckPositions(colors.Length, positions), mode, colorSpace, in interpolation, localMatrix);

        /// <summary>A full-circle sweep gradient (0 to 360 degrees).</summary>
        public static SkShader? SweepGradient(SkPoint center, ReadOnlySpan<SkColor4f> colors, ReadOnlySpan<float> positions, SkTileMode mode,
            SkColorSpace? colorSpace = null, SkGradient.Interpolation interpolation = default, SkMatrix? localMatrix = null)
            => SweepGradient(center, 0, 360, colors, positions, mode, colorSpace, interpolation, localMatrix);
    }
}
