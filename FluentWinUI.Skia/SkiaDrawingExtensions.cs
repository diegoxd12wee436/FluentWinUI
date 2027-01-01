using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

/// <summary>The local drawing area in DIPs and the element's interaction state.</summary>
public readonly record struct SkiaDrawingContext(
    SKCanvas Canvas, float Width, float Height, bool IsHovered, bool IsPressed, bool IsFocused)
{
    public FluentPalette Palette { get; init; } = FluentPalette.Light;
    public UiColor Foreground { get; init; }
    public ElementVisualState Interaction { get; init; }
    /// <summary>Seconds sampled by the scene for an explicitly animated drawing. Zero for static drawings.</summary>
    public double ElapsedSeconds { get; init; }
    /// <summary>Fraction of the current Animate cycle, from zero up to (but excluding) one.</summary>
    public double Progress { get; init; }
    internal SkiaRenderer? Owner { get; init; }

    private SKPaint Fill(SKColor color)
    {
        var paint = (Owner ?? throw new InvalidOperationException("Requires a renderer drawing callback.")).ShapePaint;
        paint.Style = SKPaintStyle.Fill;
        paint.Color = color;
        return paint;
    }

    public void FillCircle(float x, float y, float radius, SKColor color) =>
        Canvas.DrawCircle(x, y, radius, Fill(color));

    public void DrawLabel(string text, float x, float baseline, float size, SKColor color)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!float.IsFinite(size) || size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        var paint = Fill(color);
        var font = Owner!.LabelFont;
        font.Size = size;
        Canvas.DrawText(text, x, baseline, SKTextAlign.Left, font, paint);
    }
}

public static class SkiaDrawingExtensions
{
    /// <summary>Binds borrowed visual layers without changing the control's action or hit area.</summary>
    public static FluentElement Layers(this FluentElement element, VisualInstance visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        return element.Draw(visual.Draw);
    }

    /// <summary>Draws fixed shapes in order using one shared hex color.</summary>
    /// <example>
    /// <code>
    /// using FluentWinUI.Core;
    /// using FluentWinUI.Skia;
    /// using static FluentWinUI.Skia.Shape;
    ///
    /// FluentElement.Design("marker").Size(90, 30)
    ///     .Shapes("#9AE9CB", Line(8, 15, 62, 15, 2), Circle(70, 15, 5))
    ///     .Apply(parent);
    /// </code>
    /// </example>
    public static FluentElement Shapes(this FluentElement element, string color, params ReadOnlySpan<Shape> shapes)
    {
        foreach (var shape in shapes)
            ArgumentNullException.ThrowIfNull(shape, nameof(shapes));

        var fixedShapes = shapes.ToArray();
        return element.Shapes(color, draw =>
        {
            foreach (var shape in fixedShapes)
                shape.Draw(draw);
        });
    }

    /// <summary>Draws shapes in local DIPs with access to the element size and interaction state.</summary>
    public static FluentElement Shapes(this FluentElement element, string color, Action<ShapeDrawingContext> draw) =>
        DrawShapes(element, UiColor.Parse(color), draw);

    /// <summary>Draws shapes using the element's resolved text color.</summary>
    public static FluentElement Shapes(this FluentElement element, Action<ShapeDrawingContext> draw) =>
        DrawShapes(element, null, draw);

    /// <summary>Draws basic shapes. Shapes without an explicit color use white.</summary>
    public static FluentElement DrawShapes(this FluentElement element, Action<ShapeDrawingContext> draw) =>
        DrawShapes(element, new UiColor(255, 255, 255), draw);

    private static FluentElement DrawShapes(FluentElement element, UiColor? color, Action<ShapeDrawingContext> draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        return element.Draw(context =>
        {
            draw(new ShapeDrawingContext(context, context.Owner!.ShapePaint, color ?? context.Foreground));
        });
    }

    /// <summary>
    /// Draws on the element after its background and before its text and children.
    /// The canvas is clipped to the element, with (0, 0) at its top-left corner in DIPs.
    /// Use the borrowed canvas only during this callback. Do not dispose it or restore its caller's state.
    /// </summary>
    public static FluentElement Draw(this FluentElement element, Action<SkiaDrawingContext> draw)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(draw);
        element.Drawing = draw;
        return element;
    }
}
