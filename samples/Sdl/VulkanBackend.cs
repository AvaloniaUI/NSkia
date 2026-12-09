using System.Runtime.InteropServices;
using Avalonia.NSkia.Gpu;
using Avalonia.NSkia.Gpu.Ganesh;
using Avalonia.NSkia.Gpu.Graphite;
using Avalonia.NSkia.Gpu.Vulkan;
using SDL3;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using Image = Silk.NET.Vulkan.Image;
using GraphiteSubmitInfo = Avalonia.NSkia.Gpu.Graphite.SubmitInfo;

namespace Avalonia.NSkia.Samples.Sdl;

/// <summary>
/// Ganesh Vulkan or Graphite Vulkan on an SDL window: a VkSurfaceKHR from SDL, a swapchain, and one Skia surface per
/// acquired swapchain image. Frames are synchronized on the CPU (acquire fence, submit with CPU sync) to keep it short.
/// </summary>
sealed unsafe class VulkanBackend(bool graphite) : IWindowBackend
{
    const uint ImageLayoutUndefined = 0;
    const uint ImageLayoutPresentSrc = 1000001002;

    Vk _vk = null!;
    Instance _instance;
    KhrSurface _khrSurface = null!;
    SurfaceKHR _surface;
    PhysicalDevice _physical;
    Device _device;
    Queue _queue;
    uint _queueIndex;
    KhrSwapchain _khrSwapchain = null!;
    SwapchainKHR _swapchain;
    Image[] _images = [];
    Format _format;
    Extent2D _extent;
    ImageUsageFlags _usage;
    Fence _fence;
    bool _recreate = true;

    VulkanBackendContext? _backend;
    GrDirectContext? _ganesh;
    Avalonia.NSkia.Gpu.Graphite.Context? _graphite;
    Recorder? _recorder;

    public string Name => graphite ? "Graphite Vulkan" : "Ganesh Vulkan";

    public void Initialize(nint window)
    {
        _vk = Vk.GetApi();
        var extensions = SDL.VulkanGetInstanceExtensions(out var extCount) ?? throw new InvalidOperationException("SDL_Vulkan_GetInstanceExtensions");
        var names = (byte**)SilkMarshal.StringArrayToPtr(extensions);
        var app = new ApplicationInfo { SType = StructureType.ApplicationInfo, ApiVersion = Vk.Version13 };
        var ici = new InstanceCreateInfo
        {
            SType = StructureType.InstanceCreateInfo, PApplicationInfo = &app,
            EnabledExtensionCount = extCount, PpEnabledExtensionNames = names,
        };
        Check(_vk.CreateInstance(&ici, null, out _instance), "vkCreateInstance");
        if (!SDL.VulkanCreateSurface(window, _instance.Handle, 0, out var surfaceHandle))
            throw new InvalidOperationException("SDL_Vulkan_CreateSurface: " + SDL.GetError());
        _surface = new SurfaceKHR((ulong)surfaceHandle);
        _vk.TryGetInstanceExtension(_instance, out _khrSurface);

        uint count = 0;
        _vk.EnumeratePhysicalDevices(_instance, &count, null);
        var devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* p = devices) _vk.EnumeratePhysicalDevices(_instance, &count, p);
        foreach (var device in devices)
        {
            uint qcount = 0;
            _vk.GetPhysicalDeviceQueueFamilyProperties(device, &qcount, null);
            var families = new QueueFamilyProperties[qcount];
            fixed (QueueFamilyProperties* f = families) _vk.GetPhysicalDeviceQueueFamilyProperties(device, &qcount, f);
            for (uint i = 0; i < qcount; i++)
            {
                _khrSurface.GetPhysicalDeviceSurfaceSupport(device, i, _surface, out var present);
                if ((families[i].QueueFlags & QueueFlags.GraphicsBit) != 0 && present)
                {
                    (_physical, _queueIndex) = (device, i);
                    goto found;
                }
            }
        }
        throw new InvalidOperationException("No Vulkan device can present to the window");
    found:
        PhysicalDeviceFeatures features;
        _vk.GetPhysicalDeviceFeatures(_physical, &features);
        var priority = 1f;
        var qci = new DeviceQueueCreateInfo { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = _queueIndex, QueueCount = 1, PQueuePriorities = &priority };
        var swapchainExt = (byte*)SilkMarshal.StringToPtr(KhrSwapchain.ExtensionName);
        var dci = new DeviceCreateInfo
        {
            SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1, PQueueCreateInfos = &qci,
            EnabledExtensionCount = 1, PpEnabledExtensionNames = &swapchainExt, PEnabledFeatures = &features,
        };
        Check(_vk.CreateDevice(_physical, &dci, null, out _device), "vkCreateDevice");
        _vk.GetDeviceQueue(_device, _queueIndex, 0, out _queue);
        _vk.TryGetDeviceExtension(_instance, _device, out _khrSwapchain);
        var fci = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
        Check(_vk.CreateFence(_device, &fci, null, out _fence), "vkCreateFence");

        var library = NativeLibrary.Load("libvulkan.so.1");
        _backend = VulkanBackendContext.Create(_instance.Handle, _physical.Handle, _device.Handle, _queue.Handle, _queueIndex,
            NativeLibrary.GetExport(library, "vkGetInstanceProcAddr"), NativeLibrary.GetExport(library, "vkGetDeviceProcAddr"), Vk.Version13);
        if (graphite)
        {
            using var options = new ContextOptions();
            _graphite = ContextFactory.MakeVulkan(_backend, options) ?? throw new InvalidOperationException("ContextFactory.MakeVulkan");
            _recorder = _graphite.MakeRecorder() ?? throw new InvalidOperationException("makeRecorder");
        }
        else
            _ganesh = GrDirectContexts.MakeVulkan(_backend) ?? throw new InvalidOperationException("GrDirectContexts.MakeVulkan");
    }

    static void Check(Result r, string what)
    {
        if (r != Result.Success) throw new InvalidOperationException($"{what} failed: {r}");
    }

    public void Resize() => _recreate = true;

    void CreateSwapchain(int width, int height)
    {
        _vk.DeviceWaitIdle(_device);
        SurfaceCapabilitiesKHR caps;
        _khrSurface.GetPhysicalDeviceSurfaceCapabilities(_physical, _surface, &caps);
        uint fcount = 0;
        _khrSurface.GetPhysicalDeviceSurfaceFormats(_physical, _surface, &fcount, null);
        var formats = new SurfaceFormatKHR[fcount];
        fixed (SurfaceFormatKHR* f = formats) _khrSurface.GetPhysicalDeviceSurfaceFormats(_physical, _surface, &fcount, f);
        var chosen = formats.FirstOrDefault(f => f.Format is Format.B8G8R8A8Unorm or Format.R8G8B8A8Unorm, formats[0]);
        _format = chosen.Format;
        _extent = caps.CurrentExtent.Width != uint.MaxValue ? caps.CurrentExtent : new Extent2D((uint)width, (uint)height);
        _usage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit;
        // Graphite expects render targets to be usable as input attachments.
        if (graphite) _usage |= ImageUsageFlags.InputAttachmentBit & caps.SupportedUsageFlags;
        var imageCount = caps.MaxImageCount == 0 ? caps.MinImageCount + 1 : Math.Min(caps.MinImageCount + 1, caps.MaxImageCount);
        var sci = new SwapchainCreateInfoKHR
        {
            SType = StructureType.SwapchainCreateInfoKhr, Surface = _surface, MinImageCount = imageCount,
            ImageFormat = _format, ImageColorSpace = chosen.ColorSpace, ImageExtent = _extent, ImageArrayLayers = 1,
            ImageUsage = _usage, ImageSharingMode = SharingMode.Exclusive, PreTransform = caps.CurrentTransform,
            CompositeAlpha = CompositeAlphaFlagsKHR.OpaqueBitKhr, PresentMode = PresentModeKHR.FifoKhr, Clipped = true,
            OldSwapchain = _swapchain,
        };
        Check(_khrSwapchain.CreateSwapchain(_device, &sci, null, out var swapchain), "vkCreateSwapchainKHR");
        if (_swapchain.Handle != 0) _khrSwapchain.DestroySwapchain(_device, _swapchain, null);
        _swapchain = swapchain;
        uint n = 0;
        _khrSwapchain.GetSwapchainImages(_device, _swapchain, &n, null);
        _images = new Image[n];
        fixed (Image* p = _images) _khrSwapchain.GetSwapchainImages(_device, _swapchain, &n, p);
        _recreate = false;
    }

    public void DrawFrame(int width, int height, Action<SkCanvas> draw)
    {
        if (_recreate) CreateSwapchain(width, height);
        uint index;
        var acquired = _khrSwapchain.AcquireNextImage(_device, _swapchain, ulong.MaxValue, default, _fence, &index);
        if (acquired is Result.ErrorOutOfDateKhr)
        {
            _recreate = true;
            return;
        }
        var fence = _fence;
        _vk.WaitForFences(_device, 1, &fence, true, ulong.MaxValue);
        _vk.ResetFences(_device, 1, &fence);

        var colorType = _format == Format.B8G8R8A8Unorm ? SkColorType.BGRA_8888 : SkColorType.RGBA_8888;
        var image = _images[index];
        if (_ganesh != null)
        {
            using var info = new GrVkImageInfo
            {
                Image = (nint)image.Handle, ImageTiling = 0, ImageLayout = ImageLayoutUndefined, Format = (uint)_format,
                ImageUsageFlags = (uint)_usage, SampleCount = 1, LevelCount = 1, CurrentQueueFamily = _queueIndex, SharingMode = 0,
            };
            using var target = GrBackendRenderTargets.MakeVk((int)_extent.Width, (int)_extent.Height, info);
            using var surface = SkSurfaces.WrapBackendRenderTarget(_ganesh, target, GrSurfaceOrigin.TopLeft, colorType, null, null)
                                ?? throw new InvalidOperationException("WrapBackendRenderTarget");
            draw(surface.Canvas);
            using var flush = new GrFlushInfo();
            _ganesh.Flush(surface, SkSurfaces.BackendSurfaceAccess.Present, flush);
            _ganesh.Submit(GrSyncCpu.Yes);
        }
        else
        {
            using var textureInfo = new VulkanTextureInfo(1, Mipmapped.No, 0, (uint)_format, 0, (uint)_usage, 0, 1, new VulkanYcbcrConversionInfo());
            using var texture = BackendTextures.MakeVulkan(new SkISize { Width = (int)_extent.Width, Height = (int)_extent.Height }, textureInfo,
                ImageLayoutUndefined, _queueIndex, (nint)image.Handle, new VulkanAlloc());
            using var surface = SkSurfaces.WrapBackendTexture(_recorder, texture, colorType, null, null)
                                ?? throw new InvalidOperationException("WrapBackendTexture");
            draw(surface.Canvas);
            using var recording = _recorder!.Snap() ?? throw new InvalidOperationException("snap");
            using var present = MutableTextureStates.MakeVulkan(ImageLayoutPresentSrc, _queueIndex);
            using var insert = new InsertRecordingInfo { Recording = recording, TargetSurface = surface, TargetTextureState = present };
            _graphite!.InsertRecording(insert);
            using var submit = new GraphiteSubmitInfo(SyncToCpu.Yes);
            _graphite.Submit(submit);
        }

        var swapchain = _swapchain;
        var presentInfo = new PresentInfoKHR { SType = StructureType.PresentInfoKhr, SwapchainCount = 1, PSwapchains = &swapchain, PImageIndices = &index };
        var r = _khrSwapchain.QueuePresent(_queue, &presentInfo);
        if (r is Result.ErrorOutOfDateKhr or Result.SuboptimalKhr) _recreate = true;
    }

    public void Dispose()
    {
        _vk.DeviceWaitIdle(_device);
        _recorder?.Dispose();
        _graphite?.Dispose();
        _ganesh?.Dispose();
        _backend?.Dispose();
        _vk.DestroyFence(_device, _fence, null);
        _khrSwapchain.DestroySwapchain(_device, _swapchain, null);
        _vk.DestroyDevice(_device, null);
        _khrSurface.DestroySurface(_instance, _surface, null);
        _vk.DestroyInstance(_instance, null);
    }
}
