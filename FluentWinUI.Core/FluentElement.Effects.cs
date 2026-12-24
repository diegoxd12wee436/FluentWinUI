namespace FluentWinUI.Core;

public partial class FluentElement
{
    private LinearGradient? _gradient;
    private ElementGradient? _gradientFill;
    private ElementBorder? _border;
    private ThemeColor? _borderToken;
    private ElementShadow _shadow;
    private List<ElementShadow>? _shadowLayers;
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
        _gradientFill = null;
        _backgroundToken = null;
        _paintBackground = null;
        return this;
    }

    /// <summary>Sets a linear gradient with ordered stops. Angles are clockwise from the right.</summary>
    public FluentElement Gradient(double angle, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Linear, (.5, .5), 1, angle, null, stops));

    /// <summary>Sets a linear gradient with an angle sampled from the scene clock.</summary>
    public FluentElement Gradient(Motion angle, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Linear, (.5, .5), 1, 0, angle, stops));

    /// <summary>Sets a circular radial gradient. The radius is relative to the shorter side.</summary>
    public FluentElement RadialGradient((double X, double Y) center, double radius, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Radial, center, radius, 0, null, stops));

    /// <summary>Sets a conic gradient, sweeping clockwise from the given angle in degrees.</summary>
    public FluentElement ConicGradient((double X, double Y) center, double startAngle,
        params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Conic, center, 1, startAngle, null, stops));

    /// <summary>Sets a conic gradient with a starting angle sampled from the scene clock.</summary>
    public FluentElement ConicGradient((double X, double Y) center, Motion startAngle,
        params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Conic, center, 1, 0, startAngle, stops));

    private FluentElement SetGradient(ElementGradient gradient)
    {
        _gradientFill = gradient;
        _gradient = null;
        _backgroundToken = null;
        _paintBackground = null;
        return this;
    }

    public FluentElement Border(string color, double width = 1) => Border(color, BorderLineStyle.Solid, width);

    /// <summary>Sets a solid-color border with the selected line pattern.</summary>
    public FluentElement Border(string color, BorderLineStyle lineStyle, double width = 1)
    {
        _border = CreateBorder(UiColor.Parse(color), width, lineStyle);
        _borderToken = null;
        return this;
    }

    public FluentElement Border(ThemeColor color, double width = 1) => Border(color, BorderLineStyle.Solid, width);

    /// <summary>Sets a border that resolves a color token at draw time.</summary>
    public FluentElement Border(ThemeColor color, BorderLineStyle lineStyle, double width = 1)
    {
        var token = RequireThemeColor(color);
        _border = CreateBorder(default, width, lineStyle);
        _borderToken = token;
        return this;
    }

    /// <summary>Sets a linear-gradient border. The angle is clockwise from the right.</summary>
    public FluentElement GradientBorder(double width, double angle, params ReadOnlySpan<GradientStop> stops) =>
        GradientBorder(width, angle, BorderLineStyle.Solid, stops);

    /// <summary>Sets a patterned linear-gradient border.</summary>
    public FluentElement GradientBorder(double width, double angle, BorderLineStyle lineStyle,
        params ReadOnlySpan<GradientStop> stops)
    {
        _border = CreateBorder(default, width, lineStyle) with
        {
            Gradient = new(GradientKind.Linear, (.5, .5), 1, angle, null, stops)
        };
        _borderToken = null;
        return this;
    }

    private static ElementBorder CreateBorder(UiColor color, double width, BorderLineStyle lineStyle)
    {
        if (!Enum.IsDefined(lineStyle))
            throw new ArgumentOutOfRangeException(nameof(lineStyle));
        return new(color, FluentNumber.NonNegative(width, nameof(width))) { LineStyle = lineStyle };
    }

    /// <summary>Sets the primary outer shadow, which can respond to hover elevation.</summary>
    public FluentElement Shadow(string color = "#40000000", double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        _shadow = CreateShadow(color, offsetX, offsetY, blur);
        return this;
    }

    /// <summary>Adds a shadow layer. Outer layers paint behind the fill, and inner layers paint above it.</summary>
    public FluentElement Shadow(string color, bool inset, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        var shadow = CreateShadow(color, offsetX, offsetY, blur) with { IsInset = inset };
        (_shadowLayers ??= []).Add(shadow);
        return this;
    }

    private static ElementShadow CreateShadow(string color, double offsetX, double offsetY, double blur) =>
        new(UiColor.Parse(color), FluentNumber.Finite(offsetX, nameof(offsetX)),
            FluentNumber.Finite(offsetY, nameof(offsetY)), FluentNumber.NonNegative(blur, nameof(blur)));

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
