using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Controls;
using WinRT;
namespace FluentWinUI.Hosting;
internal static class SwapChainPanelRelease
{
    // Microsoft.UI.Xaml.Media.DXInterop.h, Windows App SDK (not Windows.UI.Xaml's IID).
    private static readonly Guid PanelNative = new("63aad0b8-7c24-40ff-85a8-640d944cc325");
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetSwapChain(nint self, nint swapChain);

    // At terminal panel detach only, after ANGLE stopped producing and released its surface/context.
    // GPU work already submitted retains its own native references; never wait for GPU on the UI thread.
    internal static bool TryDetach(SwapChainPanel panel)
    {
        if (!panel.DispatcherQueue.HasThreadAccess) return false;
        nint wrapper = 0, native = 0;
        try
        {
            wrapper = MarshalInspectable<SwapChainPanel>.FromManaged(panel);
            int hr = Marshal.QueryInterface(wrapper, in PanelNative, out native);
            if (hr < 0 || native == 0) return false;
            nint vt = Marshal.ReadIntPtr(native);
            var set = Marshal.GetDelegateForFunctionPointer<SetSwapChain>(Marshal.ReadIntPtr(vt, 3 * nint.Size));
            return set(native, 0) >= 0;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or ObjectDisposedException)
        {
            // A lost device/window may have already torn down its panel. Original cleanup still runs.
            return false;
        }
        finally
        {
            if (native != 0) Marshal.Release(native);
            if (wrapper != 0) MarshalInspectable<SwapChainPanel>.DisposeAbi(wrapper);
        }
    }
}
