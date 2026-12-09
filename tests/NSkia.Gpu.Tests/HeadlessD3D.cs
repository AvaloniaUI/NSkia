using System.Runtime.InteropServices;

namespace Avalonia.NSkia.Gpu.Tests;

/// <summary>A Direct3D 12 device and command queue on the WARP software adapter (Windows only).</summary>
public sealed unsafe partial class HeadlessD3D : IDisposable
{
    static readonly Guid IID_IDXGIFactory4 = new("1bc6ea02-ef36-464f-bf0c-21ca39e5168a");
    static readonly Guid IID_IDXGIAdapter1 = new("29038f61-3839-4626-91fd-086879011a05");
    static readonly Guid IID_ID3D12Device = new("189819f1-1db6-4b57-be54-1821339b85f7");
    static readonly Guid IID_ID3D12CommandQueue = new("0ec870a6-5d7e-4c22-8cfc-5baae07616ed");
    const int D3D_FEATURE_LEVEL_11_0 = 0xb000;

    [LibraryImport("dxgi.dll")]
    private static partial int CreateDXGIFactory1(in Guid iid, out nint factory);

    [LibraryImport("d3d12.dll")]
    private static partial int D3D12CreateDevice(nint adapter, int minimumFeatureLevel, in Guid iid, out nint device);

    public nint Adapter { get; }
    public nint Device { get; }
    public nint Queue { get; }

    HeadlessD3D(nint adapter, nint device, nint queue)
    {
        Adapter = adapter;
        Device = device;
        Queue = queue;
    }

    static nint Method(nint com, int index) => (*(nint**)com)[index];

    public static HeadlessD3D? TryCreate(out string reason)
    {
        if (!OperatingSystem.IsWindows())
        {
            reason = "Direct3D is tested on Windows";
            return null;
        }
        if (CreateDXGIFactory1(IID_IDXGIFactory4, out var factory) < 0)
        {
            reason = "CreateDXGIFactory1 failed";
            return null;
        }
        try
        {
            // IDXGIFactory4::EnumWarpAdapter is method 27.
            nint adapter;
            var iid = IID_IDXGIAdapter1;
            if (((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(factory, 27))(factory, &iid, &adapter) < 0)
            {
                reason = "EnumWarpAdapter failed";
                return null;
            }
            if (D3D12CreateDevice(adapter, D3D_FEATURE_LEVEL_11_0, IID_ID3D12Device, out var device) < 0)
            {
                Marshal.Release(adapter);
                reason = "D3D12CreateDevice failed";
                return null;
            }
            // ID3D12Device::CreateCommandQueue is method 8; the description is {Type = DIRECT, Priority, Flags, NodeMask}.
            var desc = stackalloc int[4];
            nint queue;
            var qiid = IID_ID3D12CommandQueue;
            if (((delegate* unmanaged[Stdcall]<nint, int*, Guid*, nint*, int>)Method(device, 8))(device, desc, &qiid, &queue) < 0)
            {
                Marshal.Release(device);
                Marshal.Release(adapter);
                reason = "CreateCommandQueue failed";
                return null;
            }
            reason = "";
            return new HeadlessD3D(adapter, device, queue);
        }
        finally
        {
            Marshal.Release(factory);
        }
    }

    public void Dispose()
    {
        Marshal.Release(Queue);
        Marshal.Release(Device);
        Marshal.Release(Adapter);
    }
}
