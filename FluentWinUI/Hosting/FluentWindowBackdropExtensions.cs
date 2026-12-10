using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

public static class FluentWindowBackdropExtensions
{
    /// <summary>Requests the native Windows backdrop for the window where the system supports acrylic.</summary>
    public static bool UseDesktopAcrylic(this Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!DesktopAcrylicController.IsSupported())
            return false;

        window.SystemBackdrop = new DesktopAcrylicBackdrop();
        return true;
    }
}
