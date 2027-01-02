using FluentWinUI.Core;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private readonly UISettings _uiSettings = new();
    private ThemeSettings? _themeSettings;
    private FluentTheme _theme;
    private bool _observingSystemTheme;

    internal FluentTheme Theme
    {
        get => _theme;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_theme == value)
                return;

            _theme = value;
            ApplyTheme();
        }
    }

    private FluentThemeSet? _themeSet;
    internal FluentThemeSet? ThemeSet
    {
        get => _themeSet;
        set
        {
            if (ReferenceEquals(_themeSet, value)) return;
            _themeSet = value;
            ApplyTheme();
        }
    }

    private FluentPalette? _paletteOverride;
    internal FluentPalette? PaletteOverride
    {
        get => _paletteOverride;
        set
        {
            if (ReferenceEquals(_paletteOverride, value)) return;
            _paletteOverride = value;
            ApplyTheme();
        }
    }

    internal FluentPalette Palette => _scene.Palette;
    internal event EventHandler? PaletteChanged;

    private void ObserveSystemTheme(bool loaded)
    {
        if (loaded == _observingSystemTheme)
            return;

        _observingSystemTheme = loaded;
        if (loaded)
        {
            _uiSettings.ColorValuesChanged += OnSystemColorsChanged;
            if (XamlRoot?.ContentIslandEnvironment?.AppWindowId is { Value: not 0 } windowId)
            {
                _themeSettings = ThemeSettings.CreateForWindowId(windowId);
                _themeSettings.Changed += OnHighContrastChanged;
            }
        }
        else
        {
            _uiSettings.ColorValuesChanged -= OnSystemColorsChanged;
            if (_themeSettings is not null)
            {
                _themeSettings.Changed -= OnHighContrastChanged;
                _themeSettings = null;
            }
        }
    }

    private void OnSystemColorsChanged(UISettings sender, object args) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_observingSystemTheme && (_theme == FluentTheme.System || _themeSettings?.HighContrast == true))
                ApplyTheme();
        });

    private void OnHighContrastChanged(ThemeSettings sender, object args) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ReferenceEquals(_themeSettings, sender))
                ApplyTheme();
        });

    private void ApplyTheme()
    {
        bool dark = _theme == FluentTheme.Dark || (_theme == FluentTheme.System && IsSystemDark());
        var contrast = _themeSettings?.HighContrast == true
            ? FluentPalette.CreateHighContrast(SystemColor(UIElementType.Window), SystemColor(UIElementType.WindowText),
                SystemColor(UIElementType.Highlight), SystemColor(UIElementType.HighlightText), SystemColor(UIElementType.GrayText))
            : null;
        var palette = FluentThemeSet.ResolveEffective(dark, _themeSet, _paletteOverride, contrast);
        RequestedTheme = palette.IsDark ? ElementTheme.Dark : ElementTheme.Light;
        if (ReferenceEquals(_scene.Palette, palette))
            return;

        _scene.Palette = palette;
        if (_pageBackground is not null)
            _pageBackground.Palette = palette;
        foreach (var (node, editor) in _textBoxes)
            editor.ApplyColors(node.Style.ResolveColors(palette), palette.IsHighContrast);

        RequestFrame();
        PaletteChanged?.Invoke(this, EventArgs.Empty);
    }

    private UiColor SystemColor(UIElementType type)
    {
        var color = _uiSettings.UIElementColor(type);
        return new UiColor(color.R, color.G, color.B, color.A);
    }

    private bool IsSystemDark()
    {
        var foreground = _uiSettings.GetColorValue(UIColorType.Foreground);
        return 5 * foreground.G + 2 * foreground.R + foreground.B > 8 * 128;
    }
}
