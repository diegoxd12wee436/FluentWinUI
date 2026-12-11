namespace FluentWinUI.Skia;

/// <summary>Fixed geometry in element-local DIPs, drawn using the color passed to Shapes.</summary>
public sealed class Shape
{
    private readonly Action<ShapeDrawingContext> _draw;

    private Shape(Action<ShapeDrawingContext> draw) => _draw = draw;

    public static Shape Line(float x1, float y1, float x2, float y2, float width = 1)
    {
        if (!float.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        return new Shape(draw => draw.Line(x1, y1, x2, y2, width));
    }

    public static Shape Circle(float x, float y, float radius)
    {
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        return new Shape(draw => draw.Circle(x, y, radius));
    }

    internal void Draw(ShapeDrawingContext context) => _draw(context);
}
