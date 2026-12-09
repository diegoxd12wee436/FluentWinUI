namespace FluentWinUI.Core;

public sealed partial class FluentElement
{
    private UiColor? _background;
    private UiColor? _foreground;
    private UiColor? _hover;
    private float? _radius;

    public FluentElement Background(string color)
    {
        _background = UiColor.Parse(color);
        return this;
    }

    public FluentElement TextColor(string color)
    {
        _foreground = UiColor.Parse(color);
        return this;
    }

    public FluentElement BorderRadius(float radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        if (!float.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));

        _radius = radius;
        return this;
    }

    public FluentElement Hover(string bg)
    {
        _hover = UiColor.Parse(bg);
        return this;
    }

    private ElementStyle ResolveStyle()
    {
        return new ElementStyle(
            _background ?? (_isButton ? new UiColor(0, 81, 194) : default),
            _foreground ?? (_isButton ? new UiColor(255, 255, 255) : new UiColor(27, 30, 35)),
            _hover ?? (_isButton && _background is null ? new UiColor(0, 63, 156) : null),
            _radius ?? (_isButton ? 8 : 0));
    }
}
