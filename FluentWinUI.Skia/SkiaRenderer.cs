using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer : ITextMeasurer, IDisposable
{
    private readonly SKPaint _paint = new() { IsAntialias = true };

    public void Draw(SKCanvas canvas, RenderScene scene)
    {
        foreach (ref readonly var box in scene.Boxes)
        {
            if (box.Bounds.Width <= 0 || box.Bounds.Height <= 0)
                continue;

            if (box.ClipBounds is { } clip)
            {
                if (clip.Width <= 0 || clip.Height <= 0)
                    continue;

                canvas.Save();
                canvas.ClipRect(SKRect.Create(clip.X, clip.Y, clip.Width, clip.Height));
            }

            DrawBox(canvas, box, scene.GetVisualState(box.Node));
            if (box.ClipBounds is not null)
                canvas.Restore();
        }
    }

    private void DrawBox(SKCanvas canvas, in LayoutBox box, ElementVisualState state)
    {
        var style = box.Node.Style;
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var imageDeviceBounds = style.Image is null ? default : canvas.TotalMatrix.MapRect(rect);
        float scale = (float)(1 + ((double)style.HoverScale - 1) * state.Hover);
        bool scaled = float.IsFinite(scale) && scale > 0 && scale != 1;
        if (scaled)
        {
            canvas.Save();
            canvas.Scale(scale, scale, rect.MidX, rect.MidY);
        }

        DrawEffects(canvas, rect, style, state, imageDeviceBounds);
        var content = box.ContentBounds;
        if (content.Width > 0 && content.Height > 0)
            DrawLabel(canvas, box, SKRect.Create(content.X, content.Y, content.Width, content.Height));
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
        DisposeTextResources();
        DisposeImages();
        DisposeEffects();
        _paint.Dispose();
    }
}
