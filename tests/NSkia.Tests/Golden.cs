namespace Avalonia.NSkia.Tests;

/// <summary>
/// Compares a rendered image with tests/goldens/&lt;name&gt;.png using a per-channel tolerance and a maximum
/// fraction of differing pixels. Outside Linux, &lt;name&gt;.&lt;platform&gt;.png (osx, windows) is used when it exists,
/// for text that the platform's font scaler draws differently. UPDATE_GOLDENS=1 rewrites the golden (outside Linux,
/// the platform's). A mismatch writes the actual image next to the test output for review.
/// </summary>
public static class Golden
{
    public static bool Update => Environment.GetEnvironmentVariable("UPDATE_GOLDENS") == "1";

    static string? Platform => OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsWindows() ? "windows" : null;

    public static void AssertMatches(string name, SkImage actual, int channelTolerance = 2, double maxDifferentFraction = 0.002)
    {
        var path = Path.Combine(TestAssets.GoldensDir, name + ".png");
        if (Platform != null)
        {
            var platformPath = Path.Combine(TestAssets.GoldensDir, $"{name}.{Platform}.png");
            if (Update || File.Exists(platformPath)) path = platformPath;
        }
        if (Update || !File.Exists(path))
        {
            if (!Update && Environment.GetEnvironmentVariable("CI") == "true")
                Assert.Fail($"Golden {name}.png is missing. Run the tests with UPDATE_GOLDENS=1 and commit the file.");
            actual.SaveAsPng(path);
            if (!Update) Assert.Skip($"Wrote missing golden {path}");
            return;
        }

        using var expectedData = SkData.FromSpan(File.ReadAllBytes(path));
        using var expected = SkImages.DeferredFromEncodedData(expectedData) ?? throw new InvalidOperationException("Cannot decode " + path);
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);

        var (a, e) = (ReadRgba(actual), ReadRgba(expected));
        var different = 0;
        for (var i = 0; i < a.Length; i += 4)
        {
            for (var c = 0; c < 4; c++)
            {
                if (Math.Abs(a[i + c] - e[i + c]) > channelTolerance)
                {
                    different++;
                    break;
                }
            }
        }
        var fraction = different / (double)(a.Length / 4);
        if (fraction > maxDifferentFraction)
        {
            var failures = Path.Combine(AppContext.BaseDirectory, "TestFailures");
            Directory.CreateDirectory(failures);
            actual.SaveAsPng(Path.Combine(failures, name + ".actual.png"));
            Assert.Fail($"{name}: {different} pixels ({fraction:P2}) differ by more than {channelTolerance}; see {failures}");
        }
    }

    public static byte[] ReadRgba(SkImage image)
    {
        var info = new SkImageInfo(image.Width, image.Height, SkColorType.RGBA_8888, SkAlphaType.Unpremul);
        var pixels = new byte[image.Width * image.Height * 4];
        unsafe
        {
            fixed (byte* p = pixels)
            {
                if (!image.ReadPixels(info, (nint)p, (nuint)(image.Width * 4), 0, 0))
                    throw new InvalidOperationException("readPixels failed");
            }
        }
        return pixels;
    }
}
