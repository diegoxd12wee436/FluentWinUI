using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed class SkiaRenderer : IDisposable
{
    private readonly SKTypeface _typeface = SKTypeface.FromFamilyName("Segoe UI");
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKFont _font;
    private readonly Dictionary<string, TextRun> _labels = new(StringComparer.Ordinal);
    private readonly float _baselineOffset;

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

        string label = box.Node.Text;
        if (label.Length == 0)
            return;

        if (!_labels.TryGetValue(label, out var run))
        {
            var blob = SKTextBlob.Create(label, _font);
            if (blob is null)
                return;

            run = new(blob, _font.MeasureText(label));
            _labels.Add(label, run);
        }

        float x = box.Node.IsButton ? rect.MidX - run.Width / 2 : rect.Left;
        _paint.Color = ToSkia(style.Foreground);
        canvas.Save();
        canvas.ClipRect(rect);
        canvas.DrawText(run.Blob, x, rect.Top + box.ContentHeight / 2 + _baselineOffset, _paint);
        canvas.Restore();
    }

    private static SKColor ToSkia(UiColor color) => new(color.Red, color.Green, color.Blue, color.Alpha);

    public void Dispose()
    {
        foreach (var run in _labels.Values)
            run.Blob.Dispose();

        _labels.Clear();
        _font.Dispose();
        _paint.Dispose();
        _typeface.Dispose();
    }

    private readonly record struct TextRun(SKTextBlob Blob, float Width);
}
