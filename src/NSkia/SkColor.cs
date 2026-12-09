using System.Runtime.CompilerServices;

namespace Avalonia.NSkia;

/// <summary>
/// A 32-bit unpremultiplied ARGB color (<c>SkColor</c>). Used wherever C++ declares <c>SkColor</c>; it has the
/// same size as <see cref="uint"/>, so the thunk ABI is unchanged.
/// </summary>
public readonly record struct SkColor(uint Value)
{
    /// <summary>Alpha, 0 to 255.</summary>
    public byte A => (byte)(Value >> 24);

    /// <summary>Red, 0 to 255.</summary>
    public byte R => (byte)(Value >> 16);

    /// <summary>Green, 0 to 255.</summary>
    public byte G => (byte)(Value >> 8);

    /// <summary>Blue, 0 to 255.</summary>
    public byte B => (byte)Value;

    /// <summary>Makes a color from components (<c>SkColorSetARGB</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static SkColor FromArgb(byte a, byte r, byte g, byte b) => new(((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b);

    /// <summary>Makes an opaque color from components (<c>SkColorSetRGB</c>).</summary>
    public static SkColor FromRgb(byte r, byte g, byte b) => FromArgb(255, r, g, b);

    /// <summary>The same color with another alpha.</summary>
    public SkColor WithAlpha(byte a) => new((Value & 0x00FFFFFF) | ((uint)a << 24));

    /// <summary>Converts to a float color (<c>SkColor4f::FromColor</c>).</summary>
    public SkColor4f ToColor4f() => new() { R = R / 255f, G = G / 255f, B = B / 255f, A = A / 255f };

    /// <summary>Converts from the raw value.</summary>
    public static implicit operator SkColor(uint value) => new(value);

    /// <summary>Converts to a float color.</summary>
    public static explicit operator SkColor4f(SkColor color) => color.ToColor4f();

    /// <inheritdoc/>
    public override string ToString() => $"#{Value:X8}";
}
