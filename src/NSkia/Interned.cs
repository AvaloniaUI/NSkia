namespace NSkia;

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
    /// The default font manager: fontconfig with the FreeType scanner, created on first use and cached
    /// (<c>SkFontMgr_New_FontConfig(nullptr, SkFontScanner_Make_FreeType())</c>).
    /// </summary>
    public static SkFontMgr Default
    {
        get
        {
            var m = s_default;
            if (m != null) return m;
            m = SkFontMgrFontconfig.SkFontMgrNewFontConfig(0, SkFontScannerFreeType.SkFontScannerMakeFreeType()) ?? throw new InvalidOperationException("SkFontMgr_New_FontConfig failed");
            return Interlocked.CompareExchange(ref s_default, m, null) ?? m;
        }
    }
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
