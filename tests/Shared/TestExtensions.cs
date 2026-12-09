using Avalonia.NSkia;

/// <summary>Shortcuts the tests use for data and encoding.</summary>
internal static class TestExtensions
{
    extension(SkData)
    {
        /// <summary>Copies <paramref name="bytes"/> into a new SkData.</summary>
        public static SkData FromSpan(ReadOnlySpan<byte> bytes) =>
            SkData.MakeWithCopy(bytes) ?? throw new InvalidOperationException("SkData::MakeWithCopy failed");
    }

    extension(SkImage image)
    {
        public SkData? EncodeToPng()
        {
            using var options = new SkPngEncoder.Options();
            return SkPngEncoder.Encode(null, image, options);
        }

        public SkData? EncodeToJpeg(int quality)
        {
            using var options = new SkJpegEncoder.Options { Quality = quality };
            return SkJpegEncoder.Encode(null, image, options);
        }

        public SkData? EncodeToWebp(float quality)
        {
            using var options = new SkWebpEncoder.Options { Quality = quality };
            return SkWebpEncoder.Encode(null, image, options);
        }

        /// <summary>Encodes the image as PNG and writes it to <paramref name="path"/>.</summary>
        public void SaveAsPng(string path)
        {
            using var data = image.EncodeToPng() ?? throw new InvalidOperationException("PNG encoding failed");
            using var file = File.Create(path);
            file.Write(data.ByteSpan);
        }
    }
}
