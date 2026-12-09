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
    public float HoverScale { get; init; } = 1;
    public TextStyle Typography { get; init; } = new();
    public TextAlignment TextAlignment { get; init; }
}
