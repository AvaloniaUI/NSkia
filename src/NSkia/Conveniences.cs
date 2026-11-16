using NSkia.Gpu.Ganesh;

namespace NSkia;

public partial class SkData
{
    /// <summary>Copies <paramref name="bytes"/> into a new SkData (<c>SkData::MakeWithCopy</c>).</summary>
    public static SkData FromSpan(ReadOnlySpan<byte> bytes) =>
        MakeWithCopy(bytes) ?? throw new InvalidOperationException("SkData::MakeWithCopy failed");

    /// <summary>Copies all remaining bytes of <paramref name="stream"/> into a new SkData. The stream is not adapted.</summary>
    public static unsafe SkData FromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream.CanSeek)
        {
            var length = checked((int)(stream.Length - stream.Position));
            var data = MakeUninitialized((nuint)length) ?? throw new InvalidOperationException("SkData::MakeUninitialized failed");
            var target = new Span<byte>((void*)data.WritableData(), length);
            stream.ReadExactly(target);
            return data;
        }
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return FromSpan(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>The bytes of this SkData. Valid while this object is alive.</summary>
    public unsafe ReadOnlySpan<byte> AsSpan()
    {
        var r = new ReadOnlySpan<byte>((void*)Data, checked((int)Size));
        GC.KeepAlive(this);
        return r;
    }

    /// <summary>Copies the bytes into a new array.</summary>
    public byte[] ToArray() => AsSpan().ToArray();
}

public partial class SkImage
{
    /// <summary>Encodes the image as PNG (<c>SkPngEncoder::Encode</c>). Pass a context for a GPU-backed image.</summary>
    public SkData? EncodeToPng(SkPngEncoder.Options? options = null, GrDirectContext? context = null)
    {
        if (options != null) return SkPngEncoder.Encode(context, this, options);
        using var o = new SkPngEncoder.Options();
        return SkPngEncoder.Encode(context, this, o);
    }

    /// <summary>Encodes the image as JPEG (<c>SkJpegEncoder::Encode</c>).</summary>
    public SkData? EncodeToJpeg(int quality = 100, GrDirectContext? context = null)
    {
        using var o = new SkJpegEncoder.Options { Quality = quality };
        return SkJpegEncoder.Encode(context, this, o);
    }

    /// <summary>Encodes the image as WebP (<c>SkWebpEncoder::Encode</c>).</summary>
    public SkData? EncodeToWebp(float quality = 100, bool lossless = false, GrDirectContext? context = null)
    {
        using var o = new SkWebpEncoder.Options { Quality = quality, Compression = lossless ? SkWebpEncoder.Compression.Lossless : SkWebpEncoder.Compression.Lossy };
        return SkWebpEncoder.Encode(context, this, o);
    }

    /// <summary>Encodes the image as PNG and writes it to <paramref name="path"/>.</summary>
    public void SaveAsPng(string path)
    {
        using var data = EncodeToPng() ?? throw new InvalidOperationException("PNG encoding failed");
        File.WriteAllBytes(path, data.AsSpan());
    }
}

public partial class SkSurface
{
    /// <summary>Snapshots the surface and writes it to <paramref name="path"/> as PNG.</summary>
    public void SaveAsPng(string path)
    {
        using var image = MakeImageSnapshot() ?? throw new InvalidOperationException("Snapshot failed");
        image.SaveAsPng(path);
    }
}
