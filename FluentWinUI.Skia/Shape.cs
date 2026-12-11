using FluentWinUI.Core;

namespace FluentWinUI.Skia;

/// <summary>Fixed geometry in element-local DIPs, drawn using the color passed to Shapes.</summary>
public sealed class Shape
{
    private readonly Action<ShapeDrawingContext> _draw;

    private Shape(Action<ShapeDrawingContext> draw) => _draw = draw;

    public static Shape Line(double x1, double y1, double x2, double y2, double width = 1)
    {
        float startX = FluentNumber.Finite(x1, nameof(x1));
        float startY = FluentNumber.Finite(y1, nameof(y1));
        float endX = FluentNumber.Finite(x2, nameof(x2));
        float endY = FluentNumber.Finite(y2, nameof(y2));
        float stroke = FluentNumber.Positive(width, nameof(width));
        return new Shape(draw => draw.Line(startX, startY, endX, endY, stroke));
    }

    public static Shape Circle(double x, double y, double radius)
    {
        float centerX = FluentNumber.Finite(x, nameof(x));
        float centerY = FluentNumber.Finite(y, nameof(y));
        float drawRadius = FluentNumber.NonNegative(radius, nameof(radius));
        return new Shape(draw => draw.Circle(centerX, centerY, drawRadius));
    }

    internal void Draw(ShapeDrawingContext context) => _draw(context);
}
