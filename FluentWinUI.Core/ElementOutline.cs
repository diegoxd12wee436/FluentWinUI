namespace FluentWinUI.Core;

/// <summary>Corner radii in DIPs, starting at the top left and proceeding clockwise.</summary>
public readonly record struct ElementCornerRadii(float TopLeft, float TopRight, float BottomRight, float BottomLeft)
{
    public ElementCornerRadii(float radius) : this(radius, radius, radius, radius) { }

    public bool IsUniform => TopLeft == TopRight && TopLeft == BottomRight && TopLeft == BottomLeft;
    public bool IsSquare => TopLeft == 0 && TopRight == 0 && BottomRight == 0 && BottomLeft == 0;
}

public enum BorderLineStyle
{
    Solid,
    Dashed,
    Dotted
}
