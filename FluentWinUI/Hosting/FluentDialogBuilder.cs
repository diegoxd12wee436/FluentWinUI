using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace FluentWinUI.Hosting;

/// <summary>Configures a native modal dialog using FluentWinUI styling methods.</summary>
public sealed class FluentDialogBuilder
{
    private readonly string _title;
    private object? _content;
    private (double Width, double Height)? _size;
    private double? _radius;
    private UiColor? _background;
    private UiColor? _foreground;
    private (UiColor Color, double Width)? _border;
    private string _closeText = "Cerrar";
    private string? _primaryText;
    private UiColor? _primaryBackground;
    private UiColor? _primaryForeground;

    internal FluentDialogBuilder(string title) => _title = title;

    /// <summary>Sets a plain-text message.</summary>
    public FluentDialogBuilder Text(string text) => Content(text);

    /// <summary>Applies a reusable style here. Later fluent calls can override its settings.</summary>
    public FluentDialogBuilder Style(Action<FluentDialogBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(this);
        return this;
    }

    /// <summary>Sets a text message or other native WinUI ContentDialog content.</summary>
    public FluentDialogBuilder Content(object? content)
    {
        if (content is FluentElement)
            throw new ArgumentException("Use a string or a WinUI element as dialog content.", nameof(content));
        _content = content;
        return this;
    }

    /// <summary>Sets the dialog panel size in DIPs, limited by the current window.</summary>
    public FluentDialogBuilder Size(double width, double height)
    {
        if (!double.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        _size = (width, height);
        return this;
    }

    public FluentDialogBuilder BorderRadius(double radius)
    {
        RequireNonNegative(radius, nameof(radius));
        _radius = radius;
        return this;
    }

    public FluentDialogBuilder Background(string color)
    {
        _background = UiColor.Parse(color);
        return this;
    }

    public FluentDialogBuilder TextColor(string color)
    {
        _foreground = UiColor.Parse(color);
        return this;
    }

    public FluentDialogBuilder Border(string color, double width = 1)
    {
        RequireNonNegative(width, nameof(width));
        _border = (UiColor.Parse(color), width);
        return this;
    }

    public FluentDialogBuilder CloseButton(string text)
    {
        _closeText = text;
        return this;
    }

    /// <summary>Sets the default action, with optional colors scoped to this dialog. Leave text empty to omit the action.</summary>
    public FluentDialogBuilder PrimaryButton(string? text, string? background = null, string? textColor = null)
    {
        _primaryText = string.IsNullOrWhiteSpace(text) ? null : text;
        _primaryBackground = background is null ? null : UiColor.Parse(background);
        _primaryForeground = textColor is null ? null : UiColor.Parse(textColor);
        return this;
    }

    public Task<ContentDialogResult> ShowAsync(FrameworkElement owner) => FluentDialog.ShowAsync(owner, Build);

    public Task<ContentDialogResult> ShowAsync(FluentWindow owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return owner.Content is FrameworkElement frameworkElement
            ? ShowAsync(frameworkElement)
            : throw new InvalidOperationException("The window needs a FrameworkElement as its content.");
    }

    private ContentDialog Build()
    {
        var dialog = new ContentDialog();
        dialog.Title = _title;
        dialog.Content = _content is string text
            ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }
            : _content;
        dialog.CloseButtonText = _closeText;
        dialog.PrimaryButtonText = _primaryText ?? "";
        dialog.DefaultButton = _primaryText is null ? ContentDialogButton.Close : ContentDialogButton.Primary;

        if (_radius is double radius)
            dialog.CornerRadius = new CornerRadius(radius);
        if (_background is UiColor background)
            dialog.Background = Brush(background);
        if (_foreground is UiColor foreground)
            dialog.Foreground = Brush(foreground);
        if (_border is { } border)
        {
            dialog.BorderBrush = Brush(border.Color);
            dialog.BorderThickness = new Thickness(border.Width);
        }
        if (_primaryText is not null)
        {
            if (_primaryBackground is UiColor primaryBackground)
                SetAccentBrushes(dialog, "AccentButtonBackground", primaryBackground);
            if (_primaryForeground is UiColor primaryForeground)
                SetAccentBrushes(dialog, "AccentButtonForeground", primaryForeground);
        }
        if (_size is { } size)
            SizePanelWhenOpened(dialog, size.Width, size.Height);
        return dialog;
    }

    private static void SetAccentBrushes(ContentDialog dialog, string key, UiColor color)
    {
        var brush = Brush(color);
        dialog.Resources[key] = brush;
        dialog.Resources[key + "PointerOver"] = brush;
        dialog.Resources[key + "Pressed"] = brush;
    }

    private static SolidColorBrush Brush(UiColor color) =>
        new(Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));

    private static void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name);
    }

    private static void SizePanelWhenOpened(ContentDialog dialog, double width, double height)
    {
        FrameworkElement? panel = null;
        XamlRoot? root = null;
        dialog.Opened += (_, _) =>
        {
            panel = FindPanel(dialog);
            if (panel is null)
                return;
            panel.MinWidth = 0;
            panel.MinHeight = 0;
            panel.MaxWidth = double.PositiveInfinity;
            panel.MaxHeight = double.PositiveInfinity;
            root = dialog.XamlRoot;
            if (root is not null)
                root.Changed += RootChanged;
            ResizePanel();
        };
        dialog.Closed += (_, _) =>
        {
            if (root is not null)
                root.Changed -= RootChanged;
            root = null;
            panel = null;
        };

        void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => ResizePanel();

        void ResizePanel()
        {
            const double margin = 32;
            var available = root?.Size;
            panel!.Width = available is { Width: > 0 } size ? Math.Min(width, Math.Max(1, size.Width - margin)) : width;
            panel.Height = available is { Height: > 0 } bounds ? Math.Min(height, Math.Max(1, bounds.Height - margin)) : height;
        }
    }

    private static FrameworkElement? FindPanel(DependencyObject parent)
    {
        if (parent is FrameworkElement { Name: "BackgroundElement" } panel)
            return panel;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            if (FindPanel(VisualTreeHelper.GetChild(parent, index)) is { } descendant)
                return descendant;
        }
        return null;
    }
}
