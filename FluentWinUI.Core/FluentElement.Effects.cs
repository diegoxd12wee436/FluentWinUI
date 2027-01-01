namespace FluentWinUI.Core;

public partial class FluentElement
{
    private LinearGradient? _gradient;
    private ElementGradient? _gradientFill;
    private ElementBorder? _border;
    private ThemeColor? _borderToken;
    private ElementShadow _shadow;
    private List<ElementShadow>? _shadowLayers;
    private int _glowIndex = -1;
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

    /// <summary>Sets a two-color linear gradient with the angle first, as for ordered stops.</summary>
    public FluentElement Gradient(double degrees, string from, string to) => Gradient(from, to, degrees);

    public FluentElement Gradient(ThemeColor from, ThemeColor to, double angle = 0) =>
        Gradient(angle, (from, 0), (to, 1));

    public FluentElement Gradient(double degrees, ThemeColor from, ThemeColor to) => Gradient(from, to, degrees);

    /// <summary>Sets a linear gradient with ordered stops. Angles are clockwise from the right.</summary>
    public FluentElement Gradient(double angle, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Linear, (.5, .5), 1, angle, null, stops));

    /// <summary>Sets a linear gradient with an angle sampled from the scene clock.</summary>
    public FluentElement Gradient(Motion angle, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Linear, (.5, .5), 1, 0, angle, stops));

    /// <summary>Sets a circular radial gradient. The radius is relative to the shorter side.</summary>
    public FluentElement RadialGradient((double X, double Y) center, double radius, params ReadOnlySpan<GradientStop> stops) =>
        SetGradient(new(GradientKind.Radial, center, radius, 0, null, stops));

    /// <summary>Sets a clockwise conic gradient with the angle first, as in Gradient.</summary>
    public FluentElement ConicGradient(double degrees, (double X, double Y) center,
        params ReadOnlySpan<GradientStop> stops) => ConicGradient(center, degrees, stops);

    public FluentElement ConicGradient(Motion angle, (double X, double Y) center,
        params ReadOnlySpan<GradientStop> stops) => ConicGradient(center, angle, stops);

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

    /// <summary>Draws a centered conic border inside the element, clockwise from the right.</summary>
    public FluentElement ConicBorder(double width, double angle, params ReadOnlySpan<GradientStop> stops) =>
        SetConicBorder(width, new(GradientKind.Conic, (.5, .5), 1, angle, null, stops));

    /// <summary>Animates the border angle using the scene clock without moving the control.</summary>
    public FluentElement ConicBorder(double width, Motion angle, params ReadOnlySpan<GradientStop> stops) =>
        SetConicBorder(width, new(GradientKind.Conic, (.5, .5), 1, 0, angle, stops));

    private FluentElement SetConicBorder(double width, ElementGradient gradient)
    {
        _border = CreateBorder(default, width, BorderLineStyle.Solid) with { Gradient = gradient };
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

    /// <summary>Equivalent to AddShadow. Kept for callers using the inset overload.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public FluentElement Shadow(string color, bool inset, double offsetX = 0, double offsetY = 4, double blur = 8) =>
        AddShadow(color, inset, offsetX, offsetY, blur);

    /// <summary>Adds a shadow layer. Outer layers paint behind the fill, and inner layers paint above it.</summary>
    public FluentElement AddShadow(string color, bool inset = false, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        var shadow = CreateShadow(color, offsetX, offsetY, blur) with { IsInset = inset };
        (_shadowLayers ??= []).Add(shadow);
        return this;
    }

    public FluentElement Shadow(ThemeColor color, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        _shadow = CreateShadow(color, offsetX, offsetY, blur);
        return this;
    }

    public FluentElement AddShadow(ThemeColor color, bool inset = false, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        var shadow = CreateShadow(color, offsetX, offsetY, blur) with { IsInset = inset };
        (_shadowLayers ??= []).Add(shadow);
        return this;
    }

    private static ElementShadow CreateShadow(ThemeColor color, double offsetX, double offsetY, double blur) =>
        new(default, FluentNumber.Finite(offsetX, nameof(offsetX)), FluentNumber.Finite(offsetY, nameof(offsetY)),
            FluentNumber.NonNegative(blur, nameof(blur))) { Token = RequireThemeColor(color) };

    private static ElementShadow CreateShadow(string color, double offsetX, double offsetY, double blur) =>
        new(UiColor.Parse(color), FluentNumber.Finite(offsetX, nameof(offsetX)),
            FluentNumber.Finite(offsetY, nameof(offsetY)), FluentNumber.NonNegative(blur, nameof(blur)));

    /// <summary>Sets the glow independently of the primary shadow and elevation.</summary>
    public FluentElement Glow(string color, double radius = 12) => SetGlow(CreateShadow(color, 0, 0, radius));

    public FluentElement Glow(ThemeColor color, double radius = 12) => SetGlow(CreateShadow(color, 0, 0, radius));

    private FluentElement SetGlow(ElementShadow glow)
    {
        var layers = _shadowLayers ??= [];
        if (_glowIndex < 0)
        {
            _glowIndex = layers.Count;
            layers.Add(glow);
        }
        else
            layers[_glowIndex] = glow;
        return this;
    }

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
        _themedGlass = false;
        return this;
    }

    /// <summary>Applies glass with the current theme in compact authoring, or the original material in legacy authoring.</summary>
    public FluentElement Glass() => Glass(16);

    public FluentElement Glass(double blurAmount)
    {
        if (!_compactDefaults) return Glass(blurAmount, "#662C4354");
        float blur = FluentNumber.NonNegative(blurAmount, nameof(blurAmount));
        ClearImplicitCompactCardFill();
        _backdrop = new(blur, new UiColor(44, 67, 84, 102));
        _themedGlass = true;
        if (_border is null) Border(ThemeColor.Border);
        if (_radius is null && _cornerRadii is null) BorderRadius(12);
        return this;
    }

    /// <summary>Applies explicit tinted glass, supplying a border and corner radius only when unset.</summary>
    public FluentElement Glass(double blurAmount = 16, string tint = "#662C4354")
    {
        Acrylic(blurAmount, tint);
        if (_compactDefaults) ClearImplicitCompactCardFill();
        if (_border is null)
            Border("#889CC6E3");
        if (_radius is null && _cornerRadii is null)
            BorderRadius(12);
        return this;
    }
}
