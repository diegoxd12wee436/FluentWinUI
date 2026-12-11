namespace FluentWinUI.Core;

public sealed partial class FluentElement
{
    private LinearGradient? _gradient;
    private ElementBorder _border;
    private ElementShadow _shadow;
    private BackdropMaterial _backdrop;
    private float _hoverElevation;

    public FluentElement Elevation(float level)
    {
        RequireNonNegative(level, nameof(level));
        return Shadow("#66000000", offsetY: level * 2, blur: level * 3);
    }

    public FluentElement HoverElevation(float level)
    {
        RequireNonNegative(level, nameof(level));
        RequireFinite(level * 3, nameof(level));
        _hoverElevation = level;
        return this;
    }

    /// <summary>Sets a two-color linear gradient. The angle is measured clockwise from the right.</summary>
    public FluentElement Gradient(string from, string to, float angle = 0)
    {
        RequireFinite(angle, nameof(angle));
        _gradient = new(UiColor.Parse(from), UiColor.Parse(to), angle % 360);
        return this;
    }

    public FluentElement Border(string color, float width = 1)
    {
        RequireNonNegative(width, nameof(width));
        _border = new(UiColor.Parse(color), width);
        return this;
    }

    public FluentElement Shadow(string color = "#40000000", float offsetX = 0, float offsetY = 4, float blur = 8)
    {
        RequireFinite(offsetX, nameof(offsetX));
        RequireFinite(offsetY, nameof(offsetY));
        RequireNonNegative(blur, nameof(blur));
        _shadow = new(UiColor.Parse(color), offsetX, offsetY, blur);
        return this;
    }

    public FluentElement Glow(string color, float radius = 12) => Shadow(color, 0, 0, radius);

    /// <summary>Blurs the already drawn scene within this element. The amount is Gaussian sigma in DIPs.</summary>
    public FluentElement Blur(float amount)
    {
        RequireNonNegative(amount, nameof(amount));
        _backdrop = _backdrop with { BlurAmount = amount };
        return this;
    }

    /// <summary>Blurs the scene behind this element and overlays a tint in #RRGGBB or #AARRGGBB.</summary>
    public FluentElement Acrylic(float blurAmount = 16, string tint = "#66232A36")
    {
        RequireNonNegative(blurAmount, nameof(blurAmount));
        _backdrop = new(blurAmount, UiColor.Parse(tint));
        return this;
    }

    /// <summary>A tinted glass preset with a light border. Its settings can be customized after applying it.</summary>
    public FluentElement Glass(float blurAmount = 16, string tint = "#662C4354") =>
        Acrylic(blurAmount, tint).Border("#889CC6E3").BorderRadius(12);

    private static void RequireNonNegative(float value, string name)
    {
        RequireFinite(value, name);
        if (value < 0)
            throw new ArgumentOutOfRangeException(name);
    }

    private static void RequireFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name);
    }
}
