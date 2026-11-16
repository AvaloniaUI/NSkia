using System.Runtime.InteropServices;
using NSkia.Runtime;


namespace NSkia.Tests;

/// <summary>Paths of test assets and goldens.</summary>
public static class TestAssets
{
    public static string Dir => Path.Combine(AppContext.BaseDirectory, "Assets");

    public static string Fixture(string name) => Path.Combine(Dir, "fixtures", name);

    public static string FontsDir => Path.Combine(Dir, "fonts");

    /// <summary>tests/goldens in the source tree (goldens are not copied to the output).</summary>
    public static string GoldensDir
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "tests", "goldens"))) dir = dir.Parent;
            return dir == null ? throw new DirectoryNotFoundException("tests/goldens") : Path.Combine(dir.FullName, "tests", "goldens");
        }
    }

    static SkFontMgr? s_fonts;

    /// <summary>
    /// A font manager over the bundled test font, so tests do not depend on the host's fonts. Platforms without
    /// the FreeType directory font manager load it through their own font manager.
    /// </summary>
    public static SkFontMgr TestFonts => s_fonts ??= OperatingSystem.IsLinux()
        ? SkFontMgrDirectory.FontMgrNewCustomDirectory(FontsDir) ?? throw new InvalidOperationException("No test font manager")
        : RegisteredTestFonts();

    static SkFontMgr RegisteredTestFonts()
    {
        var provider = Paragraph.TypefaceFontProvider.Create();
        using var typeface = SkFontMgr.Default.MakeFromFile(Path.Combine(FontsDir, "DejaVuSans.ttf")) ?? throw new InvalidOperationException("DejaVu Sans not found");
        provider.RegisterTypeface(typeface);
        return provider;
    }

    public static SkTypeface TestTypeface => TestFonts.LegacyMakeTypeface("DejaVu Sans", new SkFontStyle()) ?? throw new InvalidOperationException("DejaVu Sans not found");
}

/// <summary>Live-object counters of a native build with NSKIA_TRACK_LIVE.</summary>
public static unsafe partial class NativeTracking
{
    [LibraryImport("libnskia", EntryPoint = "nskia_live_total")]
    private static partial long LiveTotal();

    [LibraryImport("libnskia", EntryPoint = "nskia_live_count", StringMarshalling = StringMarshalling.Utf8)]
    private static partial long LiveCount(string type);

    public static bool Enabled => LiveTotal() >= 0;

    public static long Total => LiveTotal();

    public static long Count(string type) => LiveCount(type);
}

public static class Gc
{
    /// <summary>Collects twice so finalizers run and the objects they release are gone.</summary>
    public static void Full()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
