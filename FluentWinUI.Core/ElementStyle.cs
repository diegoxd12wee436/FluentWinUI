using System.Globalization;

namespace FluentWinUI.Core;

public readonly record struct UiColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    public static UiColor Parse(string color)
    {
        ArgumentNullException.ThrowIfNull(color);
        if ((color.Length is not (7 or 9)) || color[0] != '#' ||
            !uint.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
        {
            throw new FormatException("Use #RRGGBB or #AARRGGBB for colors.");
        }

        return new((byte)(value >> 16), (byte)(value >> 8), (byte)value,
            color.Length == 9 ? (byte)(value >> 24) : (byte)255);
    }
}

public readonly record struct ElementStyle(UiColor Background, UiColor Foreground, UiColor? HoverBackground, float Radius)
{
    public ElementCornerRadii? CornerRadii { get; init; }
    public ElementCornerRadii Corners => CornerRadii ?? new(Radius);
    public float HoverScale { get; init; } = 1;
    public float PressedScale { get; init; } = 1;
    internal float InteractionScale(ElementVisualState state) =>
        (float)((1 + ((double)HoverScale - 1) * state.Hover) *
            (1 + ((double)PressedScale - 1) * state.Press));
    public bool HasCustomForeground { get; init; }
    public TextStyle Typography { get; init; } = new();
    public TextAlignment TextAlignment { get; init; }
    public LinearGradient? Gradient { get; init; }
    public ElementGradient? GradientFill { get; init; }
    public bool HasGradient => Gradient is not null || GradientFill is not null;
    public ElementBorder Border { get; init; }
    public ElementShadow Shadow { get; init; }
    public ReadOnlySpan<ElementShadow> AdditionalShadows => ShadowLayers;
    public BackdropMaterial Backdrop { get; init; }
    public float HoverElevation { get; init; }
    public ElementImage? Image { get; init; }
    internal ImageSections? ImageSections { get; init; }
    public UiColor? PressedBackground { get; init; }
    public UiColor? FocusColor { get; init; }
    internal ThemeColor? BackgroundToken { get; init; }
    internal ThemeColor? ForegroundToken { get; init; }
    internal ThemeColor? HoverToken { get; init; }
    internal ThemeColor? PressedToken { get; init; }
    internal ThemeColor? BorderToken { get; init; }
    internal bool ThemedFocus { get; init; }
    internal bool ThemedGlass { get; init; }
    internal ElementShadow[]? ShadowLayers { get; init; }
    internal ShadowPalette? LayerColors { get; init; }
    internal ElementIcon? Icon { get; init; }

    public ElementStyle ResolveColors(FluentPalette palette)
    {
        if (BackgroundToken is null && ForegroundToken is null && HoverToken is null &&
            PressedToken is null && BorderToken is null && !ThemedFocus && Shadow.Token is null &&
            !ThemedGlass && LayerColors is null && GradientFill?.HasTokens != true && Border.Gradient?.HasTokens != true)
            return this;

        return this with
        {
            Background = BackgroundToken is { } background ? palette[background] : Background,
            Foreground = ForegroundToken is { } foreground ? palette[foreground] : Foreground,
            HoverBackground = HoverToken is { } hover ? palette[hover] : HoverBackground,
            PressedBackground = PressedToken is { } pressed ? palette[pressed] : PressedBackground,
            GradientFill = GradientFill?.Resolve(palette),
            Shadow = Shadow.Resolve(palette),
            ShadowLayers = LayerColors?.Resolve(palette) ?? ShadowLayers,
            Border = BorderToken is { } border ? Border with { Color = palette[border] } :
                Border.Gradient is { } gradient ? Border with { Gradient = gradient.Resolve(palette) } : Border,
            FocusColor = ThemedFocus ? palette[ThemeColor.Focus] : FocusColor,
            Backdrop = ThemedGlass ? new BackdropMaterial(
                palette.IsHighContrast ? 0 : Backdrop.BlurAmount,
                palette[ThemeColor.SurfaceRaised] with { Alpha = palette.IsHighContrast ? (byte)255 : (byte)(palette.IsDark ? 144 : 168) })
                : Backdrop
        };
    }
}

public readonly record struct LinearGradient(UiColor Start, UiColor End, float Angle);
public readonly record struct ElementBorder(UiColor Color, float Width)
{
    public BorderLineStyle LineStyle { get; init; }
    public ElementGradient? Gradient { get; init; }
    public bool IsVisible => Width > 0 && (Gradient is not null || Color.Alpha > 0);
}
public readonly record struct ElementShadow(UiColor Color, float OffsetX, float OffsetY, float BlurAmount)
{
    public bool IsInset { get; init; }
    internal ThemeColor? Token { get; init; }
    internal ElementShadow Resolve(FluentPalette palette) =>
        Token is { } token ? this with { Color = palette[token] } : this;
}

internal sealed class ShadowPalette(ElementShadow[] layers)
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FluentPalette, ElementShadow[]> _cache = new();
    internal ElementShadow[] Resolve(FluentPalette palette) =>
        _cache.TryGetValue(palette, out var cached) ? cached : _cache.GetValue(palette, Create);
    private ElementShadow[] Create(FluentPalette palette) =>
        Array.ConvertAll(layers, layer => layer.Resolve(palette));
}
public readonly record struct BackdropMaterial(float BlurAmount, UiColor Tint)
{
    public bool HasBlur => BlurAmount > 0;
}
