using System.Runtime.InteropServices;
using Avalonia.NSkia.Gpu.Vulkan;
using Silk.NET.Core;
using Silk.NET.Vulkan;

namespace Avalonia.NSkia.Gpu.Tests;

/// <summary>A Vulkan device without a window (lavapipe under test-headless.sh), created with Silk.NET.Vulkan.</summary>
public sealed unsafe class HeadlessVulkan : IDisposable
{
    readonly Vk _vk;
    readonly Instance _instance;
    readonly Device _device;
    readonly nint _library;

    public VulkanBackendContext BackendContext { get; }

    /// <summary><c>vkGetInstanceProcAddr</c> and <c>vkGetDeviceProcAddr</c>.</summary>
    public (nint Instance, nint Device) ProcAddr { get; private init; }

    HeadlessVulkan(Vk vk, Instance instance, Device device, nint library, VulkanBackendContext backend)
    {
        _vk = vk;
        _instance = instance;
        _device = device;
        _library = library;
        BackendContext = backend;
    }

    public static HeadlessVulkan? TryCreate(out string reason)
    {
        try
        {
            var vk = Vk.GetApi();
            var appName = (byte*)Marshal.StringToHGlobalAnsi("NSkia.Gpu.Tests");
            var app = new ApplicationInfo { SType = StructureType.ApplicationInfo, PApplicationName = appName, ApiVersion = Vk.Version13 };
            var ici = new InstanceCreateInfo { SType = StructureType.InstanceCreateInfo, PApplicationInfo = &app };
            Instance instance;
            if (vk.CreateInstance(&ici, null, &instance) != Result.Success) { reason = "vkCreateInstance failed"; return null; }

            uint count = 0;
            vk.EnumeratePhysicalDevices(instance, &count, null);
            if (count == 0) { reason = "no Vulkan physical device"; return null; }
            var devices = stackalloc PhysicalDevice[(int)count];
            vk.EnumeratePhysicalDevices(instance, &count, devices);
            var physical = devices[0];

            uint qcount = 0;
            vk.GetPhysicalDeviceQueueFamilyProperties(physical, &qcount, null);
            var families = stackalloc QueueFamilyProperties[(int)qcount];
            vk.GetPhysicalDeviceQueueFamilyProperties(physical, &qcount, families);
            var queueIndex = uint.MaxValue;
            for (uint i = 0; i < qcount; i++)
                if ((families[i].QueueFlags & QueueFlags.GraphicsBit) != 0) { queueIndex = i; break; }
            if (queueIndex == uint.MaxValue) { reason = "no graphics queue"; return null; }

            PhysicalDeviceFeatures features;
            vk.GetPhysicalDeviceFeatures(physical, &features);
            var priority = 1f;
            var qci = new DeviceQueueCreateInfo { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = queueIndex, QueueCount = 1, PQueuePriorities = &priority };
            var dci = new DeviceCreateInfo { SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1, PQueueCreateInfos = &qci, PEnabledFeatures = &features };
            Device device;
            if (vk.CreateDevice(physical, &dci, null, &device) != Result.Success) { reason = "vkCreateDevice failed"; return null; }
            Queue queue;
            vk.GetDeviceQueue(device, queueIndex, 0, &queue);

            var library = NativeLibrary.Load("libvulkan.so.1");
            var getInstanceProcAddr = NativeLibrary.GetExport(library, "vkGetInstanceProcAddr");
            var getDeviceProcAddr = NativeLibrary.GetExport(library, "vkGetDeviceProcAddr");
            var backend = VulkanBackendContext.Create(instance.Handle, physical.Handle, device.Handle, queue.Handle, queueIndex,
                getInstanceProcAddr, getDeviceProcAddr, Vk.Version13);
            // Skia uses only the features the device was created with; the copy lives as long as the process.
            var enabled = (PhysicalDeviceFeatures*)System.Runtime.InteropServices.NativeMemory.Alloc((nuint)sizeof(PhysicalDeviceFeatures));
            *enabled = features;
            backend.DeviceFeatures = (nint)enabled;
            reason = "";
            return new HeadlessVulkan(vk, instance, device, library, backend) { ProcAddr = (getInstanceProcAddr, getDeviceProcAddr) };
        }
        catch (Exception e) when (e is DllNotFoundException or FileNotFoundException)
        {
            reason = e.Message;
            return null;
        }
    }

    public void Dispose()
    {
        _vk.DeviceWaitIdle(_device);
        BackendContext.Dispose();
        _vk.DestroyDevice(_device, null);
        _vk.DestroyInstance(_instance, null);
        NativeLibrary.Free(_library);
    }
}
