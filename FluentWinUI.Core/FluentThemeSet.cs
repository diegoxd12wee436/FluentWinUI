namespace FluentWinUI.Core;

/// <summary>A reusable pair of palettes. Hosts select the effective mode without rebuilding the element tree.</summary>
public sealed class FluentThemeSet
{
    public FluentThemeSet(FluentPalette light, FluentPalette dark)
    {
        ArgumentNullException.ThrowIfNull(light);
        ArgumentNullException.ThrowIfNull(dark);
        if (light.IsDark || light.IsHighContrast) throw new ArgumentException("Use a normal light palette.", nameof(light));
        if (!dark.IsDark || dark.IsHighContrast) throw new ArgumentException("Use a normal dark palette.", nameof(dark));
        Light = light;
        Dark = dark;
    }

    public FluentPalette Light { get; }
    public FluentPalette Dark { get; }

    public FluentPalette Resolve(bool isDark) => isDark ? Dark : Light;

    // Shared selection rule for hosts; native system contrast is already computed
    // on the UI thread. Keeping this pure lets portable tests exercise precedence.
    internal static FluentPalette ResolveEffective(bool dark, FluentThemeSet? themes,
        FluentPalette? fixedPalette, FluentPalette? systemContrast) =>
        systemContrast ?? fixedPalette ?? themes?.Resolve(dark) ?? (dark ? FluentPalette.Dark : FluentPalette.Light);
}
