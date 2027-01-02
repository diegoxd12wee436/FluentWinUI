namespace FluentWinUI.Core;

public enum FluentTheme
{
    System,
    Light,
    Dark
}

public enum ThemeColor
{
    Surface,
    SurfaceInset,
    SurfaceRaised,
    Text,
    SecondaryText,
    Border,
    AccentText,
    Button,
    ButtonHover,
    ButtonPressed,
    AccentButton,
    AccentButtonHover,
    AccentButtonPressed,
    OnAccent,
    Focus,
    TextDisabled,
    Success,
    Warning,
    Danger,
    Muted,
    Scrim,
    DangerButton,
    DangerButtonHover,
    DangerButtonPressed,
    OnDanger
}

public enum FluentButtonVariant
{
    Standard,
    Accent,
    Subtle,
    Outline,
    Danger
}

/// <summary>The semantic colors of an effective light or dark theme.</summary>
public sealed class FluentPalette
{
    public static FluentPalette Light { get; } = new(false);
    public static FluentPalette Dark { get; } = new(true);

    private readonly (UiColor Background, UiColor Text, UiColor Highlight, UiColor HighlightText, UiColor DisabledText)? _contrast;

    private readonly UiColor?[]? _overrides;

    private FluentPalette(bool isDark, UiColor?[]? overrides = null)
    {
        IsDark = isDark;
        _overrides = overrides;
    }

    /// <summary>Creates an independent palette with one semantic color overridden.</summary>
    /// <remarks>System high-contrast colors cannot be overridden.</remarks>
    public FluentPalette With(ThemeColor token, string color) => With(token, UiColor.Parse(color));

    public FluentPalette With(ThemeColor token, UiColor color)
    {
        if (!Enum.IsDefined(token)) throw new ArgumentOutOfRangeException(nameof(token));
        if (IsHighContrast) throw new InvalidOperationException("High-contrast system colors cannot be overridden.");
        var overrides = CopyOverrides();
        overrides[(int)token] = color;
        return new FluentPalette(IsDark, overrides);
    }

    /// <summary>Overrides a group of colors in one independent palette. A token on the right
    /// refers to this original palette; repeated keys use their last value.</summary>
    public FluentPalette With(params ReadOnlySpan<(ThemeColor Token, ColorRef Value)> colors)
    {
        if (colors.IsEmpty) return this;
        if (IsHighContrast) throw new InvalidOperationException("High-contrast system colors cannot be overridden.");
        foreach (var pair in colors)
            if (!Enum.IsDefined(pair.Token)) throw new ArgumentOutOfRangeException(nameof(colors));
        var overrides = CopyOverrides();
        foreach (var (token, value) in colors)
            overrides[(int)token] = value.Token is { } reference ? this[reference] : value.Literal;
        return new FluentPalette(IsDark, overrides);
    }

    private UiColor?[] CopyOverrides() => _overrides is null
        ? new UiColor?[Enum.GetValues<ThemeColor>().Max(static x => (int)x) + 1]
        : (UiColor?[])_overrides.Clone();

    private FluentPalette(UiColor background, UiColor text, UiColor highlight, UiColor highlightText, UiColor disabledText)
        : this(2 * background.Red + 5 * background.Green + background.Blue < 8 * 128)
    {
        _contrast = (background, text, highlight, highlightText, disabledText);
    }

    public bool IsDark { get; }
    public bool IsHighContrast => _contrast.HasValue;

    public static FluentPalette CreateHighContrast(UiColor background, UiColor text, UiColor highlight,
        UiColor highlightText, UiColor disabledText) => new(background, text, highlight, highlightText, disabledText);

    public UiColor this[ThemeColor token]
    {
        get
        {
            if (_overrides is { } colors && (uint)token < (uint)colors.Length && colors[(int)token] is { } value)
                return value;

            if (token == ThemeColor.Scrim)
                return (_contrast?.Background ?? new UiColor(0, 0, 0)) with { Alpha = 153 };

            if (_contrast is { } contrast)
                return token switch
                {
                    ThemeColor.Surface or ThemeColor.SurfaceInset or ThemeColor.SurfaceRaised or
                        ThemeColor.Button or ThemeColor.ButtonHover or ThemeColor.ButtonPressed => contrast.Background,
                    ThemeColor.Text or ThemeColor.SecondaryText or ThemeColor.Border or
                        ThemeColor.AccentText or ThemeColor.Focus or ThemeColor.Muted or
                        ThemeColor.Success or ThemeColor.Warning or ThemeColor.Danger => contrast.Text,
                    ThemeColor.AccentButton or ThemeColor.AccentButtonHover or ThemeColor.AccentButtonPressed or
                        ThemeColor.DangerButton or ThemeColor.DangerButtonHover or ThemeColor.DangerButtonPressed => contrast.Highlight,
                    ThemeColor.OnAccent or ThemeColor.OnDanger => contrast.HighlightText,
                    ThemeColor.TextDisabled => contrast.DisabledText,
                    _ => throw new ArgumentOutOfRangeException(nameof(token))
                };

            var (light, dark) = token switch
            {
                ThemeColor.Surface             => (0xE8F0ED, 0x141B20),
                ThemeColor.SurfaceInset        => (0xDCE8E3, 0x10171B),
                ThemeColor.SurfaceRaised       => (0xF6FAF8, 0x1D282E),
                ThemeColor.Text                => (0x172A27, 0xEFF5F4),
                ThemeColor.SecondaryText       => (0x405B56, 0xB7CCCE),
                ThemeColor.Border              => (0x9EB7AE, 0x43585D),
                ThemeColor.AccentText          => (0x006448, 0x9AE9CB),
                ThemeColor.Button              => (0xD3E6DE, 0x27373E),
                ThemeColor.ButtonHover         => (0xBFDCD0, 0x364C54),
                ThemeColor.ButtonPressed       => (0xA8CDBD, 0x2B4149),
                ThemeColor.AccentButton        => (0x187252, 0x9AE9CB),
                ThemeColor.AccentButtonHover   => (0x126047, 0xC2F6E4),
                ThemeColor.AccentButtonPressed => (0x0F513B, 0x78D5B3),
                ThemeColor.OnAccent            => (0xFFFFFF, 0x10211C),
                ThemeColor.Focus               => (0x155A86, 0xC0E5FF),
                ThemeColor.TextDisabled        => (0x526763, 0x95ABA8),
                ThemeColor.Success             => (0x176546, 0x83E5AD),
                ThemeColor.Warning             => (0x745000, 0xF6CA74),
                ThemeColor.Danger              => (0xA42636, 0xFFA4AC),
                ThemeColor.Muted               => (0x526763, 0xA7BCB7),
                ThemeColor.DangerButton         => (0xA42636, 0xFFA4AC),
                ThemeColor.DangerButtonHover    => (0x8D2030, 0xFFC4C9),
                ThemeColor.DangerButtonPressed  => (0x721927, 0xEF8591),
                ThemeColor.OnDanger             => (0xFFFFFF, 0x321019),
                _ => throw new ArgumentOutOfRangeException(nameof(token))
            };
            int rgb = IsDark ? dark : light;
            return new UiColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
    }
}
