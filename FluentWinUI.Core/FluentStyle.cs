namespace FluentWinUI.Core;

/// <summary>Immutable reusable appearance and spacing. Unset properties leave the element unchanged.
/// Use a record 'with' expression to make a variant without repeating its defaults.</summary>
public sealed record FluentStyle
{
    public ColorRef? Bg { get; init; }
    public ColorRef? Color { get; init; }
    public ColorRef? Hover { get; init; }
    public double? HoverScale { get; init; }
    public ColorRef? Pressed { get; init; }
    public double? PressedScale { get; init; }
    public ColorRef? Ripple { get; init; }
    public ColorRef? Border { get; init; }
    public double BorderWidth { get; init; } = 1;
    public double? Round { get; init; }
    public double? Padding { get; init; }
    public double? Gap { get; init; }
    public double? FontSize { get; init; }
    public TextWeight? Weight { get; init; }
    public FluentButtonVariant? Button { get; init; }
}

public partial class FluentElement
{
    /// <summary>Applies a style during composition. Later styles and modifiers override the values they set.
    /// The snapshot does not hold a style object or look up a named style while rendering.</summary>
    public FluentElement UseStyle(FluentStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (style.Button is { } button) UseButtonTheme(button);
        if (style.Bg is { } bg) Background(bg);
        if (style.Color is { } color) TextColor(color);
        if (style.Hover is { } hover) Hover(hover,style.HoverScale);
        else if (style.HoverScale is { } scale) Hover(scale:scale);
        if (style.Pressed is { } pressed) Pressed(pressed, style.PressedScale ?? _pressedScale);
        else if (style.PressedScale is { } pressedScale) _pressedScale = FluentNumber.Positive(pressedScale, nameof(style.PressedScale));
        if (style.Ripple is { } ripple) Ripple(ripple);
        if (style.Border is { } border) Border(border,style.BorderWidth);
        if (style.Round is { } radius) BorderRadius(radius);
        if (style.Padding is { } padding) Padding(padding);
        if (style.Gap is { } gap) Gap(gap);
        if (style.FontSize is { } size) FontSize(size);
        if (style.Weight is { } weight) FontWeight(weight);
        return this;
    }

    // ColorRef (literal or semantic token) is reusable in the same modifiers
    // without parsing a color string every time a component is constructed.
    public FluentElement Bg(ColorRef color) => Background(color);
    public FluentElement Color(ColorRef color) => TextColor(color);

    public FluentElement Background(ColorRef color) => SetCompactBackground(color);
    public FluentElement TextColor(ColorRef color) => SetCompactForeground(color);

    public FluentElement Hover(ColorRef bg, double? scale = null, double? elevation = null)
    {
        if (bg.Token is { } token) return Hover(token,scale,elevation);
        Hover(scale:scale,elevation:elevation);
        _hover = bg.Literal;
        _hoverToken = null;
        return this;
    }

    public FluentElement Pressed(ColorRef color, double scale = 1)
    {
        if (color.Token is { } token) return Pressed(token,scale);
        _pressedScale = FluentNumber.Positive(scale,nameof(scale));
        _pressed = color.Literal;
        _pressedToken = null;
        return this;
    }

    public FluentElement Ripple(ColorRef color)
    {
        if (color.Token is { } token) return Ripple(token);
        _rippleColor = color.Literal;
        _rippleToken = null;
        return this;
    }

    public FluentElement Border(ColorRef color, double width = 1) => Border(color,BorderLineStyle.Solid,width);
    public FluentElement Border(ColorRef color, BorderLineStyle lineStyle, double width = 1)
    {
        if (color.Token is { } token) return Border(token,lineStyle,width);
        _border = CreateBorder(color.Literal,width,lineStyle);
        _borderToken = null;
        return this;
    }
}

public abstract partial class FluentControl<T> where T : FluentControl<T>
{
    public new T UseStyle(FluentStyle style) { base.UseStyle(style); return (T)this; }
    public new T Bg(ColorRef color) { base.Bg(color); return (T)this; }
    public new T Color(ColorRef color) { base.Color(color); return (T)this; }
    public new T Background(ColorRef color) { base.Background(color); return (T)this; }
    public new T TextColor(ColorRef color) { base.TextColor(color); return (T)this; }
    public new T Hover(ColorRef bg, double? scale = null, double? elevation = null) { base.Hover(bg,scale,elevation); return (T)this; }
    public new T Pressed(ColorRef color, double scale = 1) { base.Pressed(color,scale); return (T)this; }
    public new T Ripple(ColorRef color) { base.Ripple(color); return (T)this; }
    public new T Border(ColorRef color, double width = 1) { base.Border(color,width); return (T)this; }
    public new T Border(ColorRef color, BorderLineStyle lineStyle, double width = 1) { base.Border(color,lineStyle,width); return (T)this; }
}
