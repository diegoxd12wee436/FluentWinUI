using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer : IDisposable
{
    private readonly SKTypeface _typeface = SKTypeface.FromFamilyName("Segoe UI");
    private readonly SKPaint _paint = new() { IsAntialias = true };

    public SkiaRenderer()
    {
        _font = new SKFont(_typeface, 15) { Edging = SKFontEdging.Antialias };
        var metrics = _font.Metrics;
        _baselineOffset = -(metrics.Ascent + metrics.Descent) / 2;
    }

    public void Draw(SKCanvas canvas, RenderScene scene)
    {
        foreach (ref readonly var box in scene.Boxes)
        {
            if (box.Bounds.Width > 0 && box.Bounds.Height > 0)
                DrawBox(canvas, box, scene.Hovered == box.Node, scene.Pressed == box.Node);
        }
    }

    private void DrawBox(SKCanvas canvas, in LayoutBox box, bool hovered, bool pressed)
    {
        var style = box.Node.Style;
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var background = hovered ? style.HoverBackground ?? style.Background : style.Background;
        if (background.Alpha > 0)
        {
            _paint.Color = pressed && hovered
                ? new SKColor((byte)(background.Red * .85f), (byte)(background.Green * .85f),
                    (byte)(background.Blue * .85f), background.Alpha)
                : ToSkia(background);
            canvas.DrawRoundRect(rect, style.Radius, style.Radius, _paint);
        }

        DrawLabel(canvas, box, rect);
    }

    private static SKColor ToSkia(UiColor color) => new(color.Red, color.Green, color.Blue, color.Alpha);

    public void Dispose()
    {
        DisposeLabels();
        _font.Dispose();
        _paint.Dispose();
        _typeface.Dispose();
    }
}
