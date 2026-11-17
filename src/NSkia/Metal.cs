using System.Runtime.InteropServices;
using NSkia.Interop;
using NSkia.Runtime;

namespace NSkia.Interop
{
    public static unsafe partial class Native
    {
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_GrDirectContexts_MakeMetal")]
            public static partial nint GrDirectContexts_MakeMetal(nint device, nint queue, nint options);

            [LibraryImport(Library, EntryPoint = "nskia_manual_GrBackendRenderTargets_MakeMtl")]
            public static partial nint GrBackendRenderTargets_MakeMtl(int width, int height, nint texture);

            [LibraryImport(Library, EntryPoint = "nskia_manual_GrBackendTextures_MakeMtl")]
            public static partial nint GrBackendTextures_MakeMtl(int width, int height, byte mipmapped, nint texture);

            [LibraryImport(Library, EntryPoint = "nskia_manual_GrBackendFormats_MakeMtl")]
            public static partial nint GrBackendFormats_MakeMtl(uint pixelFormat);

            [LibraryImport(Library, EntryPoint = "nskia_manual_graphite_ContextFactory_MakeMetal")]
            public static partial nint graphite_ContextFactory_MakeMetal(nint device, nint queue, nint options);

            [LibraryImport(Library, EntryPoint = "nskia_manual_graphite_BackendTextures_MakeMetal")]
            public static partial nint graphite_BackendTextures_MakeMetal(int width, int height, nint texture);
        }
    }
}

namespace NSkia.Gpu.Ganesh
{
    public static partial class GrDirectContexts
    {
        /// <summary>
        /// Makes a Metal context (<c>GrDirectContexts::MakeMetal</c>). <paramref name="device"/> is an
        /// <c>id&lt;MTLDevice&gt;</c> and <paramref name="queue"/> an <c>id&lt;MTLCommandQueue&gt;</c>; the context retains
        /// both. Available on macOS, iOS, tvOS and Mac Catalyst.
        /// </summary>
        public static GrDirectContext? MakeMetal(nint device, nint queue, GrContextOptions? options = null)
        {
            var r = Native.Manual.GrDirectContexts_MakeMetal(device, queue, SkObject.HandleOrNull(options));
            GC.KeepAlive(options);
            return GrDirectContext.Adopt(r);
        }
    }

    public static partial class GrBackendRenderTargets
    {
        /// <summary>
        /// Wraps an <c>id&lt;MTLTexture&gt;</c> as a render target (<c>GrBackendRenderTargets::MakeMtl</c>). The render
        /// target retains the texture.
        /// </summary>
        public static GrBackendRenderTarget MakeMtl(int width, int height, nint texture)
            => GrBackendRenderTarget.Adopt(Native.Manual.GrBackendRenderTargets_MakeMtl(width, height, texture))!;
    }

    public static partial class GrBackendTextures
    {
        /// <summary>
        /// Wraps an <c>id&lt;MTLTexture&gt;</c> as a backend texture (<c>GrBackendTextures::MakeMtl</c>). The backend
        /// texture retains the texture.
        /// </summary>
        public static GrBackendTexture MakeMtl(int width, int height, Mipmapped mipmapped, nint texture)
            => GrBackendTexture.Adopt(Native.Manual.GrBackendTextures_MakeMtl(width, height, (byte)mipmapped, texture))!;
    }

    public static partial class GrBackendFormats
    {
        /// <summary>A backend format for an <c>MTLPixelFormat</c> value (<c>GrBackendFormats::MakeMtl</c>).</summary>
        public static GrBackendFormat MakeMtl(uint pixelFormat)
            => GrBackendFormat.Adopt(Native.Manual.GrBackendFormats_MakeMtl(pixelFormat))!;
    }
}

namespace NSkia.Gpu.Graphite
{
    public static partial class ContextFactory
    {
        /// <summary>
        /// Makes a Graphite Metal context (<c>skgpu::graphite::ContextFactory::MakeMetal</c>). <paramref name="device"/>
        /// is an <c>id&lt;MTLDevice&gt;</c> and <paramref name="queue"/> an <c>id&lt;MTLCommandQueue&gt;</c>; the
        /// context retains both.
        /// </summary>
        public static Context? MakeMetal(nint device, nint queue, ContextOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            var r = Native.Manual.graphite_ContextFactory_MakeMetal(device, queue, options.Handle);
            GC.KeepAlive(options);
            return Context.Adopt(r);
        }
    }

    public static partial class BackendTextures
    {
        /// <summary>Wraps an <c>id&lt;MTLTexture&gt;</c> (<c>skgpu::graphite::BackendTextures::MakeMetal</c>).</summary>
        public static BackendTexture MakeMetal(SkISize dimensions, nint texture)
            => BackendTexture.Adopt(Native.Manual.graphite_BackendTextures_MakeMetal(dimensions.Width, dimensions.Height, texture))!;
    }
}
