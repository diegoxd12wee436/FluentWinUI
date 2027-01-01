namespace FluentWinUI.Core;

public partial class FluentElement
{
    private bool _compactDefaults;
    private bool _compactCardBackground;
    private bool _intrinsicText;
    private bool _themedGlass;

    internal FluentElement WithCompactDefaults(bool card = false)
    {
        _compactDefaults = true;
        _compactCardBackground = card;
        return this;
    }

    internal FluentElement WithCompactText(double? size, TextWeight? weight,
        ColorRef? color, double? height, bool wrap)
    {
        _compactDefaults = true;
        _intrinsicText = true;
        if (size is { } points) Font(points, weight);
        else if (weight is { } value) FontWeight(value);
        SetCompactForeground(color ?? new ColorRef(ThemeColor.Text));
        if (height is { } fixedHeight) Height(fixedHeight);
        if (wrap) Wrap();
        return this;
    }

    internal FluentElement SetCompactForeground(ColorRef color)
    {
        if (color.Token is { } token) return TextColor(token);
        _foreground = color.Literal;
        _foregroundToken = null;
        _paintForeground = null;
        return this;
    }

    internal FluentElement SetCompactBackground(ColorRef color)
    {
        if (color.Token is { } token) return Background(token);
        _compactCardBackground = false;
        _background = color.Literal;
        _backgroundToken = null;
        _gradient = null;
        _gradientFill = null;
        _paintBackground = null;
        return this;
    }

    private void ClearImplicitCompactCardFill()
    {
        if (!_compactCardBackground) return;
        _compactCardBackground = false;
        if (_backgroundToken == ThemeColor.SurfaceRaised)
        {
            _background = null;
            _backgroundToken = null;
        }
    }
}

/// <summary>Compact modifiers that also preserve concrete control types.</summary>
public static class FluentCompactExtensions
{
    /// <summary>Aligns an element on both axes. Center() is the shorthand for two centered axes.</summary>
    public static T Align<T>(this T element, Align horizontal, Align vertical) where T : FluentElement
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!Enum.IsDefined(horizontal)) throw new ArgumentOutOfRangeException(nameof(horizontal));
        if (!Enum.IsDefined(vertical)) throw new ArgumentOutOfRangeException(nameof(vertical));
        element.HAlign(horizontal).VAlign(vertical);
        return element;
    }

    public static T Pad<T>(this T element, double all) where T : FluentElement
    {
        ArgumentNullException.ThrowIfNull(element);
        element.Padding(all);
        return element;
    }

    public static T Pad<T>(this T element, double horizontal, double vertical) where T : FluentElement
    {
        ArgumentNullException.ThrowIfNull(element);
        element.Padding(horizontal, vertical);
        return element;
    }

    public static T Pad<T>(this T element, double left, double top, double right, double bottom) where T : FluentElement
    {
        ArgumentNullException.ThrowIfNull(element);
        element.Padding(left, top, right, bottom);
        return element;
    }

    public static T Pad<T>(this T element, double? left = null, double? top = null,
        double? right = null, double? bottom = null) where T : FluentElement
    {
        ArgumentNullException.ThrowIfNull(element);
        element.Padding(left, top, right, bottom);
        return element;
    }
}
