using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI;

internal static class LauncherLayout
{
    // The previous 570 and 850 DIP window thresholds included 156 DIPs of scene padding and navigation.
    private const double StatusMinimumWidth = 414;
    private const double ProfileMinimumWidth = 694;

    internal static FluentElement Create(FluentElement navigation, FluentElement brand, FluentElement status,
        FluentElement feature, FluentElement profile, FluentElement journal, FluentElement sessionNote) =>
        Panel("launcher-viewport").Scroll().AutomationName("Contenido de Cantera")
            .Child(Panel("launcher").MaxWidth(1100).HAlign(Align.Center)
                .Grid("70, *", gap: 14).Padding(Space.M)
                .Bg(ThemeColor.Surface).Border(ThemeColor.Border).Round(20)
                .Child(navigation, VStack("main",
                    Panel("header").Grid("*, Auto", gap: 0).Child(
                        brand,
                        status.Width(187).Margin(left: Space.M).ShowAtWidth(w => w >= StatusMinimumWidth)),
                    Panel("featured").Grid("*, Auto", gap: 0)
                        .AtWidth(w => w < ProfileMinimumWidth, layout => layout.VStack())
                        .Child(feature, profile.Margin(left: 13).ShowAtWidth(w => w >= ProfileMinimumWidth)),
                    journal,
                    sessionNote).Gap(13)));
}
