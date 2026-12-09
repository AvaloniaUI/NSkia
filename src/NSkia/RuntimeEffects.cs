using System.Runtime.InteropServices;
using Avalonia.NSkia.Runtime;

namespace Avalonia.NSkia.Interop
{
    public static unsafe partial class Native
    {
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_SkRuntimeEffectBuilder_setUniform")]
            public static partial byte SkRuntimeEffectBuilder_setUniform(nint builder, byte* name, nuint nameLength, void* data, nuint size);

            [LibraryImport(Library, EntryPoint = "nskia_manual_SkRuntimeEffectBuilder_setUniformMatrix")]
            public static partial byte SkRuntimeEffectBuilder_setUniformMatrix(nint builder, byte* name, nuint nameLength, SkMatrix* matrix);

            [LibraryImport(Library, EntryPoint = "nskia_manual_SkRuntimeEffectBuilder_setChild")]
            public static partial byte SkRuntimeEffectBuilder_setChild(nint builder, byte* name, nuint nameLength, int kind, nint child);
        }
    }
}

namespace Avalonia.NSkia
{
    public unsafe partial class SkRuntimeEffectBuilder
    {
        /// <summary>
        /// Writes the bytes of the uniform <paramref name="name"/> (<c>builder.uniform(name) = value</c>). Returns false
        /// when the effect has no such uniform or its size is not <paramref name="data"/>.Length.
        /// </summary>
        public bool SetUniform(string name, ReadOnlySpan<byte> data)
        {
            using var n = new Utf8Arg(name, stackalloc byte[Utf8Arg.StackSize]);
            byte r;
            fixed (byte* pn = n.Bytes)
            fixed (byte* pd = data)
                r = Interop.Native.Manual.SkRuntimeEffectBuilder_setUniform(Handle, pn, n.Length, pd, (nuint)data.Length);
            GC.KeepAlive(this);
            return r != 0;
        }

        /// <summary>Writes an array or vector uniform from <paramref name="values"/> (<c>float</c>, <c>int</c>, <see cref="SkPoint"/>, <see cref="SkColor4f"/>, ...).</summary>
        public bool SetUniform<T>(string name, ReadOnlySpan<T> values) where T : unmanaged
            => SetUniform(name, MemoryMarshal.AsBytes(values));

        /// <summary>Writes a scalar, vector or struct uniform from <paramref name="value"/>.</summary>
        public bool SetUniform<T>(string name, T value) where T : unmanaged
            => SetUniform(name, MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)));

        /// <summary>Writes a <c>float3x3</c> uniform from a matrix (column-major, as <c>builder.uniform(name) = matrix</c>).</summary>
        public bool SetUniform(string name, in SkMatrix matrix)
        {
            using var n = new Utf8Arg(name, stackalloc byte[Utf8Arg.StackSize]);
            byte r;
            fixed (byte* pn = n.Bytes)
            fixed (SkMatrix* pm = &matrix)
                r = Interop.Native.Manual.SkRuntimeEffectBuilder_setUniformMatrix(Handle, pn, n.Length, pm);
            GC.KeepAlive(this);
            return r != 0;
        }

        /// <summary>Sets the child <paramref name="name"/> to a shader, or clears it (<c>builder.child(name) = shader</c>).</summary>
        public bool SetChild(string name, SkShader? shader) => SetChild(name, 0, shader);

        /// <summary>Sets the child <paramref name="name"/> to a color filter, or clears it.</summary>
        public bool SetChild(string name, SkColorFilter? colorFilter) => SetChild(name, 1, colorFilter);

        /// <summary>Sets the child <paramref name="name"/> to a blender, or clears it.</summary>
        public bool SetChild(string name, SkBlender? blender) => SetChild(name, 2, blender);

        bool SetChild(string name, int kind, SkObject? child)
        {
            using var n = new Utf8Arg(name, stackalloc byte[Utf8Arg.StackSize]);
            byte r;
            fixed (byte* pn = n.Bytes)
                r = Interop.Native.Manual.SkRuntimeEffectBuilder_setChild(Handle, pn, n.Length, kind, SkObject.HandleOrNull(child));
            GC.KeepAlive(this);
            GC.KeepAlive(child);
            return r != 0;
        }
    }
}
