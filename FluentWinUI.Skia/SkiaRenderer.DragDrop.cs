using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private void DrawDragDropPreview(SKCanvas canvas, RenderScene scene)
    {
        if (scene.DragPreview is not { } preview) return;
        // Same shaper/cache as the ordinary UI; no offscreen snapshot or full-size
        // layer per gesture. Clamp a bounded badge inside the current clip.
        SKRect bounds = canvas.LocalClipBounds;
        float maxWidth = Math.Min(240, bounds.Width - 4);
        if (maxWidth <= 20 || bounds.Height < 36) return;
        using var run = GetTextRun(preview.Label, new TextStyle { Size = 13, Ellipsis = true }, maxWidth - 16, 22);
        float width = Math.Clamp(run.Measurement.Width + 16, 20, maxWidth);
        float left = Math.Clamp(preview.X + 14, bounds.Left + 2, bounds.Right - width - 2);
        float top = Math.Clamp(preview.Y + 16, bounds.Top + 2, bounds.Bottom - 34);
        var badge = SKRect.Create(left, top, width, 32);
        int saved = canvas.Save();
        try
        {
            canvas.ClipRect(bounds);
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = preview.Accepted ? new SKColor(17, 96, 65) : new SKColor(44, 50, 64);
            canvas.DrawRoundRect(badge, 7, 7, _paint);
            canvas.ClipRect(badge);
            _paint.Color = SKColors.White;
            float baseline = top + (32 - run.Measurement.Height) / 2 + run.Baseline;
            foreach (var line in run.Lines ?? [])
            {
                if (line.Blob is not null) canvas.DrawText(line.Blob, left + 8, baseline, _paint);
                baseline += run.LineHeight;
            }
        }
        finally { canvas.RestoreToCount(saved); }
    }
}
