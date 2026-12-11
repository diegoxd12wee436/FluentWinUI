using FluentWinUI.Core;
using SkiaSharp;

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

    public ShapeDrawingContext Line(float x1, float y1, float x2, float y2, float width = 1) =>
        Line(x1, y1, x2, y2, null, width);

    public ShapeDrawingContext Line(float x1, float y1, float x2, float y2, string? color, float width = 1)
    {
        _context.Canvas.DrawLine(x1, y1, x2, y2, Stroke(color, width));
        return this;
    }

    public ShapeDrawingContext Circle(float x, float y, float radius, string? fill = null)
    {
        _context.Canvas.DrawCircle(x, y, radius, Fill(fill));
        return this;
    }

    public ShapeDrawingContext OutlineCircle(float x, float y, float radius, float width = 1) =>
        OutlineCircle(x, y, radius, null, width);

    public ShapeDrawingContext OutlineCircle(float x, float y, float radius, string? color, float width = 1)
    {
        _context.Canvas.DrawCircle(x, y, radius, Stroke(color, width));
        return this;
    }

    public ShapeDrawingContext Rectangle(float x, float y, float width, float height, string? fill = null, float radius = 0)
    {
        _context.Canvas.DrawRoundRect(SKRect.Create(x, y, width, height), radius, radius, Fill(fill));
        return this;
    }

    public ShapeDrawingContext OutlineRectangle(float x, float y, float width, float height,
        float strokeWidth = 1, float radius = 0) => OutlineRectangle(x, y, width, height, null, strokeWidth, radius);

    public ShapeDrawingContext OutlineRectangle(float x, float y, float width, float height, string? color,
        float strokeWidth = 1, float radius = 0)
    {
        _context.Canvas.DrawRoundRect(SKRect.Create(x, y, width, height), radius, radius, Stroke(color, strokeWidth));
        return this;
    }

    public ShapeDrawingContext Polygon(params ReadOnlySpan<(float X, float Y)> points) => Polygon(null, points);

    public ShapeDrawingContext Polygon(string? fill, params ReadOnlySpan<(float X, float Y)> points)
    {
        DrawPath(points, Fill(fill), closed: true);
        return this;
    }

    public ShapeDrawingContext Polyline(float width, params ReadOnlySpan<(float X, float Y)> points) =>
        Polyline(null, width, points);

    public ShapeDrawingContext Polyline(string? color, float width, params ReadOnlySpan<(float X, float Y)> points)
    {
        DrawPath(points, Stroke(color, width), closed: false);
        return this;
    }

    private void DrawPath(ReadOnlySpan<(float X, float Y)> points, SKPaint paint, bool closed)
    {
        if (points.Length < (closed ? 3 : 2))
            throw new ArgumentException(closed ? "A polygon needs at least three points." : "A polyline needs at least two points.",
                nameof(points));

        using var builder = new SKPathBuilder();
        builder.MoveTo(points[0].X, points[0].Y);
        foreach (var (x, y) in points[1..])
            builder.LineTo(x, y);
        if (closed)
            builder.Close();
        using var path = builder.Detach();
        _context.Canvas.DrawPath(path, paint);
    }

    private SKPaint Fill(string? color)
    {
        SetColor(color);
        _paint.Style = SKPaintStyle.Fill;
        return _paint;
    }

    private SKPaint Stroke(string? color, float width)
    {
        if (!float.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));

        SetColor(color);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = width;
        return _paint;
    }

    private void SetColor(string? color)
    {
        var value = color is null ? _color : UiColor.Parse(color);
        _paint.Color = new SKColor(value.Red, value.Green, value.Blue, value.Alpha);
    }
}
