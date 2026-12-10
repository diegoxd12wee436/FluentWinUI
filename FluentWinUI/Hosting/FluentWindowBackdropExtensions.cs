using Microsoft.UI.Xaml;

namespace FluentWinUI.Hosting;

public static class FluentWindowBackdropExtensions
{
    /// <summary>Requests the native Windows backdrop for the window where the system supports acrylic.</summary>
    public static bool UseDesktopAcrylic(this Window window) => FluentEffect.AcrylicWindow(window);
}
