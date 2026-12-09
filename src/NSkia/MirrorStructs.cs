using System.Runtime.InteropServices;

namespace Avalonia.NSkia.Interop
{
    /// <summary>Native twin of <see cref="Avalonia.NSkia.SkColorInfo"/> (native/include/nskia_mirror.h).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SkColorInfoTwin
    {
        /// <summary><c>SkColorSpace*</c>.</summary>
        public nint ColorSpace;
        /// <summary>Color type.</summary>
        public SkColorType ColorType;
        /// <summary>Alpha type.</summary>
        public SkAlphaType AlphaType;
    }

    /// <summary>Native twin of <see cref="Avalonia.NSkia.SkImageInfo"/>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SkImageInfoTwin
    {
        /// <summary>Color information.</summary>
        public SkColorInfoTwin ColorInfo;
        /// <summary>Width in pixels.</summary>
        public int Width;
        /// <summary>Height in pixels.</summary>
        public int Height;
    }

    /// <summary>Native twin of <see cref="Avalonia.NSkia.SkPixmap"/>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SkPixmapTwin
    {
        /// <summary>Image information.</summary>
        public SkImageInfoTwin Info;
        /// <summary>Pixel address.</summary>
        public nint Addr;
        /// <summary>Bytes per row.</summary>
        public nuint RowBytes;
    }
}

namespace Avalonia.NSkia
{
    using Avalonia.NSkia.Interop;

    /// <summary>
    /// Color type, alpha type and color space (<c>SkColorInfo</c>). A mirror struct: it is built on the stack and
    /// passed to native code through <see cref="SkColorInfoTwin"/>, so it allocates nothing.
    /// </summary>
    public readonly partial struct SkColorInfo : IEquatable<SkColorInfo>
    {
        /// <summary>Makes color information.</summary>
        public SkColorInfo(SkColorType colorType, SkAlphaType alphaType, SkColorSpace? colorSpace = null)
        {
            ColorType = colorType;
            AlphaType = alphaType;
            ColorSpace = colorSpace;
        }

        /// <summary>The color type.</summary>
        public SkColorType ColorType { get; }

        /// <summary>The alpha type.</summary>
        public SkAlphaType AlphaType { get; }

        /// <summary>The color space, or null for the legacy (unmanaged) color space.</summary>
        public SkColorSpace? ColorSpace { get; }

        /// <summary>The native twin. The color space reference is borrowed.</summary>
        public SkColorInfoTwin ToTwin() => new()
        {
            ColorSpace = Runtime.SkObject.HandleOrNull(ColorSpace),
            ColorType = ColorType,
            AlphaType = AlphaType,
        };

        /// <summary>Reads a twin returned by native code. The twin's color space reference is taken over and interned.</summary>
        public static SkColorInfo FromTwin(in SkColorInfoTwin twin) =>
            new(twin.ColorType, twin.AlphaType, SkColorSpace.Intern(twin.ColorSpace));

        /// <summary>Keeps the color space alive until after a native call.</summary>
        public void KeepAlive() => GC.KeepAlive(ColorSpace);

        /// <summary>Bytes per pixel of <see cref="ColorType"/>.</summary>
        public int BytesPerPixel => SkImageInfo.BytesPerPixelOf(ColorType);

        /// <summary>True for an unknown color type or alpha type.</summary>
        public bool IsEmpty => ColorType == SkColorType.Unknown || AlphaType == SkAlphaType.Unknown;

        /// <summary>The same information with another alpha type.</summary>
        public SkColorInfo WithAlphaType(SkAlphaType alphaType) => new(ColorType, alphaType, ColorSpace);

        /// <summary>The same information with another color type.</summary>
        public SkColorInfo WithColorType(SkColorType colorType) => new(colorType, AlphaType, ColorSpace);

        /// <summary>The same information with another color space.</summary>
        public SkColorInfo WithColorSpace(SkColorSpace? colorSpace) => new(ColorType, AlphaType, colorSpace);

        /// <inheritdoc/>
        public bool Equals(SkColorInfo other) => ColorType == other.ColorType && AlphaType == other.AlphaType && (ReferenceEquals(ColorSpace, other.ColorSpace) || (ColorSpace is not null && other.ColorSpace is not null && SkColorSpace.Equals(ColorSpace, other.ColorSpace)));

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is SkColorInfo o && Equals(o);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(ColorType, AlphaType);

        /// <summary>Compares type, alpha type and color space.</summary>
        public static bool operator ==(SkColorInfo left, SkColorInfo right) => left.Equals(right);

        /// <summary>Compares type, alpha type and color space.</summary>
        public static bool operator !=(SkColorInfo left, SkColorInfo right) => !left.Equals(right);
    }

    /// <summary>
    /// Dimensions and color information of pixels (<c>SkImageInfo</c>). A mirror struct: the
    /// trivial members are ported to C#, the rest call thunks that take the native twin.
    /// </summary>
    public readonly partial struct SkImageInfo : IEquatable<SkImageInfo>
    {
        /// <summary>Makes image information.</summary>
        public SkImageInfo(int width, int height, SkColorType colorType, SkAlphaType alphaType, SkColorSpace? colorSpace = null)
        {
            Width = width;
            Height = height;
            ColorInfo = new SkColorInfo(colorType, alphaType, colorSpace);
        }

        /// <summary>Makes image information.</summary>
        public SkImageInfo(int width, int height, SkColorInfo colorInfo)
        {
            Width = width;
            Height = height;
            ColorInfo = colorInfo;
        }

        static SkColorType s_n32;

        /// <summary>
        /// The native 32-bit color type of the Skia build (<c>kN32_SkColorType</c>): BGRA_8888 on Linux and Windows,
        /// RGBA_8888 on Android, Apple platforms and WebAssembly.
        /// </summary>
        public static SkColorType N32ColorType => s_n32 != SkColorType.Unknown ? s_n32 : s_n32 = MakeN32(1, 1, SkAlphaType.Premul).ColorType;

        /// <summary>Premultiplied pixels of <see cref="N32ColorType"/> (<c>SkImageInfo::MakeN32Premul</c>).</summary>
        public static SkImageInfo MakeN32Premul(int width, int height, SkColorSpace? colorSpace = null) =>
            new(width, height, N32ColorType, SkAlphaType.Premul, colorSpace);

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>Color type, alpha type and color space.</summary>
        public SkColorInfo ColorInfo { get; }

        /// <summary>The color type.</summary>
        public SkColorType ColorType => ColorInfo.ColorType;

        /// <summary>The alpha type.</summary>
        public SkAlphaType AlphaType => ColorInfo.AlphaType;

        /// <summary>The color space, or null.</summary>
        public SkColorSpace? ColorSpace => ColorInfo.ColorSpace;

        /// <summary>Width and height.</summary>
        public SkISize Dimensions => new() { Width = Width, Height = Height };

        /// <summary>(0, 0, width, height).</summary>
        public SkIRect Bounds => new() { Left = 0, Top = 0, Right = Width, Bottom = Height };

        /// <summary>True if width or height is not positive.</summary>
        public bool IsEmpty => Width <= 0 || Height <= 0;

        /// <summary>Bytes per pixel of the color type.</summary>
        public int BytesPerPixel => BytesPerPixelOf(ColorType);

        /// <summary>The smallest row size in bytes.</summary>
        public nuint MinRowBytes => (nuint)((long)Width * BytesPerPixel);

        /// <summary>The same information with other dimensions.</summary>
        public SkImageInfo WithDimensions(int width, int height) => new(width, height, ColorInfo);

        /// <summary>The same information with another color type.</summary>
        public SkImageInfo WithColorType(SkColorType colorType) => new(Width, Height, ColorInfo.WithColorType(colorType));

        /// <summary>The same information with another alpha type.</summary>
        public SkImageInfo WithAlphaType(SkAlphaType alphaType) => new(Width, Height, ColorInfo.WithAlphaType(alphaType));

        /// <summary>The same information with another color space.</summary>
        public SkImageInfo WithColorSpace(SkColorSpace? colorSpace) => new(Width, Height, ColorInfo.WithColorSpace(colorSpace));

        /// <summary>The native twin. The color space reference is borrowed.</summary>
        public SkImageInfoTwin ToTwin() => new() { ColorInfo = ColorInfo.ToTwin(), Width = Width, Height = Height };

        /// <summary>Reads a twin returned by native code; the color space reference is taken over and interned.</summary>
        public static SkImageInfo FromTwin(in SkImageInfoTwin twin) => new(twin.Width, twin.Height, SkColorInfo.FromTwin(in twin.ColorInfo));

        /// <summary>Keeps the color space alive until after a native call.</summary>
        public void KeepAlive() => ColorInfo.KeepAlive();

        /// <summary>Bytes per pixel of a color type (<c>SkColorTypeBytesPerPixel</c>).</summary>
        public static int BytesPerPixelOf(SkColorType colorType) => colorType switch
        {
            SkColorType.Unknown => 0,
            SkColorType.Alpha_8 or SkColorType.Gray_8 or SkColorType.R8_unorm => 1,
            SkColorType.RGB_565 or SkColorType.ARGB_4444 or SkColorType.R8G8_unorm or SkColorType.A16_unorm or SkColorType.A16_float => 2,
            SkColorType.RGBA_F16Norm or SkColorType.RGBA_F16 or SkColorType.R16G16B16A16_unorm => 8,
            SkColorType.RGBA_F32 => 16,
            _ => 4,
        };

        /// <inheritdoc/>
        public bool Equals(SkImageInfo other) => Width == other.Width && Height == other.Height && ColorInfo.Equals(other.ColorInfo);

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is SkImageInfo o && Equals(o);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Width, Height, ColorInfo);

        /// <summary>Compares dimensions and color information.</summary>
        public static bool operator ==(SkImageInfo left, SkImageInfo right) => left.Equals(right);

        /// <summary>Compares dimensions and color information.</summary>
        public static bool operator !=(SkImageInfo left, SkImageInfo right) => !left.Equals(right);

        /// <inheritdoc/>
        public override string ToString() => $"{Width}x{Height} {ColorType} {AlphaType}";
    }

    /// <summary>
    /// Pixel address, row size and image information (<c>SkPixmap</c>). A mirror struct. The
    /// pixels are owned elsewhere; keep their owner alive while you use the pixmap.
    /// </summary>
    public readonly unsafe partial struct SkPixmap
    {
        /// <summary>Makes a pixmap over memory owned by the caller.</summary>
        public SkPixmap(SkImageInfo info, nint address, nuint rowBytes)
        {
            Info = info;
            Address = address;
            RowBytes = rowBytes;
        }

        /// <summary>Image information.</summary>
        public SkImageInfo Info { get; }

        /// <summary>Address of the first pixel.</summary>
        public nint Address { get; }

        /// <summary>Bytes per row.</summary>
        public nuint RowBytes { get; }

        /// <summary>Width in pixels.</summary>
        public int Width => Info.Width;

        /// <summary>Height in pixels.</summary>
        public int Height => Info.Height;

        /// <summary>The color type.</summary>
        public SkColorType ColorType => Info.ColorType;

        /// <summary>The alpha type.</summary>
        public SkAlphaType AlphaType => Info.AlphaType;

        /// <summary>The color space.</summary>
        public SkColorSpace? ColorSpace => Info.ColorSpace;

        /// <summary>Size of the pixel memory in bytes (<c>computeByteSize</c>).</summary>
        public nuint ByteSize => Height <= 0 ? 0 : RowBytes * (nuint)(Height - 1) + Info.MinRowBytes;

        /// <summary>The pixel memory as bytes.</summary>
        public Span<byte> GetPixelBytes() => new((void*)Address, checked((int)ByteSize));

        /// <summary>One row of pixels as bytes.</summary>
        public Span<byte> GetRow(int y) => new((byte*)Address + (nuint)y * RowBytes, checked((int)Info.MinRowBytes));

        /// <summary>The native twin.</summary>
        public SkPixmapTwin ToTwin() => new() { Info = Info.ToTwin(), Addr = Address, RowBytes = RowBytes };

        /// <summary>The same pixels with another color space (<c>SkPixmap::setColorSpace</c>).</summary>
        public SkPixmap WithColorSpace(SkColorSpace? colorSpace) => new(Info.WithColorSpace(colorSpace), Address, RowBytes);

        /// <summary>Reads a twin returned by native code; the color space reference is taken over and interned.</summary>
        public static SkPixmap FromTwin(in SkPixmapTwin twin) => new(SkImageInfo.FromTwin(in twin.Info), twin.Addr, twin.RowBytes);

        /// <summary>Keeps the color space alive until after a native call.</summary>
        public void KeepAlive() => Info.KeepAlive();
    }
}
