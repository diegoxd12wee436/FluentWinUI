namespace FluentWinUI.Core;

public sealed partial class FluentElement
{
    private UiColor? _background;
    private UiColor? _foreground;
    private UiColor? _hover;
    private float? _radius;
    private float _hoverScale = 1;
    private (AnimationCurve Curve, TimeSpan Duration) _transition;

    public FluentElement Background(string color)
    {
        _background = UiColor.Parse(color);
        _gradient = null;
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

    public FluentElement Hover(string? bg = null, float? scale = null)
    {
        if (bg is not null)
            _hover = UiColor.Parse(bg);
        if (scale is float factor)
        {
            if (!float.IsFinite(factor) || factor <= 0)
                throw new ArgumentOutOfRangeException(nameof(scale));

            _hoverScale = factor;
        }

        return this;
    }

    public FluentElement Animate(AnimationCurve curve, int durationMs = 160)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(durationMs);
        _transition = (curve, TimeSpan.FromMilliseconds(durationMs));
        return this;
    }

    private ElementStyle ResolveStyle()
    {
        return new ElementStyle(
            _background ?? (_isButton && !_backdrop.HasBlur && _backdrop.Tint.Alpha == 0
                ? new UiColor(0, 81, 194) : default),
            _foreground ?? (_isButton ? new UiColor(255, 255, 255) : new UiColor(27, 30, 35)),
            _hover ?? (_isButton && _background is null && _gradient is null &&
                !_backdrop.HasBlur && _backdrop.Tint.Alpha == 0 ? new UiColor(0, 63, 156) : null),
            _radius ?? (_isButton ? 8 : 0))
        {
            HoverScale = _hoverScale,
            Typography = _typography,
            TextAlignment = _textAlignment,
            Gradient = _gradient,
            Border = _border,
            Shadow = _shadow,
            Backdrop = _backdrop,
            HoverElevation = _hoverElevation,
            Image = _image
        };
    }
}
