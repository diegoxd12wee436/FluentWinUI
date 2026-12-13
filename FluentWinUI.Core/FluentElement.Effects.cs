namespace FluentWinUI.Core;

public partial class FluentElement
{
    private LinearGradient? _gradient;
    private ElementBorder _border;
    private ThemeColor? _borderToken;
    private ElementShadow _shadow;
    private BackdropMaterial _backdrop;
    private float _hoverElevation;

    public FluentElement Elevation(double level)
    {
        FluentNumber.NonNegative(level, nameof(level));
        return Shadow("#66000000", offsetY: level * 2, blur: level * 3);
    }

    public FluentElement HoverElevation(double level)
    {
        float elevation = FluentNumber.NonNegative(level, nameof(level));
        FluentNumber.Finite((double)elevation * 3, nameof(level));
        _hoverElevation = elevation;
        return this;
    }

    /// <summary>Sets a two-color linear gradient. The angle is measured clockwise from the right.</summary>
    public FluentElement Gradient(string from, string to, double angle = 0)
    {
        if (!double.IsFinite(angle))
            throw new ArgumentOutOfRangeException(nameof(angle));
        _gradient = new(UiColor.Parse(from), UiColor.Parse(to), (float)(angle % 360));
        _backgroundToken = null;
        _paintBackground = null;
        return this;
    }

    public FluentElement Border(string color, double width = 1)
    {
        _border = new(UiColor.Parse(color), FluentNumber.NonNegative(width, nameof(width)));
        _borderToken = null;
        return this;
    }

    public FluentElement Border(ThemeColor color, double width = 1)
    {
        var token = RequireThemeColor(color);
        _border = new(default, FluentNumber.NonNegative(width, nameof(width)));
        _borderToken = token;
        return this;
    }

    public FluentElement Shadow(string color = "#40000000", double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        _shadow = new(UiColor.Parse(color), FluentNumber.Finite(offsetX, nameof(offsetX)),
            FluentNumber.Finite(offsetY, nameof(offsetY)), FluentNumber.NonNegative(blur, nameof(blur)));
        return this;
    }

    public FluentElement Glow(string color, double radius = 12) => Shadow(color, 0, 0, radius);

    /// <summary>Blurs the already drawn scene within this element. The amount is Gaussian sigma in DIPs.</summary>
    public FluentElement Blur(double amount)
    {
        _backdrop = _backdrop with { BlurAmount = FluentNumber.NonNegative(amount, nameof(amount)) };
        return this;
    }

    /// <summary>Blurs the scene behind this element and overlays a tint in #RRGGBB or #AARRGGBB.</summary>
    public FluentElement Acrylic(double blurAmount = 16, string tint = "#66232A36")
    {
        _backdrop = new(FluentNumber.NonNegative(blurAmount, nameof(blurAmount)), UiColor.Parse(tint));
        return this;
    }

    /// <summary>A tinted glass preset with a light border. Its settings can be customized after applying it.</summary>
    public FluentElement Glass(double blurAmount = 16, string tint = "#662C4354") =>
        Acrylic(blurAmount, tint).Border("#889CC6E3").BorderRadius(12);
}
