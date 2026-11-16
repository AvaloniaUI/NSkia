namespace NSkia.Tests;

/// <summary>Raster goldens (spec section 11): each scene drawn to a raster surface and compared with tests/goldens.</summary>
public class GoldenTests
{
    [Theory]
    [MemberData(nameof(Scenes.Names), MemberType = typeof(Scenes))]
    public void Raster_scene_matches_golden(string name)
    {
        var scene = Scenes.Get(name);
        using var image = Scenes.RenderRaster(scene);
        Golden.AssertMatches("raster_" + name, image);
    }
}
