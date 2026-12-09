using Avalonia.NSkia.Examples;

namespace Avalonia.NSkia.Tests;

/// <summary>Runs every example ported from Skia's docs/examples (samples/Examples) on a raster surface.</summary>
public class FiddleTests
{
    static FiddleTests() => Fiddle.FontManager = TestAssets.TestFonts;

    public static TheoryData<string> Names => new(Fiddle.All.Select(f => f.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void Fiddle_draws(string name)
    {
        var fiddle = Fiddle.All.Single(f => f.Name == name);
        using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(fiddle.Width, fiddle.Height, SkColorSpace.SRGB))
            ?? throw new InvalidOperationException("raster surface");
        surface.Canvas.Clear(SkColors.White);
        fiddle.Draw(surface.Canvas);
    }
}
