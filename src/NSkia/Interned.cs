namespace Avalonia.NSkia;

public partial class SkColorSpace
{
    /// <summary>The sRGB color space (<c>SkColorSpace::MakeSRGB</c>). A static, immortal wrapper.</summary>
    public static SkColorSpace SRGB { get; } = MakeSRGB()!;

    /// <summary>sRGB primaries with a linear transfer function (<c>SkColorSpace::MakeSRGBLinear</c>).</summary>
    public static SkColorSpace SRGBLinear { get; } = MakeSRGBLinear()!;
}

public partial class SkFontMgr
{
    static SkFontMgr? s_default;

    /// <summary>
    /// The platform's font manager, created on first use: fontconfig on Linux, Android's on Android, CoreText on
    /// Apple platforms, DirectWrite on Windows. On WebAssembly it has no fonts.
    /// </summary>
    public static SkFontMgr Default
    {
        get
        {
            var m = s_default;
            if (m != null) return m;
            m = Intern(Interop.Native.Runtime.SkFontMgr_platform()) ?? throw new InvalidOperationException("The platform font manager could not be created");
            return Interlocked.CompareExchange(ref s_default, m, null) ?? m;
        }
    }

    /// <summary>
    /// A new instance of the platform's font manager (see <see cref="Default"/>). It scans the installed fonts again,
    /// so it sees fonts installed after <see cref="Default"/> was created.
    /// </summary>
    public static SkFontMgr CreatePlatform()
        => Intern(Interop.Native.Runtime.SkFontMgr_platform()) ?? throw new InvalidOperationException("The platform font manager could not be created");
}

public partial class SkTypeface
{
    static SkTypeface? s_default;

    /// <summary>The default font manager's legacy default typeface (<c>legacyMakeTypeface(nullptr, SkFontStyle())</c>).</summary>
    public static SkTypeface Default
    {
        get
        {
            var t = s_default;
            if (t != null) return t;
            t = SkFontMgr.Default.LegacyMakeTypeface((string?)null, new SkFontStyle()) ?? SkFontMgr.Default.LegacyMakeTypeface("sans-serif", new SkFontStyle())
                ?? throw new InvalidOperationException("No default typeface");
            return Interlocked.CompareExchange(ref s_default, t, null) ?? t;
        }
    }
}
