namespace FluentWinUI.Core;

/// <summary>A literal color or a theme token. Literals are parsed when composed, not when painted.</summary>
public readonly record struct ColorRef
{
    internal UiColor Literal { get; }
    internal ThemeColor? Token { get; }

    public ColorRef(UiColor color) { Literal = color; Token = null; }

    public ColorRef(ThemeColor color)
    {
        if (!Enum.IsDefined(color)) throw new ArgumentOutOfRangeException(nameof(color));
        Token = color;
        Literal = default;
    }

    public static implicit operator ColorRef(string color) => new(UiColor.Parse(color));
    public static implicit operator ColorRef(UiColor color) => new(color);
    public static implicit operator ColorRef(ThemeColor color) => new(color);
}
