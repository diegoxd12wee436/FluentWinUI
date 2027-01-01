using FluentWinUI.Core;
using SkiaSharp;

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

    /// <summary>Filled rectangle from its top left. Zero area draws nothing.</summary>
    public static Shape Rectangle(double x, double y, double width, double height, double radius = 0)
    {
        float left = FluentNumber.Finite(x, nameof(x));
        float top = FluentNumber.Finite(y, nameof(y));
        float w = FluentNumber.NonNegative(width, nameof(width));
        float h = FluentNumber.NonNegative(height, nameof(height));
        float corner = FluentNumber.NonNegative(radius, nameof(radius));
        FluentNumber.Finite(left + w, nameof(width));
        FluentNumber.Finite(top + h, nameof(height));
        return new Shape(draw => draw.Rectangle(left, top, w, h, radius: corner));
    }

    /// <summary>Filled ellipse centered at (x, y). Zero area draws nothing.</summary>
    public static Shape Ellipse(double x, double y, double radiusX, double radiusY)
    {
        float cx = FluentNumber.Finite(x, nameof(x));
        float cy = FluentNumber.Finite(y, nameof(y));
        float rx = FluentNumber.NonNegative(radiusX, nameof(radiusX));
        float ry = FluentNumber.NonNegative(radiusY, nameof(radiusY));
        FluentNumber.Finite(Math.Abs(cx) + rx, nameof(radiusX));
        FluentNumber.Finite(Math.Abs(cy) + ry, nameof(radiusY));
        return new Shape(draw => draw.FixedEllipse(cx, cy, rx, ry));
    }

    /// <summary>Quadratic Bézier from (x, y) to (endX, endY) with one control point.</summary>
    public static Shape Curve(double x, double y, double cx, double cy, double endX, double endY, double width = 1)
    {
        float startX = FluentNumber.Finite(x, nameof(x));
        float startY = FluentNumber.Finite(y, nameof(y));
        float controlX = FluentNumber.Finite(cx, nameof(cx));
        float controlY = FluentNumber.Finite(cy, nameof(cy));
        float toX = FluentNumber.Finite(endX, nameof(endX));
        float toY = FluentNumber.Finite(endY, nameof(endY));
        float stroke = FluentNumber.Positive(width, nameof(width));
        return new Shape(draw => draw.Curve(startX, startY, controlX, controlY, toX, toY, width: stroke));
    }

    /// <summary>Filled arrow. The tip ends at (x2, y2). Endpoints must be distinct.</summary>
    public static Shape Arrow(double x1, double y1, double x2, double y2, double width = 1)
    {
        double ax = FluentNumber.Finite(x1, nameof(x1)), ay = FluentNumber.Finite(y1, nameof(y1));
        double bx = FluentNumber.Finite(x2, nameof(x2)), by = FluentNumber.Finite(y2, nameof(y2));
        double stroke = FluentNumber.Positive(width, nameof(width));
        double dx = bx - ax, dy = by - ay;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0) throw new ArgumentException("An arrow needs two distinct endpoints.", nameof(x2));

        // Build the whole silhouette once. A separate line and tip would overpaint translucent colors.
        double ux = dx / length, uy = dy / length;
        double head = Math.Min(4 * stroke, length * .6);
        double neck = length - head;
        double half = stroke / 2, wing = half + head * .4;
        (double, double) Point(double along, double across) =>
            (ax + along * ux - across * uy, ay + along * uy + across * ux);

        return Polygon(Point(0, half), Point(neck, half), Point(neck, wing), (bx, by),
            Point(neck, -wing), Point(neck, -half), Point(0, -half));
    }

    /// <summary>Filled, closed polygon. Copies three or more vertices at construction.</summary>
    public static Shape Polygon(params ReadOnlySpan<(double X, double Y)> points) => Path(points, 0);

    /// <summary>Open stroke. Copies two or more vertices at construction.</summary>
    public static Shape Polyline(double width, params ReadOnlySpan<(double X, double Y)> points) =>
        Path(points, FluentNumber.Positive(width, nameof(width)));

    private static Shape Path(ReadOnlySpan<(double X, double Y)> points, float stroke)
    {
        if (points.Length < (stroke == 0 ? 3 : 2))
            throw new ArgumentException(stroke == 0 ? "A polygon needs at least three points." :
                "A polyline needs at least two points.", nameof(points));
        var vertices = new SKPoint[points.Length];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new SKPoint(FluentNumber.Finite(points[i].X, nameof(points)),
                FluentNumber.Finite(points[i].Y, nameof(points)));
        return new Shape(draw => draw.FixedPath(vertices, stroke));
    }

    internal void Draw(ShapeDrawingContext context) => _draw(context);
}
