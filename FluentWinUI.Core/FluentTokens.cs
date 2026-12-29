namespace FluentWinUI.Core;

/// <summary>Common layout spacing in device-independent pixels.</summary>
public static class Space
{
    public const int XS = 4;
    public const int S = 8;
    public const int M = 12;
    public const int L = 16;
    public const int XL = 24;
    public const int XXL = 32;
}

/// <summary>Common corner radii in device-independent pixels.</summary>
public static class Radius
{
    public const int Control = 8;
    public const int Card = 12;
    public const int Panel = 16;
}

/// <summary>Text roles for use with <see cref="FluentElement.Style"/>.</summary>
public static class Typography
{
    public static void Title(FluentElement element) => element.FontSize(26).Bold();
    public static void Subtitle(FluentElement element) => element.FontSize(20).FontWeight(TextWeight.SemiBold);

    public static void Body(FluentElement element) => element.FontSize(15).FontWeight(TextWeight.Normal);

    public static void Caption(FluentElement element) => element.FontSize(12).FontWeight(TextWeight.Normal);
}
