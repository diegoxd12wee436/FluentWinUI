using FluentWinUI.Core;
using SkiaSharp;
using System.Numerics;

namespace FluentWinUI.Skia;

/// <summary>Draws filled shapes and outlines in local DIPs. Use the context only within the drawing callback.</summary>
public readonly struct ShapeDrawingContext
{
    private readonly SkiaDrawingContext _context;
    private readonly SKPaint _paint;
    private readonly UiColor _color;

    internal ShapeDrawingContext(SkiaDrawingContext context, SKPaint paint, UiColor color)
    {
        _context = context;
        _paint = paint;
        _color = color;
    }

    public float Width => _context.Width;
    public float Height => _context.Height;
    public bool IsHovered => _context.IsHovered;
    public bool IsPressed => _context.IsPressed;
    public bool IsFocused => _context.IsFocused;
    public double ElapsedSeconds => _context.ElapsedSeconds;
    public double Progress => _context.Progress;

    /// <summary>Percentage of local width, height, or shortest side. Other distances stay in DIPs.</summary>
    public double X(double percent) => Width * (FluentNumber.Finite(percent,nameof(percent)) / 100d);
    public double Y(double percent) => Height * (FluentNumber.Finite(percent,nameof(percent)) / 100d);
    public double Radius(double percent) => Math.Min(Width,Height) * (FluentNumber.NonNegative(percent,nameof(percent)) / 100d);

    public ShapeDrawingContext Text(string text, double x, double baseline, double size = 14, string? color = null)
    {
        _context.DrawLabel(text,Coord(x),Coord(baseline),FluentNumber.Positive(size,nameof(size)),Fill(color).Color);
        return this;
    }

    public ShapeDrawingContext Arc(double x, double y, double radius, double start, double sweep,
        string? color = null, double width = 1)
    {
        float r = FluentNumber.NonNegative(radius,nameof(radius));
        _context.Canvas.DrawArc(Rect(x-r,y-r,2d*r,2d*r),Coord(start),Coord(sweep),false,Stroke(color,width));
        return this;
    }

    public ShapeDrawingContext Curve(double x, double y, double cx, double cy, double endX, double endY,
        string? color = null, double width = 1) =>
        Curve(x,y,cx,cy,cx,cy,endX,endY,color,width,quadratic: true);

    public ShapeDrawingContext Curve(double x, double y, double cx, double cy, double cx2, double cy2,
        double endX, double endY, string? color = null, double width = 1) =>
        Curve(x,y,cx,cy,cx2,cy2,endX,endY,color,width,quadratic: false);

    private ShapeDrawingContext Curve(double x, double y, double cx, double cy, double cx2, double cy2,
        double endX, double endY, string? color, double width, bool quadratic)
    {
        var path = _context.Owner!.CurvePath(new(Coord(x),Coord(y)),new(Coord(cx),Coord(cy)),
            new(Coord(cx2),Coord(cy2)),new(Coord(endX),Coord(endY)),quadratic);
        _context.Canvas.DrawPath(path,Stroke(color,width));
        return this;
    }

    public ShapeDrawingContext Gradient(double x, double y, double width, double height, string from, string to,
        double angle = 0, double radius = 0)
    {
        if (width == 0 || height == 0) return this;
        _context.Owner!.ShapeGradient(_context.Canvas,Rect(x,y,width,height),FluentNumber.NonNegative(radius,nameof(radius)),
            new(UiColor.Parse(from),UiColor.Parse(to),Coord(angle % 360)));
        return this;
    }

    /// <summary>Fills cached SVG path data in local coordinates.</summary>
    public ShapeDrawingContext Path(string data, string? fill = null)
    {
        _context.Canvas.DrawPath(_context.Owner!.ShapePath(data),Fill(fill));
        return this;
    }

    public ShapeDrawingContext Svg(string path, double x, double y, double width, double height)
    {
        _context.Owner!.ShapeSvg(_context.Canvas,Rect(x,y,width,height),path);
        return this;
    }

    internal void FixedEllipse(float x, float y, float rx, float ry) =>
        _context.Canvas.DrawOval(x, y, rx, ry, Fill(null));

    internal void FixedPath(SKPoint[] vertices, float stroke) =>
        _context.Canvas.DrawPath(_context.Owner!.FixedPath(vertices, closed: stroke == 0),
            stroke == 0 ? Fill(null) : Stroke(null, stroke));

    private static float Coord(double value) => FluentNumber.Finite(value,nameof(value));

    public ShapeDrawingContext Line(double x1, double y1, double x2, double y2, double width = 1) =>
        Line(x1, y1, x2, y2, null, width);

    public ShapeDrawingContext Line(double x1, double y1, double x2, double y2, string? color, double width = 1)
    {
        _context.Canvas.DrawLine(FluentNumber.Finite(x1, nameof(x1)), FluentNumber.Finite(y1, nameof(y1)),
            FluentNumber.Finite(x2, nameof(x2)), FluentNumber.Finite(y2, nameof(y2)), Stroke(color, width));
        return this;
    }

    public ShapeDrawingContext Circle(double x, double y, double radius, string? fill = null)
    {
        _context.Canvas.DrawCircle(FluentNumber.Finite(x, nameof(x)), FluentNumber.Finite(y, nameof(y)),
            FluentNumber.NonNegative(radius, nameof(radius)), Fill(fill));
        return this;
    }

    public ShapeDrawingContext OutlineCircle(double x, double y, double radius, double width = 1) =>
        OutlineCircle(x, y, radius, null, width);

    public ShapeDrawingContext OutlineCircle(double x, double y, double radius, string? color, double width = 1)
    {
        _context.Canvas.DrawCircle(FluentNumber.Finite(x, nameof(x)), FluentNumber.Finite(y, nameof(y)),
            FluentNumber.NonNegative(radius, nameof(radius)), Stroke(color, width));
        return this;
    }

    public ShapeDrawingContext Rectangle(double x, double y, double width, double height, string? fill = null, double radius = 0)
    {
        float corner = FluentNumber.NonNegative(radius, nameof(radius));
        _context.Canvas.DrawRoundRect(Rect(x, y, width, height), corner, corner, Fill(fill));
        return this;
    }

    public ShapeDrawingContext OutlineRectangle(double x, double y, double width, double height,
        double strokeWidth = 1, double radius = 0) => OutlineRectangle(x, y, width, height, null, strokeWidth, radius);

    public ShapeDrawingContext OutlineRectangle(double x, double y, double width, double height, string? color,
        double strokeWidth = 1, double radius = 0)
    {
        float corner = FluentNumber.NonNegative(radius, nameof(radius));
        _context.Canvas.DrawRoundRect(Rect(x, y, width, height), corner, corner, Stroke(color, strokeWidth));
        return this;
    }

    public ShapeDrawingContext Polygon(params ReadOnlySpan<(double X, double Y)> points) => Polygon(null, points);

    public ShapeDrawingContext Polygon(string? fill, params ReadOnlySpan<(double X, double Y)> points)
    {
        DrawPath(points, Fill(fill), closed: true);
        return this;
    }

    public ShapeDrawingContext Polygon(ReadOnlySpan<(float X, float Y)> points) => Polygon(null, points);

    public ShapeDrawingContext Polygon(string? fill, ReadOnlySpan<(float X, float Y)> points)
    {
        DrawPath(points, Fill(fill), closed: true);
        return this;
    }

    public ShapeDrawingContext Polyline(double width, params ReadOnlySpan<(double X, double Y)> points) =>
        Polyline(null, width, points);

    public ShapeDrawingContext Polyline(string? color, double width, params ReadOnlySpan<(double X, double Y)> points)
    {
        DrawPath(points, Stroke(color, width), closed: false);
        return this;
    }

    public ShapeDrawingContext Polyline(double width, ReadOnlySpan<(float X, float Y)> points) =>
        Polyline(null, width, points);

    public ShapeDrawingContext Polyline(string? color, double width, ReadOnlySpan<(float X, float Y)> points)
    {
        DrawPath(points, Stroke(color, width), closed: false);
        return this;
    }

    private static SKRect Rect(double x, double y, double width, double height) =>
        SKRect.Create(FluentNumber.Finite(x, nameof(x)), FluentNumber.Finite(y, nameof(y)),
            FluentNumber.NonNegative(width, nameof(width)), FluentNumber.NonNegative(height, nameof(height)));

    private void DrawPath<T>(ReadOnlySpan<(T X, T Y)> points, SKPaint paint, bool closed) where T : IFloatingPointIeee754<T>
    {
        if (points.Length < (closed ? 3 : 2))
            throw new ArgumentException(closed ? "A polygon needs at least three points." : "A polyline needs at least two points.",
                nameof(points));

        using var builder = new SKPathBuilder();
        builder.MoveTo(Coordinate(points[0].X), Coordinate(points[0].Y));
        foreach (var (x, y) in points[1..])
            builder.LineTo(Coordinate(x), Coordinate(y));
        if (closed)
            builder.Close();
        using var path = builder.Detach();
        _context.Canvas.DrawPath(path, paint);

        static float Coordinate(T value) => FluentNumber.Finite(double.CreateChecked(value), nameof(points));
    }

    private SKPaint Fill(string? color)
    {
        SetColor(color);
        _paint.Style = SKPaintStyle.Fill;
        return _paint;
    }

    private SKPaint Stroke(string? color, double width)
    {
        float strokeWidth = FluentNumber.Positive(width, nameof(width));
        SetColor(color);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = strokeWidth;
        return _paint;
    }

    private void SetColor(string? color)
    {
        var value = color is null ? _color : UiColor.Parse(color);
        _paint.Color = new SKColor(value.Red, value.Green, value.Blue, value.Alpha);
    }
}
