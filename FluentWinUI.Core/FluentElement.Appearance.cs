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

    /// <summary>Selects the shared button surface for a button, checkbox, radio option or dropdown.</summary>
    /// <remarks>Local style settings override the variant.</remarks>
    public FluentElement UseButtonTheme(FluentButtonVariant variant = FluentButtonVariant.Standard)
    {
        if (!Enum.IsDefined(variant))
            throw new ArgumentOutOfRangeException(nameof(variant));
        _buttonVariant = variant;
        return AsButton();
    }

    private static ThemeColor RequireThemeColor(ThemeColor color) => Enum.IsDefined(color)
        ? color : throw new ArgumentOutOfRangeException(nameof(color));

    public FluentElement Animate(AnimationCurve curve, int durationMs = Motion.Normal)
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
        bool themedForeground = _isCard || _buttonVariant is not null || defaultFill || (_isButton && _backgroundToken is not null);
        (ThemeColor? fill, ThemeColor text, ThemeColor hover, ThemeColor pressed) = _buttonVariant switch
        {
            FluentButtonVariant.Accent => (ThemeColor.AccentButton, ThemeColor.OnAccent,
                ThemeColor.AccentButtonHover, ThemeColor.AccentButtonPressed),
            FluentButtonVariant.Danger => (ThemeColor.DangerButton, ThemeColor.OnDanger,
                ThemeColor.DangerButtonHover, ThemeColor.DangerButtonPressed),
            FluentButtonVariant.Subtle or FluentButtonVariant.Outline => ((ThemeColor?)null, ThemeColor.Text,
                ThemeColor.ButtonHover, ThemeColor.ButtonPressed),
            _ => (ThemeColor.Button, ThemeColor.Text, ThemeColor.ButtonHover, ThemeColor.ButtonPressed)
        };
        bool outline = _buttonVariant == FluentButtonVariant.Outline && _border is null;
        return new ElementStyle(
            _background ?? default,
            _foreground ?? (_isButton ? new UiColor(255, 255, 255) : new UiColor(27, 30, 35)),
            _hover,
            _radius ?? (_isButton ? Radius.Control : 0))
        {
            CornerRadii = _cornerRadii,
            HoverScale = _hoverScale,
            HasCustomForeground = _foreground is not null || _foregroundToken is not null || _paintForeground is not null,
            BackgroundToken = _backgroundToken ?? (defaultFill ? fill : null),
            ForegroundToken = _foregroundToken ?? (themedForeground && _foreground is null && _paintForeground is null
                ? text : null),
            HoverToken = _hoverToken ?? (defaultFill && _hover is null ? hover : null),
            PressedToken = _pressedToken ?? (defaultFill && _hover is null && _hoverToken is null
                ? pressed : null),
            BorderToken = outline ? ThemeColor.Border : _borderToken,
            ThemedFocus = _isButton,
            Typography = _typography,
            TextAlignment = _textAlignment,
            Gradient = _gradient,
            GradientFill = _gradientFill,
            Border = _border ?? (outline ? new ElementBorder(default, 1) : default),
            Shadow = _shadow,
            ShadowLayers = _shadowLayers?.ToArray(),
            Backdrop = _backdrop,
            HoverElevation = _hoverElevation,
            Image = _image,
            Icon = _icon
        };
    }
}
