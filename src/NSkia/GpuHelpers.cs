using System.Runtime.InteropServices;
using Avalonia.NSkia.Gpu.Vulkan;
using Avalonia.NSkia.Interop;
using Avalonia.NSkia.Runtime;

namespace Avalonia.NSkia.Interop
{
    public static unsafe partial class Native
    {
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_VulkanMemoryAllocators_Make")]
            public static partial nint VulkanMemoryAllocators_Make(nint backendContext, byte threadSafe);

            [LibraryImport(Library, EntryPoint = "nskia_manual_GrRecordingContext_asDirectContext")]
            public static partial nint GrRecordingContext_asDirectContext(nint context);

            [LibraryImport(Library, EntryPoint = "nskia_manual_graphite_Context_readPixels")]
            public static partial byte graphite_Context_readPixels(nint context, nint surface, SkImageInfoTwin* dstInfo, void* pixels, nuint rowBytes, int srcX, int srcY);
        }
    }
}

namespace Avalonia.NSkia.Gpu.Ganesh
{
    public partial class GrRecordingContext
    {
        /// <summary>This context as a <see cref="GrDirectContext"/>, or null for a recording-only context (<c>asDirectContext</c>).</summary>
        public GrDirectContext? AsDirectContext()
        {
            var r = Native.Manual.GrRecordingContext_asDirectContext(Handle);
            GC.KeepAlive(this);
            return GrDirectContext.Borrow(r, this);
        }
    }

    public partial class GrGLInterface
    {
        /// <summary>
        /// Builds a GL interface from a GetProc (from SDL, EGL or GLX): <c>GrGLMakeAssembledInterface</c>.
        /// NSkia never loads libGL itself.
        /// </summary>
        public static GrGLInterface? Create(Func<string, nint> getProc)
        {
            ArgumentNullException.ThrowIfNull(getProc);
            return GrGLAssembleInterface.GrGLMakeAssembledInterface(getProc, static (f, name) => f(Marshal.PtrToStringUTF8(name)!));
        }

        /// <summary>Builds a GL interface from an unmanaged GetProc and its context (zero-allocation path).</summary>
        public static unsafe GrGLInterface? Create(delegate* unmanaged<void*, byte*, nint> getProc, void* context)
            => GrGLAssembleInterface.GrGLMakeAssembledInterface((nint)context, (delegate* unmanaged<nint, byte*, nint>)getProc);
    }
}

namespace Avalonia.NSkia.Gpu.Vulkan
{
    public partial class VulkanBackendContext
    {
        readonly record struct ProcLoaders(nint GetInstanceProcAddr, nint GetDeviceProcAddr);

        /// <summary>
        /// Makes a backend context for Ganesh or Graphite. <paramref name="getInstanceProcAddr"/> and
        /// <paramref name="getDeviceProcAddr"/> are <c>vkGetInstanceProcAddr</c> and <c>vkGetDeviceProcAddr</c>; the
        /// Vulkan handles map to nint. NSkia does not bind Vulkan itself.
        /// </summary>
        public static VulkanBackendContext Create(nint instance, nint physicalDevice, nint device, nint queue, uint graphicsQueueIndex,
            nint getInstanceProcAddr, nint getDeviceProcAddr, uint maxApiVersion = 0x00403000)
        {
            var ctx = new VulkanBackendContext
            {
                Instance = instance,
                PhysicalDevice = physicalDevice,
                Device = device,
                Queue = queue,
                GraphicsQueueIndex = graphicsQueueIndex,
                MaxAPIVersion = maxApiVersion,
            };
            ctx.SetGetProcAddresses(getInstanceProcAddr, getDeviceProcAddr);
            using var allocator = CreateDefaultMemoryAllocator(ctx);
            ctx.MemoryAllocator = allocator ?? throw new InvalidOperationException("Could not create the Vulkan memory allocator");
            return ctx;
        }

        /// <summary>
        /// Creates Skia's default (VMA) memory allocator for a backend context whose handles and GetProc are set
        /// (<c>skgpu::VulkanMemoryAllocators::Make</c>). Ganesh and Graphite need one in <see cref="MemoryAllocator"/>.
        /// </summary>
        public static VulkanMemoryAllocator? CreateDefaultMemoryAllocator(VulkanBackendContext context, bool threadSafe = true)
        {
            ArgumentNullException.ThrowIfNull(context);
            var r = Native.Manual.VulkanMemoryAllocators_Make(context.Handle, threadSafe ? (byte)1 : (byte)0);
            GC.KeepAlive(context);
            return VulkanMemoryAllocator.Adopt(r);
        }

        /// <summary>Fills <c>fGetProc</c> from <c>vkGetInstanceProcAddr</c> and <c>vkGetDeviceProcAddr</c> through the std::function adapter.</summary>
        public unsafe void SetGetProcAddresses(nint getInstanceProcAddr, nint getDeviceProcAddr)
        {
            SetGetProc(new ProcLoaders(getInstanceProcAddr, getDeviceProcAddr), static (loaders, name, instance, device) =>
            {
                if (device != 0 && loaders.GetDeviceProcAddr != 0)
                {
                    var p = ((delegate* unmanaged<nint, nint, nint>)loaders.GetDeviceProcAddr)(device, name);
                    if (p != 0) return p;
                }
                return ((delegate* unmanaged<nint, nint, nint>)loaders.GetInstanceProcAddr)(instance, name);
            });
        }
    }
}

namespace Avalonia.NSkia.Gpu.Graphite
{
    public partial class Context
    {
        /// <summary>
        /// Reads pixels of a Graphite surface synchronously (asyncRescaleAndReadPixels, then submit with SyncToCpu::kYes).
        /// </summary>
        public unsafe bool ReadPixels(SkSurface surface, in SkImageInfo dstInfo, Span<byte> pixels, nuint rowBytes, int srcX = 0, int srcY = 0)
        {
            ArgumentNullException.ThrowIfNull(surface);
            if ((nuint)pixels.Length < rowBytes * (nuint)Math.Max(0, dstInfo.Height - 1) + dstInfo.MinRowBytes)
                throw new ArgumentException("The pixel buffer is too small.", nameof(pixels));
            var twin = dstInfo.ToTwin();
            byte r;
            fixed (byte* p = pixels)
                r = Native.Manual.graphite_Context_readPixels(Handle, surface.Handle, &twin, p, rowBytes, srcX, srcY);
            dstInfo.KeepAlive();
            GC.KeepAlive(this);
            GC.KeepAlive(surface);
            return r != 0;
        }
    }
}
