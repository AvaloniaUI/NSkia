using System.Runtime.InteropServices;
using Avalonia.NSkia.Gpu;
using Avalonia.NSkia.Gpu.Graphite;
using Avalonia.NSkia.Interop;
using Avalonia.NSkia.Runtime;

namespace Avalonia.NSkia.Interop
{
    public static unsafe partial class Native
    {
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_PromiseTextureFrom")]
            public static partial nint PromiseTextureFrom(nint recorder, int width, int height, nint textureInfo, SkColorInfoTwin* colorInfo,
                int origin, byte isVolatile, PromiseProcs* procs, nint ctx, byte* label, nuint labelLength);

            [LibraryImport(Library, EntryPoint = "nskia_manual_PromiseTextureFromYUVA")]
            public static partial nint PromiseTextureFromYUVA(nint recorder, nint info, nint colorSpace, byte isVolatile,
                PromiseProcs* procs, nint ctx, byte* label, nuint labelLength);

            /// <summary>The C# dispatchers of a promise image (<c>nskia_promise_procs</c>).</summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct PromiseProcs
            {
                public delegate* unmanaged<nint, int, nint*, nint> Fulfill;
                public delegate* unmanaged<nint, void> ImageRelease;
                public delegate* unmanaged<nint, void> TextureRelease;
            }
        }
    }
}

namespace Avalonia.NSkia.Gpu.Graphite
{
    /// <summary>
    /// The textures of a promise image (<c>SkImages::PromiseTextureFrom</c>). Skia calls <see cref="Fulfill"/> when a
    /// recording that draws the image is inserted, <see cref="TextureReleased"/> when it no longer uses a texture, and
    /// <see cref="ImageReleased"/> once, when the image is destroyed (also when it could not be made).
    /// </summary>
    public abstract class PromiseTextureSource
    {
        /// <summary>The texture of <paramref name="plane"/> (0 for a single texture), or null to fail the draw.</summary>
        protected internal abstract BackendTexture? Fulfill(int plane);

        /// <summary>Skia no longer uses <paramref name="texture"/>, which <see cref="Fulfill"/> returned.</summary>
        protected internal virtual void TextureReleased(BackendTexture texture) { }

        /// <summary>The image is destroyed; Skia calls nothing on this object after this.</summary>
        protected internal virtual void ImageReleased() { }
    }

    static unsafe class PromiseDispatch
    {
        sealed record Lent(PromiseTextureSource Source, BackendTexture Texture);

        public static readonly Native.Manual.PromiseProcs* Procs = Create();

        static Native.Manual.PromiseProcs* Create()
        {
            var procs = (Native.Manual.PromiseProcs*)NativeMemory.Alloc((nuint)sizeof(Native.Manual.PromiseProcs));
            procs->Fulfill = &Fulfill;
            procs->ImageRelease = &ImageRelease;
            procs->TextureRelease = &TextureRelease;
            return procs;
        }

        [UnmanagedCallersOnly]
        static nint Fulfill(nint ctx, int plane, nint* releaseCtx)
        {
            *releaseCtx = 0;
            try
            {
                var source = (PromiseTextureSource)GCHandle.FromIntPtr(ctx).Target!;
                var texture = source.Fulfill(plane);
                if (texture == null) return 0;
                // The release context keeps the texture wrapper alive until Skia releases it.
                *releaseCtx = GCHandle.ToIntPtr(GCHandle.Alloc(new Lent(source, texture)));
                return texture.Handle;
            }
            catch (Exception ex)
            {
                NSkiaRuntime.ReportCallbackException(ex);
                return 0;
            }
        }

        [UnmanagedCallersOnly]
        static void TextureRelease(nint releaseCtx)
        {
            if (releaseCtx == 0) return;
            var handle = GCHandle.FromIntPtr(releaseCtx);
            try
            {
                var lent = (Lent)handle.Target!;
                lent.Source.TextureReleased(lent.Texture);
            }
            catch (Exception ex)
            {
                NSkiaRuntime.ReportCallbackException(ex);
            }
            finally
            {
                handle.Free();
            }
        }

        [UnmanagedCallersOnly]
        static void ImageRelease(nint ctx)
        {
            var handle = GCHandle.FromIntPtr(ctx);
            try
            {
                ((PromiseTextureSource)handle.Target!).ImageReleased();
            }
            catch (Exception ex)
            {
                NSkiaRuntime.ReportCallbackException(ex);
            }
            finally
            {
                handle.Free();
            }
        }
    }
}

namespace Avalonia.NSkia
{
    public static unsafe partial class SkImages
    {
        /// <summary>
        /// A Graphite image whose texture <paramref name="source"/> supplies when Skia first needs it
        /// (<c>SkImages::PromiseTextureFrom</c>). Skia keeps <paramref name="source"/> until it calls
        /// <see cref="PromiseTextureSource.ImageReleased"/>.
        /// </summary>
        public static SkImage? PromiseTextureFrom(Recorder recorder, SkISize dimensions, TextureInfo textureInfo, in SkColorInfo colorInfo,
            Origin origin, Avalonia.NSkia.Gpu.Graphite.Volatile isVolatile, PromiseTextureSource source, string? label = null)
        {
            ArgumentNullException.ThrowIfNull(recorder);
            ArgumentNullException.ThrowIfNull(textureInfo);
            ArgumentNullException.ThrowIfNull(source);
            var ctx = GCHandle.ToIntPtr(GCHandle.Alloc(source));
            var twin = colorInfo.ToTwin();
            using var text = new Utf8Arg(label, stackalloc byte[Utf8Arg.StackSize]);
            fixed (byte* l = text.Bytes)
            {
                var r = Native.Manual.PromiseTextureFrom(recorder.Handle, dimensions.Width, dimensions.Height, textureInfo.Handle, &twin,
                    (int)origin, (byte)isVolatile, PromiseDispatch.Procs, ctx, label == null ? null : l, label == null ? 0 : (nuint)text.Length);
                GC.KeepAlive(recorder);
                GC.KeepAlive(textureInfo);
                colorInfo.KeepAlive();
                return SkImage.Adopt(r);
            }
        }

        /// <summary>
        /// A Graphite image whose planar textures <paramref name="source"/> supplies, one call per plane
        /// (<c>SkImages::PromiseTextureFromYUVA</c>).
        /// </summary>
        public static SkImage? PromiseTextureFromYUVA(Recorder recorder, YUVABackendTextureInfo info, SkColorSpace? colorSpace,
            Avalonia.NSkia.Gpu.Graphite.Volatile isVolatile, PromiseTextureSource source, string? label = null)
        {
            ArgumentNullException.ThrowIfNull(recorder);
            ArgumentNullException.ThrowIfNull(info);
            ArgumentNullException.ThrowIfNull(source);
            var ctx = GCHandle.ToIntPtr(GCHandle.Alloc(source));
            using var text = new Utf8Arg(label, stackalloc byte[Utf8Arg.StackSize]);
            fixed (byte* l = text.Bytes)
            {
                var r = Native.Manual.PromiseTextureFromYUVA(recorder.Handle, info.Handle, SkObject.HandleOrNull(colorSpace), (byte)isVolatile,
                    PromiseDispatch.Procs, ctx, label == null ? null : l, label == null ? 0 : (nuint)text.Length);
                GC.KeepAlive(recorder);
                GC.KeepAlive(info);
                GC.KeepAlive(colorSpace);
                return SkImage.Adopt(r);
            }
        }
    }
}
