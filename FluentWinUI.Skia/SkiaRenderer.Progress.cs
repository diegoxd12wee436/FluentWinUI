using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private void DrawAdvancedProgress(SKCanvas canvas, SKRect rect, ElementControl control,
        FluentPalette palette, TimeSpan elapsed, ProgressVisual visual)
    {
        if (rect.Width <= 0 || rect.Height <= 0 || canvas.QuickReject(rect)) return;

        var look = visual.Appearance;
        var track = ResolveProgressColor(look.Track, ThemeColor.Border, palette);
        var fill = ResolveProgressColor(look.Fill, ThemeColor.AccentButton, palette);
        var trail = ResolveProgressColor(look.TrailColor, ThemeColor.SecondaryText, palette);
        double? fraction = control.ProgressValue;
        float phase = (float)(elapsed.TotalMilliseconds % 1200 / 1200);
        float value = (float)(fraction ?? .3);
        float after = fraction is not null && look.TrailDuration != 0 ? (float)visual.TrailValue : value;
        if (control.Kind == ControlKind.ProgressBar)
            DrawAdvancedBar(canvas, rect, look, track, fill, trail, value, after, fraction is null, phase);
        else
            DrawAdvancedRing(canvas, rect, look, track, fill, trail, (float)(fraction ?? .28),
                fraction is not null ? after : .28f, fraction is null, phase);
    }

    private static SKColor ResolveProgressColor(ColorRef? color, ThemeColor fallback, FluentPalette palette) =>
        color is { } value ? ToSkia(value.Token is { } token ? palette[token] : value.Literal) : ToSkia(palette[fallback]);

    private void DrawAdvancedBar(SKCanvas canvas, SKRect rect, ProgressAppearance look,
        SKColor track, SKColor fill, SKColor trail, float value, float after, bool moving, float phase)
    {
        float length = look.Direction is ProgressDirection.TopToBottom or ProgressDirection.BottomToTop ? rect.Height : rect.Width;
        float step = length / look.Segments;
        float gap = Math.Min(look.Gap, step * .8f);
        float start = moving ? length * (1-value) * (1-Math.Abs(2*phase-1)) : 0;
        float end = Math.Min(length, start + length * value);
        float trailEnd = length * after;
        for (int i = 0; i < look.Segments; i++)
        {
            float lo = i * step + (i == 0 ? 0 : gap / 2);
            float hi = i == look.Segments-1 ? length : (i+1)*step-gap/2;
            DrawProgressBarSpan(canvas, rect, look.Direction, lo, hi, track);
            if (!moving && after > value)
                DrawProgressBarSpan(canvas, rect, look.Direction, lo, Math.Min(hi, trailEnd), trail);
            DrawProgressBarSpan(canvas, rect, look.Direction, Math.Max(lo, start), Math.Min(hi, end), fill);
        }
    }

    private void DrawProgressBarSpan(SKCanvas canvas, SKRect rect, ProgressDirection direction,
        float start, float end, SKColor color)
    {
        if (end <= start || color.Alpha == 0) return;
        SKRect segment = direction switch
        {
            ProgressDirection.RightToLeft => SKRect.Create(rect.Right-end, rect.Top, end-start, rect.Height),
            ProgressDirection.TopToBottom => SKRect.Create(rect.Left, rect.Top+start, rect.Width, end-start),
            ProgressDirection.BottomToTop => SKRect.Create(rect.Left, rect.Bottom-end, rect.Width, end-start),
            _ => SKRect.Create(rect.Left+start, rect.Top, end-start, rect.Height)
        };
        DrawFill(canvas, segment, Math.Min(segment.Width, segment.Height)/2, color);
    }

    private void DrawAdvancedRing(SKCanvas canvas, SKRect rect, ProgressAppearance look,
        SKColor track, SKColor fill, SKColor trail, float value, float after, bool moving, float phase)
    {
        float size = Math.Min(rect.Width, rect.Height);
        float stroke = Math.Min(look.Thickness ?? Math.Min(4, size / 5), size / 2);
        float diameter = size - stroke;
        if (!(diameter > 0 && stroke > 0)) return;
        var circle = SKRect.Create(rect.MidX - diameter/2, rect.MidY - diameter/2, diameter, diameter);
        float length = Math.Abs(look.Sweep), direction = Math.Sign(look.Sweep);
        float step = length / look.Segments;
        // Author gaps in DIPs, just as for a linear bar. Convert at the
        // stroke centreline; clamp to keep segments visible at small sizes.
        float gap = Math.Min(look.Gap * (360/MathF.PI) / diameter, step*.8f);
        bool full = length == 360;
        float start = moving ? full ? phase*length : length*(1-value)*(1-Math.Abs(2*phase-1)) : 0;
        float end = Math.Min(length, start + length*value);
        float wrap = moving && full ? Math.Max(0, start+length*value-length) : 0;
        float trailEnd = length*after;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = stroke;
        _paint.StrokeCap = look.Segments == 1 ? SKStrokeCap.Round : SKStrokeCap.Butt;
        try
        {
            if (look.Segments == 1 && full && moving)
            {
                DrawProgressArc(canvas, circle, look.Start, direction, 0, length, track);
                DrawProgressArc(canvas, circle, look.Start, direction, start, start+length*value, fill);
                return;
            }
            for (int i=0; i<look.Segments; i++)
            {
                float lo = i*step + (look.Segments == 1 || (!full && i==0) ? 0 : gap/2);
                float hi = (i==look.Segments-1 ? length : (i+1)*step) -
                    (look.Segments == 1 || (!full && i==look.Segments-1) ? 0 : gap/2);
                DrawProgressArc(canvas, circle, look.Start, direction, lo, hi, track);
                if (!moving && after > value)
                    DrawProgressArc(canvas, circle, look.Start, direction, lo, Math.Min(hi,trailEnd), trail);
                DrawProgressArc(canvas, circle, look.Start, direction, Math.Max(lo,start), Math.Min(hi,end), fill);
                if (wrap > 0) DrawProgressArc(canvas, circle, look.Start,direction,lo,Math.Min(hi,wrap),fill);
            }
        }
        finally
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.StrokeWidth = 1;
            _paint.StrokeCap = SKStrokeCap.Butt;
        }
    }

    private void DrawProgressArc(SKCanvas canvas, SKRect circle, float origin, float direction,
        float from, float to, SKColor color)
    {
        if (to <= from || color.Alpha == 0) return;
        _paint.Color = color;
        if (to-from >= 360) canvas.DrawOval(circle, _paint);
        else canvas.DrawArc(circle, origin+direction*from, direction*(to-from), false, _paint);
    }
}
