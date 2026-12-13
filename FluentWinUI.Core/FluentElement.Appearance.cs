namespace FluentWinUI.Core;

public partial class FluentElement
{
    private UiColor? _background;
    private UiColor? _foreground;
    private UiColor? _hover;
    private Func<UiColor>? _paintBackground;
    private Func<UiColor>? _paintForeground;
    private ThemeColor? _backgroundToken;
    private ThemeColor? _foregroundToken;
    private ThemeColor? _hoverToken;
    private ThemeColor? _pressedToken;
    private FluentButtonVariant? _buttonVariant;
    private float? _radius;
    private ElementCornerRadii? _cornerRadii;
    private float _hoverScale = 1;
    private (AnimationCurve Curve, TimeSpan Duration) _transition;

    public FluentElement Background(string color)
    {
        _background = UiColor.Parse(color);
        _backgroundToken = null;
        _gradient = null;
        _gradientFill = null;
        _paintBackground = null;
        return this;
    }

    public FluentElement Background(ThemeColor color)
    {
        _backgroundToken = RequireThemeColor(color);
        _background = null;
        _gradient = null;
        _gradientFill = null;
        _paintBackground = null;
        return this;
    }

    /// <summary>Reads the solid background color when the element is drawn.</summary>
    public FluentElement Background(Func<UiColor> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        _paintBackground = color;
        _background = null;
        _backgroundToken = null;
        _gradient = null;
        _gradientFill = null;
        return this;
    }

    public FluentElement TextColor(string color)
    {
        _foreground = UiColor.Parse(color);
        _foregroundToken = null;
        _paintForeground = null;
        return this;
    }

    public FluentElement TextColor(ThemeColor color)
    {
        _foregroundToken = RequireThemeColor(color);
        _foreground = null;
        _paintForeground = null;
        return this;
    }

    /// <summary>Reads the text color when the element is drawn.</summary>
    public FluentElement TextColor(Func<UiColor> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        _paintForeground = color;
        _foreground = null;
        _foregroundToken = null;
        return this;
    }

    public FluentElement BorderRadius(double radius)
    {
        _radius = FluentNumber.NonNegative(radius, nameof(radius));
        _cornerRadii = null;
        return this;
    }

    /// <summary>Sets four corner radii in DIPs, clockwise from the top left.</summary>
    public FluentElement BorderRadius(double topLeft, double topRight, double bottomRight, double bottomLeft)
    {
        _cornerRadii = new(FluentNumber.NonNegative(topLeft, nameof(topLeft)),
            FluentNumber.NonNegative(topRight, nameof(topRight)),
            FluentNumber.NonNegative(bottomRight, nameof(bottomRight)),
            FluentNumber.NonNegative(bottomLeft, nameof(bottomLeft)));
        _radius = null;
        return this;
    }

    public FluentElement Hover(string? bg = null, double? scale = null)
    {
        var hoverScale = scale is double factor ? FluentNumber.Positive(factor, nameof(scale)) : _hoverScale;
        if (bg is not null)
        {
            _hover = UiColor.Parse(bg);
            _hoverToken = null;
        }
        _hoverScale = hoverScale;
        return this;
    }

    public FluentElement Hover(ThemeColor color, double? scale = null)
    {
        var token = RequireThemeColor(color);
        Hover(scale: scale);
        _hoverToken = token;
        _hover = null;
        return this;
    }

    public FluentElement PressedColor(ThemeColor color)
    {
        _pressedToken = RequireThemeColor(color);
        return this;
    }

    /// <summary>Opts a button into the palette. Local color settings override the variant.</summary>
    public FluentElement UseButtonTheme(FluentButtonVariant variant = FluentButtonVariant.Standard)
    {
        if (!Enum.IsDefined(variant))
            throw new ArgumentOutOfRangeException(nameof(variant));
        _buttonVariant = variant;
        return AsButton();
    }

    private static ThemeColor RequireThemeColor(ThemeColor color) => Enum.IsDefined(color)
        ? color : throw new ArgumentOutOfRangeException(nameof(color));

    public FluentElement Animate(AnimationCurve curve, int durationMs = 160)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(durationMs);
        _transition = (curve, TimeSpan.FromMilliseconds(durationMs));
        return this;
    }

    private ElementStyle ResolveStyle()
    {
        bool plainButton = _isButton && !_backdrop.HasBlur && _backdrop.Tint.Alpha == 0;
        bool defaultFill = plainButton && _gradient is null && _gradientFill is null && _background is null &&
            _backgroundToken is null && _paintBackground is null;
        bool themed = _buttonVariant is not null;
        bool accent = _buttonVariant == FluentButtonVariant.Accent;
        return new ElementStyle(
            _background ?? (plainButton ? new UiColor(0, 81, 194) : default),
            _foreground ?? (_isButton ? new UiColor(255, 255, 255) : new UiColor(27, 30, 35)),
            _hover ?? (!themed && defaultFill ? new UiColor(0, 63, 156) : null),
            _radius ?? (_isButton ? 8 : 0))
        {
            CornerRadii = _cornerRadii,
            HoverScale = _hoverScale,
            HasCustomForeground = _foreground is not null || _foregroundToken is not null || _paintForeground is not null,
            BackgroundToken = _backgroundToken ?? (themed && defaultFill
                ? accent ? ThemeColor.AccentButton : ThemeColor.Button : null),
            ForegroundToken = _foregroundToken ?? (themed && _foreground is null && _paintForeground is null
                ? accent ? ThemeColor.OnAccent : ThemeColor.Text : null),
            HoverToken = _hoverToken ?? (themed && defaultFill && _hover is null
                ? accent ? ThemeColor.AccentButtonHover : ThemeColor.ButtonHover : null),
            PressedToken = _pressedToken ?? (themed && defaultFill && _hover is null && _hoverToken is null
                ? accent ? ThemeColor.AccentButtonPressed : ThemeColor.ButtonPressed : null),
            BorderToken = _borderToken,
            ThemedFocus = themed,
            Typography = _typography,
            TextAlignment = _textAlignment,
            Gradient = _gradient,
            GradientFill = _gradientFill,
            Border = _border,
            Shadow = _shadow,
            ShadowLayers = _shadowLayers?.ToArray(),
            Backdrop = _backdrop,
            HoverElevation = _hoverElevation,
            Image = _image,
            Icon = _icon
        };
    }
}
