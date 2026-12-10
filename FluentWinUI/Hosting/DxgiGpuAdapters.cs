using System.Runtime.InteropServices;

namespace FluentWinUI.Hosting;

internal readonly record struct DxgiGpuAdapter(int LuidHigh, uint LuidLow, string Name, bool? IsIntegrated);

internal static class DxgiGpuAdapters
{
    private const int CoreFactoryGetAdapterByLuid = 4;
    private const int CoreAdapterGetProperty = 6;
    private const int DxgiFactory6EnumAdapterByGpuPreference = 29;
    private const int DxgiDeviceGetAdapter = 7;
    private const int DxgiAdapter1GetDesc1 = 10;
    private const uint HighPerformance = 2;
    private const uint SoftwareAdapterFlag = 2;

    private static readonly Guid CoreFactoryId = new("78ee5945-c36e-4b13-a669-005dd11c0f06");
    private static readonly Guid CoreAdapterId = new("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e");
    private static readonly Guid Factory6Id = new("c1b6694f-ff09-44a9-b03c-77900a0a1d17");
    private static readonly Guid Adapter1Id = new("29038f61-3839-4626-91fd-086879011a05");
    private static readonly Guid DeviceId = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

    internal static bool TryGetDeviceAdapterLuid(nint d3dDevice, out int high, out uint low)
    {
        high = 0;
        low = 0;
        if (d3dDevice == 0 || Marshal.QueryInterface(d3dDevice, in DeviceId, out nint device) < 0)
            return false;

        try
        {
            if (Method<GetDeviceAdapter>(device, DxgiDeviceGetAdapter)(device, out nint adapter) < 0)
                return false;
            try
            {
                if (Marshal.QueryInterface(adapter, in Adapter1Id, out nint adapter1) < 0)
                    return false;
                try
                {
                    if (Method<GetAdapterDescription>(adapter1, DxgiAdapter1GetDesc1)(adapter1, out var desc) < 0)
                        return false;

                    high = desc.Luid.High;
                    low = desc.Luid.Low;
                    return true;
                }
                finally { Marshal.Release(adapter1); }
            }
            finally { Marshal.Release(adapter); }
        }
        finally { Marshal.Release(device); }
    }

    private static nint TryCreateDxCoreFactory()
    {
        try
        {
            return DXCoreCreateAdapterFactory(in CoreFactoryId, out nint factory) >= 0 ? factory : 0;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return 0;
        }
    }

    private static bool? GetIsIntegrated(nint factory, in Luid luid)
    {
        if (factory == 0 || Method<GetCoreAdapterByLuid>(factory, CoreFactoryGetAdapterByLuid)(
            factory, in luid, in CoreAdapterId, out nint adapter) < 0)
            return null;

        try
        {
            return Method<ReadByteProperty>(adapter, CoreAdapterGetProperty)(
                adapter, CoreProperty.IsIntegrated, 1, out byte value) >= 0 ? value != 0 : null;
        }
        finally { Marshal.Release(adapter); }
    }

    internal static IReadOnlyList<DxgiGpuAdapter> Enumerate()
    {
        if (CreateDXGIFactory1(in Factory6Id, out nint factory) < 0)
            return [];
        nint coreFactory = TryCreateDxCoreFactory();
        try
        {
            var enumerate = Method<EnumGpu>(factory, DxgiFactory6EnumAdapterByGpuPreference);
            var adapters = new List<DxgiGpuAdapter>();
            for (uint index = 0; enumerate(factory, index, HighPerformance, in Adapter1Id, out nint adapter) >= 0; index++)
            {
                try
                {
                    if (Method<GetAdapterDescription>(adapter, DxgiAdapter1GetDesc1)(adapter, out var desc) >= 0 &&
                        (desc.Flags & SoftwareAdapterFlag) == 0)
                        adapters.Add(new(desc.Luid.High, desc.Luid.Low, desc.Description, GetIsIntegrated(coreFactory, desc.Luid)));
                }
                finally { Marshal.Release(adapter); }
            }
            // Keep DXGI's performance order except when DXCore can confirm a dedicated adapter.
            return adapters.OrderByDescending(adapter => adapter.IsIntegrated == false).ToArray();
        }
        finally
        {
            if (coreFactory != 0)
                Marshal.Release(coreFactory);
            Marshal.Release(factory);
        }
    }

    private static T Method<T>(nint instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * nint.Size));

    private enum CoreProperty : uint
    {
        IsIntegrated = 12
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Luid
    {
        internal readonly uint Low;
        internal readonly int High;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private readonly struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        internal readonly string Description;
        private readonly uint _vendorId;
        private readonly uint _deviceId;
        private readonly uint _subSystemId;
        private readonly uint _revision;
        private readonly nuint _dedicatedVideoMemory;
        private readonly nuint _dedicatedSystemMemory;
        private readonly nuint _sharedSystemMemory;
        internal readonly Luid Luid;
        internal readonly uint Flags;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("dxcore.dll", ExactSpelling = true)]
    private static extern int DXCoreCreateAdapterFactory(in Guid iid, out nint factory);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid iid, out nint factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetCoreAdapterByLuid(nint instance, in Luid luid, in Guid iid, out nint adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int ReadByteProperty(nint instance, CoreProperty property, nuint size, out byte value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumGpu(nint instance, uint index, uint preference, in Guid iid, out nint adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDeviceAdapter(nint instance, out nint adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetAdapterDescription(nint instance, out AdapterDescription description);
}
