using System.Runtime.InteropServices;
using WinRT;

namespace FluentWinUI.Hosting;

internal sealed partial class AngleGpuSurface
{
    private static readonly Guid PropertyValueStaticsId = new("629bdbc8-d932-4ff4-96b9-8d96c5c1e858");
    private static readonly Guid StringInspectableMapId = new("1b0d3570-0877-5ec2-8a2c-3b9539506aca");
    private const int CreateSizeSlot = 24; // IPropertyValueStatics
    private const int InsertSlot = 10; // IMap<HSTRING, IInspectable>

    private static void SetNativeSurfaceSize(nint propertySet, int width, int height)
    {
        // ANGLE reads an IPropertyValue of type Size. Keep the Windows Runtime box intact.
        nint className = MarshalString.FromManaged("Windows.Foundation.PropertyValue");
        nint key = 0;
        nint factory = 0;
        nint value = 0;
        nint map = 0;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(className, in PropertyValueStaticsId, out factory));
            var createSize = GetWinRtMethod<CreateSize>(factory, CreateSizeSlot);
            Marshal.ThrowExceptionForHR(createSize(factory, new NativeSize(width, height), out value));
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(propertySet, in StringInspectableMapId, out map));
            key = MarshalString.FromManaged("EGLRenderSurfaceSizeProperty");
            var insert = GetWinRtMethod<InsertProperty>(map, InsertSlot);
            Marshal.ThrowExceptionForHR(insert(map, key, value, out _));
        }
        finally
        {
            MarshalString.DisposeAbi(key);
            MarshalString.DisposeAbi(className);
            if (map != 0)
                Marshal.Release(map);
            if (value != 0)
                Marshal.Release(value);
            if (factory != 0)
                Marshal.Release(factory);
        }
    }

    private static T GetWinRtMethod<T>(nint instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * nint.Size));

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeSize(float Width, float Height);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int CreateSize(nint instance, NativeSize size, out nint value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int InsertProperty(nint instance, nint key, nint value, out byte replaced);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int RoGetActivationFactory(nint className, in Guid interfaceId, out nint factory);
}
