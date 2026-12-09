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
                DrawBox(canvas, box, scene.GetVisualState(box.Node));
        }
    }

    private void DrawBox(SKCanvas canvas, in LayoutBox box, ElementVisualState state)
    {
        var style = box.Node.Style;
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        float scale = (float)(1 + ((double)style.HoverScale - 1) * state.Hover);
        bool scaled = float.IsFinite(scale) && scale > 0 && scale != 1;
        if (scaled)
        {
            canvas.Save();
            canvas.Scale(scale, scale, rect.MidX, rect.MidY);
        }

        var background = GetBackground(style, state);
        if (background.Alpha > 0)
        {
            _paint.Color = background;
            canvas.DrawRoundRect(rect, style.Radius, style.Radius, _paint);
        }

        DrawLabel(canvas, box, rect);
        if (scaled)
            canvas.Restore();
    }

    private static SKColor GetBackground(ElementStyle style, ElementVisualState state)
    {
        var from = style.Background;
        var to = style.HoverBackground ?? from;
        float hover = Math.Clamp(state.Hover, 0, 1);
        float brightness = 1 - .15f * Math.Clamp(state.Press, 0, 1);
        return new SKColor(
            (byte)(Blend(from.Red, to.Red, hover) * brightness),
            (byte)(Blend(from.Green, to.Green, hover) * brightness),
            (byte)(Blend(from.Blue, to.Blue, hover) * brightness),
            (byte)Blend(from.Alpha, to.Alpha, hover));
    }

    private static float Blend(byte from, byte to, float progress) => from + (to - from) * progress;

    private static SKColor ToSkia(UiColor color) => new(color.Red, color.Green, color.Blue, color.Alpha);

    public void Dispose()
    {
        DisposeLabels();
        _font.Dispose();
        _paint.Dispose();
        _typeface.Dispose();
    }
}
