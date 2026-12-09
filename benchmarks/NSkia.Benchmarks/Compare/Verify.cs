namespace Avalonia.NSkia.Benchmarks;

/// <summary>
/// Runs each drawing scenario once with both libraries on a white surface and compares the pixels, so that the
/// benchmark compares the same work. Writes both images when a directory is given.
/// </summary>
public static class Verify
{
    /// <summary>Largest per-channel difference that counts as equal (anti-aliasing and blur rounding).</summary>
    const int Tolerance = 8;

    /// <summary>Share of pixels that may differ by more than <see cref="Tolerance"/>.</summary>
    const double MaxDifferent = 0.01;

    public static int Run(string? outDir)
    {
        if (outDir != null) Directory.CreateDirectory(outDir);
        var failed = 0;
        Console.WriteLine($"{"Scenario",-24} {"Different pixels",18} {"Max channel delta",18}  Result");
        foreach (var scenario in Scenarios.All)
        {
            using var nskia = new NSkiaWorkload();
            using var skiaSharp = new SkiaSharpWorkload();
            scenario.NSkia(nskia);
            scenario.SkiaSharp(skiaSharp);
            nskia.Clear();
            skiaSharp.Clear();
            nskia.Run();
            skiaSharp.Run();
            if (!scenario.Draws)
            {
                Console.WriteLine($"{scenario.Name,-24} {"",18} {"",18}  runs (draws nothing)");
                continue;
            }
            var a = nskia.ReadRgba();
            var b = skiaSharp.ReadRgba();
            var different = 0;
            var maxDelta = 0;
            for (var i = 0; i < a.Length; i += 4)
            {
                var delta = 0;
                for (var c = 0; c < 4; c++) delta = Math.Max(delta, Math.Abs(a[i + c] - b[i + c]));
                maxDelta = Math.Max(maxDelta, delta);
                if (delta > Tolerance) different++;
            }
            var share = different / (double)(a.Length / 4);
            var ok = share <= MaxDifferent;
            if (!ok) failed++;
            Console.WriteLine($"{scenario.Name,-24} {share,17:P2} {maxDelta,18}  {(ok ? "same" : "DIFFERENT")}");
            if (outDir != null)
            {
                using (var nskiaImage = nskia.Surface.MakeImageSnapshot()!)
                using (var options = new SkPngEncoder.Options())
                using (var png = SkPngEncoder.Encode(null, nskiaImage, options)!)
                    File.WriteAllBytes(Path.Combine(outDir, $"{scenario.Name}.nskia.png"), png.ByteSpan);
                using var image = skiaSharp.Surface.Snapshot();
                using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Path.Combine(outDir, $"{scenario.Name}.skiasharp.png"), data.ToArray());
            }
        }
        return failed == 0 ? 0 : 1;
    }
}
