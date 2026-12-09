namespace Avalonia.NSkia;

/// <summary>
/// An <c>SkStreamAsset</c> that reads a .NET <see cref="Stream"/>. Pass <see cref="ManagedSkStreamAsset.Native"/> where
/// Skia takes a stream; Skia reads the stream directly, without copying it first. A stream that cannot seek still
/// works for sequential readers (codecs); rewinding and seeking then fail. The stream must stay open while Skia uses
/// this object, and this object does not close it.
/// </summary>
public sealed unsafe class SkManagedStream : ManagedSkStreamAsset
{
    readonly Stream _stream;
    readonly long _origin;
    bool _atEnd;

    /// <summary>Reads <paramref name="stream"/> from its current position.</summary>
    public SkManagedStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("The stream cannot be read.", nameof(stream));
        _stream = stream;
        _origin = stream.CanSeek ? stream.Position : 0;
    }

    /// <inheritdoc/>
    protected override nuint Read(nint buffer, nuint size)
    {
        nuint done = 0;
        if (buffer == 0)
        {
            // A null buffer skips size bytes.
            if (_stream.CanSeek)
            {
                var skip = (long)Math.Min(size, (nuint)Math.Max(0, _stream.Length - _stream.Position));
                _stream.Position += skip;
                _atEnd = _stream.Position >= _stream.Length;
                return (nuint)skip;
            }
            Span<byte> scratch = stackalloc byte[4096];
            while (done < size)
            {
                var n = _stream.Read(scratch[..(int)Math.Min(size - done, (nuint)scratch.Length)]);
                if (n == 0) { _atEnd = true; break; }
                done += (nuint)n;
            }
            return done;
        }
        while (done < size)
        {
            var n = _stream.Read(new Span<byte>((byte*)buffer + done, (int)Math.Min(size - done, int.MaxValue)));
            if (n == 0) { _atEnd = true; break; }
            done += (nuint)n;
        }
        return done;
    }

    /// <inheritdoc/>
    protected override bool IsAtEnd() => _stream.CanSeek ? _stream.Position >= _stream.Length : _atEnd;

    /// <inheritdoc/>
    protected override bool Rewind()
    {
        if (!_stream.CanSeek) return false;
        _stream.Position = _origin;
        _atEnd = false;
        return true;
    }

    /// <inheritdoc/>
    protected override bool HasPosition() => _stream.CanSeek;

    /// <inheritdoc/>
    protected override nuint GetPosition() => _stream.CanSeek ? (nuint)(_stream.Position - _origin) : 0;

    /// <inheritdoc/>
    protected override bool Seek(nuint position)
    {
        if (!_stream.CanSeek) return false;
        _stream.Position = Math.Min(_origin + (long)position, _stream.Length);
        return true;
    }

    /// <inheritdoc/>
    protected override bool Move(long offset)
    {
        if (!_stream.CanSeek) return false;
        _stream.Position = Math.Clamp(_stream.Position + offset, _origin, _stream.Length);
        return true;
    }

    /// <inheritdoc/>
    protected override bool HasLength() => _stream.CanSeek;

    /// <inheritdoc/>
    protected override nuint GetLength() => _stream.CanSeek ? (nuint)(_stream.Length - _origin) : 0;

    /// <summary>A .NET stream has one position, so this stream cannot be duplicated.</summary>
    protected override SkStreamAsset? OnDuplicate() => null;

    /// <summary>A .NET stream has one position, so this stream cannot be forked.</summary>
    protected override SkStreamAsset? OnFork() => null;
}

/// <summary>
/// An <c>SkWStream</c> that writes to a .NET <see cref="Stream"/>. Pass <see cref="ManagedSkWStream.Native"/> where Skia
/// takes a write stream (encoders, PDF and SVG documents). This object does not close the stream.
/// </summary>
public sealed unsafe class SkManagedWStream : ManagedSkWStream
{
    readonly Stream _stream;
    long _written;

    /// <summary>Writes to <paramref name="stream"/>.</summary>
    public SkManagedWStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite) throw new ArgumentException("The stream cannot be written.", nameof(stream));
        _stream = stream;
    }

    /// <inheritdoc/>
    protected override bool Write(nint buffer, nuint size)
    {
        for (nuint done = 0; done < size;)
        {
            var n = (int)Math.Min(size - done, int.MaxValue);
            _stream.Write(new ReadOnlySpan<byte>((byte*)buffer + done, n));
            done += (nuint)n;
        }
        _written += (long)size;
        return true;
    }

    /// <inheritdoc/>
    protected override void Flush() => _stream.Flush();

    /// <inheritdoc/>
    protected override nuint BytesWritten() => (nuint)_written;
}
