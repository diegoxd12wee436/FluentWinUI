using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly SKFont _font;
    private readonly Dictionary<string, TextRun> _labels = new(StringComparer.Ordinal);
    private readonly float _baselineOffset;

    private void DrawLabel(SKCanvas canvas, in LayoutBox box, SKRect rect)
    {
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
        _paint.Color = ToSkia(box.Node.Style.Foreground);
        canvas.Save();
        canvas.ClipRect(rect);
        canvas.DrawText(run.Blob, x, rect.Top + box.ContentHeight / 2 + _baselineOffset, _paint);
        canvas.Restore();
    }

    private void DisposeLabels()
    {
        foreach (var run in _labels.Values)
            run.Blob.Dispose();

        _labels.Clear();
    }

    private readonly record struct TextRun(SKTextBlob Blob, float Width);
}
