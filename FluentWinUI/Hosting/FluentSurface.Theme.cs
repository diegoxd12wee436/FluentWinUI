using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private readonly UISettings _uiSettings = new();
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
            ObserveSystemTheme(IsLoaded);
            ApplyTheme();
        }
    }

    internal FluentPalette Palette => _scene.Palette;
    internal event EventHandler? PaletteChanged;

    private void ObserveSystemTheme(bool loaded)
    {
        bool observe = loaded && _theme == FluentTheme.System;
        if (observe == _observingSystemTheme)
            return;

        _observingSystemTheme = observe;
        if (observe)
            _uiSettings.ColorValuesChanged += OnSystemColorsChanged;
        else
            _uiSettings.ColorValuesChanged -= OnSystemColorsChanged;
    }

    private void OnSystemColorsChanged(UISettings sender, object args) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_observingSystemTheme)
                ApplyTheme();
        });

    private void ApplyTheme()
    {
        bool dark = _theme == FluentTheme.Dark || (_theme == FluentTheme.System && IsSystemDark());
        var palette = dark ? FluentPalette.Dark : FluentPalette.Light;
        RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
        if (ReferenceEquals(_scene.Palette, palette))
            return;

        _scene.Palette = palette;
        if (_pageBackground is not null)
            _pageBackground.Palette = palette;
        foreach (var (node, editor) in _textBoxes)
            editor.ApplyColors(node.Style.ResolveColors(palette));

        RequestFrame();
        PaletteChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool IsSystemDark()
    {
        var foreground = _uiSettings.GetColorValue(UIColorType.Foreground);
        return 5 * foreground.G + 2 * foreground.R + foreground.B > 8 * 128;
    }
}
