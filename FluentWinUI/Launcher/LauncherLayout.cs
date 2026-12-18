using FluentWinUI.Core;

namespace FluentWinUI;

internal static class LauncherLayout
{
    // The previous 570 and 850 DIP window thresholds included 156 DIPs of scene padding and navigation.
    private const double StatusMinimumWidth = 414;
    private const double ProfileMinimumWidth = 694;

    internal static FluentElement Create(FluentElement navigation, FluentElement brand, FluentElement status,
        FluentElement feature, FluentElement profile, FluentElement journal, FluentElement sessionNote) =>
        FluentElement.Panel("launcher-viewport").Scroll(ScrollAxis.Vertical)
            .AutomationName("Contenido de Cantera")
            .Child(Content(navigation, brand, status, feature, profile, journal, sessionNote));

    private static FluentElement Content(FluentElement navigation, FluentElement brand, FluentElement status,
        FluentElement feature, FluentElement profile, FluentElement journal, FluentElement sessionNote) =>
        FluentElement.Panel("launcher").MaxWidth(1100).HAlign(Align.Center).Grid("70, *", gap: 14).Padding(Space.M)
            .Background(ThemeColor.Surface).Border(ThemeColor.Border).BorderRadius(20)
            .Child(
                navigation,
                FluentElement.Panel("main").VStack(13).Child(
                    FluentElement.Panel("header").Grid("*, Auto", gap: 0).Child(
                        brand, status.Width(187).Margin(Space.M, 0, 0, 0).VisibleWhen(width => width >= StatusMinimumWidth)),
                    FluentElement.Panel("featured").Grid("*, Auto", gap: 0)
                        .When(width => width < ProfileMinimumWidth, layout => layout.VStack())
                        .Child(feature, profile.Margin(13, 0, 0, 0).VisibleWhen(width => width >= ProfileMinimumWidth)),
                    journal,
                    sessionNote));
}
