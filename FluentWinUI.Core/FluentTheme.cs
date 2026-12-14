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
    TextDisabled
}

public enum FluentButtonVariant
{
    Standard,
    Accent
}

/// <summary>The semantic colors of an effective light or dark theme.</summary>
public sealed class FluentPalette
{
    public static FluentPalette Light { get; } = new(false);
    public static FluentPalette Dark { get; } = new(true);

    private FluentPalette(bool isDark) => IsDark = isDark;

    public bool IsDark { get; }

    public UiColor this[ThemeColor token]
    {
        get
        {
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
                _ => throw new ArgumentOutOfRangeException(nameof(token))
            };
            int rgb = IsDark ? dark : light;
            return new UiColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
    }
}
