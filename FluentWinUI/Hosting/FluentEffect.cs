using FluentWinUI.Core;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

public static class FluentEffect
{
    public static bool AcrylicWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!DesktopAcrylicController.IsSupported())
            return false;

        window.SystemBackdrop = new DesktopAcrylicBackdrop();
        return true;
    }

    public static void AcrylicPage(FluentPage page, FluentElement background, double blurAmount = 16,
        string tint = "#66232A36") =>
        SetPageBackground(page, background, blurAmount, UiColor.Parse(tint));

    public static void BlurPage(FluentPage page, FluentElement background, double blurAmount = 8) =>
        SetPageBackground(page, background, blurAmount, default);

    private static void SetPageBackground(FluentPage page, FluentElement background, double amount, UiColor tint)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(background);
        if (!double.IsFinite(amount) || amount < 0 || amount > float.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(amount));
        page.SetBackground(background, new BackdropMaterial((float)amount, tint));
    }
}
