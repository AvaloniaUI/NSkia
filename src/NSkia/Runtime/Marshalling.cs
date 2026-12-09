using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Text;

namespace Avalonia.NSkia.Runtime;

/// <summary>
/// UTF-8 conversion of a string argument with a terminating NUL. Uses the caller's stack buffer up to
/// <see cref="StackSize"/> bytes and <see cref="ArrayPool{T}.Shared"/> above that.
/// </summary>
public ref struct Utf8Arg
{
    /// <summary>Size of the stack buffer the generated code passes in.</summary>
    public const int StackSize = 512;

    byte[]? _rented;
    readonly Span<byte> _bytes;

    /// <summary>Encodes <paramref name="value"/>. A null string gives an empty span.</summary>
    public Utf8Arg(string? value, Span<byte> stackBuffer)
    {
        _rented = null;
        if (value is null)
        {
            _bytes = default;
            Length = 0;
            return;
        }
        var max = Encoding.UTF8.GetMaxByteCount(value.Length) + 1;
        Span<byte> buffer;
        if (max <= stackBuffer.Length) buffer = stackBuffer;
        else
        {
            var needed = Encoding.UTF8.GetByteCount(value) + 1;
            if (needed <= stackBuffer.Length) buffer = stackBuffer;
            else
            {
                _rented = ArrayPool<byte>.Shared.Rent(needed);
                buffer = _rented;
            }
        }
        var n = Encoding.UTF8.GetBytes(value, buffer);
        buffer[n] = 0;
        _bytes = buffer.Slice(0, n + 1);
        Length = (nuint)n;
    }

    /// <summary>The UTF-8 bytes including the terminating NUL.</summary>
    public readonly Span<byte> Bytes => _bytes;

    /// <summary>The length in bytes without the NUL.</summary>
    public nuint Length { get; }

    /// <summary>Returns a pooled buffer.</summary>
    public void Dispose()
    {
        if (_rented != null)
        {
            ArrayPool<byte>.Shared.Return(_rented);
            _rented = null;
        }
    }
}

/// <summary>Native handles of a span of wrappers, on the stack when there are few of them.</summary>
public ref struct HandleArray
{
    /// <summary>Largest count that the generated code puts on the stack.</summary>
    public const int StackCount = 32;

    nint[]? _rented;

    /// <summary>Uses <paramref name="stack"/> when it is large enough, otherwise rents an array.</summary>
    public HandleArray(Span<nint> stack, int count)
    {
        if (count <= stack.Length)
        {
            _rented = null;
            Span = stack.Slice(0, count);
        }
        else
        {
            _rented = ArrayPool<nint>.Shared.Rent(count);
            Span = _rented.AsSpan(0, count);
        }
    }

    /// <summary>The handles.</summary>
    public Span<nint> Span { get; }

    /// <summary>Gets or sets one handle.</summary>
    public nint this[int index]
    {
        readonly get => Span[index];
        set => Span[index] = value;
    }

    /// <summary>Returns a rented array.</summary>
    public void Dispose()
    {
        if (_rented != null)
        {
            ArrayPool<nint>.Shared.Return(_rented);
            _rented = null;
        }
    }
}

/// <summary>NUL-terminated UTF-8 copies of strings in native memory, for string array parameters.</summary>
public unsafe struct Utf8StringArray : IDisposable
{
    byte** _pointers;
    int _count;

    /// <summary>Copies <paramref name="strings"/>.</summary>
    public Utf8StringArray(ReadOnlySpan<string> strings)
    {
        _count = strings.Length;
        _pointers = (byte**)NativeMemory.Alloc((nuint)Math.Max(1, strings.Length), (nuint)sizeof(byte*));
        for (var i = 0; i < strings.Length; i++)
        {
            var s = strings[i] ?? string.Empty;
            var n = Encoding.UTF8.GetByteCount(s);
            var p = (byte*)NativeMemory.Alloc((nuint)n + 1);
            Encoding.UTF8.GetBytes(s, new Span<byte>(p, n));
            p[n] = 0;
            _pointers[i] = p;
        }
    }

    /// <summary>The array of string pointers.</summary>
    public readonly byte** Pointers => _pointers;

    /// <summary>Frees the copies.</summary>
    public void Dispose()
    {
        if (_pointers == null) return;
        for (var i = 0; i < _count; i++) NativeMemory.Free(_pointers[i]);
        NativeMemory.Free(_pointers);
        _pointers = null;
    }
}

[StructLayout(LayoutKind.Sequential)]
struct NativeStringData
{
    public nint Data;
    public nuint Length;
    public int Utf16;
}

[StructLayout(LayoutKind.Sequential)]
struct NativeVectorData
{
    public nint Data;
    public nuint Count;
    public nuint ElementSize;
}

/// <summary>Reads strings returned by thunks (<c>nskia_string*</c>) and plain UTF-8 pointers.</summary>
public static unsafe class NativeString
{
    /// <summary>Copies a returned <c>nskia_string</c> into a <see cref="string"/> and frees it.</summary>
    public static string Take(nint s)
    {
        if (s == 0) return string.Empty;
        try
        {
            var d = (NativeStringData*)s;
            return d->Utf16 != 0
                ? new string((char*)d->Data, 0, checked((int)d->Length))
                : Encoding.UTF8.GetString((byte*)d->Data, checked((int)d->Length));
        }
        finally
        {
            Interop.Native.Runtime.string_free(s);
        }
    }

    /// <summary>Copies as much of a returned string as fits into <paramref name="destination"/> (UTF-16), frees it, and returns the full length.</summary>
    public static int CopyTo(nint s, Span<char> destination)
    {
        if (s == 0) return 0;
        try
        {
            var d = (NativeStringData*)s;
            if (d->Utf16 != 0)
            {
                var src = new ReadOnlySpan<char>((void*)d->Data, checked((int)d->Length));
                src.Slice(0, Math.Min(src.Length, destination.Length)).CopyTo(destination);
                return src.Length;
            }
            var bytes = new ReadOnlySpan<byte>((void*)d->Data, checked((int)d->Length));
            var total = Encoding.UTF8.GetCharCount(bytes);
            if (total <= destination.Length) Encoding.UTF8.GetChars(bytes, destination);
            else
            {
                var decoder = Encoding.UTF8.GetDecoder();
                decoder.Convert(bytes, destination, true, out _, out _, out _);
            }
            return total;
        }
        finally
        {
            Interop.Native.Runtime.string_free(s);
        }
    }

    /// <summary>Copies as much of a returned string as fits into <paramref name="destination"/> (UTF-8), frees it, and returns the full length in bytes.</summary>
    public static int CopyUtf8To(nint s, Span<byte> destination)
    {
        if (s == 0) return 0;
        try
        {
            var d = (NativeStringData*)s;
            if (d->Utf16 != 0)
            {
                var chars = new ReadOnlySpan<char>((void*)d->Data, checked((int)d->Length));
                var total = Encoding.UTF8.GetByteCount(chars);
                if (total <= destination.Length) Encoding.UTF8.GetBytes(chars, destination);
                else Encoding.UTF8.GetEncoder().Convert(chars, destination, true, out _, out _, out _);
                return total;
            }
            var src = new ReadOnlySpan<byte>((void*)d->Data, checked((int)d->Length));
            src.Slice(0, Math.Min(src.Length, destination.Length)).CopyTo(destination);
            return src.Length;
        }
        finally
        {
            Interop.Native.Runtime.string_free(s);
        }
    }

    /// <summary>Decodes a NUL-terminated UTF-8 string owned by native code. Returns null for a null pointer.</summary>
    public static string? FromUtf8(byte* p) => p == null ? null : Marshal.PtrToStringUTF8((nint)p);

    /// <summary>Decodes a UTF-8 string of known length owned by native code.</summary>
    public static string FromUtf8(byte* p, nuint length) => p == null ? string.Empty : Encoding.UTF8.GetString(p, checked((int)length));
}

/// <summary>Reads vectors returned by thunks (<c>nskia_vector*</c>).</summary>
public static unsafe class NativeVector
{
    /// <summary>Copies a returned vector into a new array and frees it.</summary>
    public static T[] Take<T>(nint v) where T : unmanaged
    {
        if (v == 0) return [];
        try
        {
            var d = (NativeVectorData*)v;
            var src = new ReadOnlySpan<T>((void*)d->Data, checked((int)d->Count));
            return src.ToArray();
        }
        finally
        {
            Interop.Native.Runtime.vector_free(v);
        }
    }

    /// <summary>Decodes a returned list of strings (<c>nskia::make_string_list</c>) and frees it.</summary>
    public static string[] TakeStrings(nint v)
    {
        if (v == 0) return [];
        try
        {
            var d = (NativeVectorData*)v;
            var refs = new ReadOnlySpan<(nint Data, nuint Length)>((void*)d->Data, checked((int)d->Count));
            var result = new string[refs.Length];
            for (var i = 0; i < refs.Length; i++) result[i] = NativeString.FromUtf8((byte*)refs[i].Data, refs[i].Length);
            return result;
        }
        finally
        {
            Interop.Native.Runtime.vector_free(v);
        }
    }

    /// <summary>Wraps returned handles, each holding one reference, and frees the vector.</summary>
    public static T[] TakeWrappers<T>(nint v, Func<nint, T?> wrap) where T : class
    {
        var handles = Take<nint>(v);
        var result = new T[handles.Length];
        for (var i = 0; i < handles.Length; i++) result[i] = wrap(handles[i])!;
        return result;
    }

    /// <summary>Copies as much of a returned vector as fits into <paramref name="destination"/>, frees it, and returns the full count.</summary>
    public static int CopyTo<T>(nint v, Span<T> destination) where T : unmanaged
    {
        if (v == 0) return 0;
        try
        {
            var d = (NativeVectorData*)v;
            var src = new ReadOnlySpan<T>((void*)d->Data, checked((int)d->Count));
            src.Slice(0, Math.Min(src.Length, destination.Length)).CopyTo(destination);
            return src.Length;
        }
        finally
        {
            Interop.Native.Runtime.vector_free(v);
        }
    }
}

/// <summary>Arrays of wrappers over contiguous native elements.</summary>
public static class WrapperArray
{
    /// <summary>Borrowed wrappers for <paramref name="count"/> elements at <paramref name="data"/>, kept valid by <paramref name="parent"/>.</summary>
    public static T[] Borrow<T>(nint data, nuint count, nuint stride, SkObject parent, Func<nint, SkObject, T> borrow)
    {
        if (count == 0) return [];
        var result = new T[checked((int)count)];
        for (var i = 0; i < result.Length; i++)
            result[i] = borrow(data + (nint)(stride * (nuint)i), parent);
        return result;
    }
}

/// <summary>Refs into blittable structs whose methods ran on a copy or on a pinned pointer.</summary>
public static unsafe class StructRef
{
    /// <summary>
    /// <paramref name="p"/> moved from <paramref name="self"/> onto <paramref name="owner"/> when it points into
    /// <paramref name="self"/>; otherwise <paramref name="p"/> itself.
    /// </summary>
    public static ref TElem Rebase<TOwner, TElem>(ref TOwner owner, TOwner* self, TElem* p) where TOwner : unmanaged where TElem : unmanaged
    {
        var offset = (nint)((byte*)p - (byte*)self);
        if (offset >= 0 && offset < sizeof(TOwner))
            return ref Unsafe.As<byte, TElem>(ref Unsafe.AddByteOffset(ref Unsafe.As<TOwner, byte>(ref owner), offset));
        return ref *p;
    }
}

/// <summary>
/// A NUL-terminated UTF-8 copy of a string in native memory that lives as long as this object. A wrapper keeps one
/// for each <c>const char*</c> field it sets, so the field never points to freed memory.
/// </summary>
public sealed unsafe class NativeUtf8String
{
    readonly byte* _bytes;

    /// <summary>Copies <paramref name="value"/>; null gives a null pointer.</summary>
    public NativeUtf8String(string? value)
    {
        if (value == null) return;
        var n = Encoding.UTF8.GetByteCount(value);
        Length = (nuint)n;
        _bytes = (byte*)NativeMemory.Alloc((nuint)n + 1);
        Encoding.UTF8.GetBytes(value, new Span<byte>(_bytes, n));
        _bytes[n] = 0;
    }

    /// <summary>The copy, or null.</summary>
    public byte* Pointer => _bytes;

    /// <summary>The length of the copy in bytes, without the terminating NUL.</summary>
    public nuint Length { get; }

    /// <summary>Frees the copy.</summary>
    ~NativeUtf8String()
    {
        if (_bytes != null) NativeMemory.Free(_bytes);
    }
}

/// <summary>Elements owned by native code that a callback receives (a <c>std::vector</c> argument). Valid during the call.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly unsafe struct NativeSpan
{
    readonly void* _data;
    readonly nuint _length;

    /// <summary>The number of elements.</summary>
    public int Length => checked((int)_length);

    /// <summary>The address of the first element.</summary>
    public nint Address => (nint)_data;

    /// <summary>A view of <paramref name="length"/> elements at <paramref name="data"/>.</summary>
    public static NativeSpan Create<T>(T* data, int length) where T : unmanaged => new(data, (nuint)length);

    NativeSpan(void* data, nuint length)
    {
        _data = data;
        _length = length;
    }

    /// <summary>The elements as <typeparamref name="T"/>, which must have the native element's layout.</summary>
    public ReadOnlySpan<T> AsSpan<T>() where T : unmanaged => new(_data, Length);
}
