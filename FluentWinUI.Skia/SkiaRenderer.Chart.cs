using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Bounded glyph/advance cache. An ordinary chart needs fewer than a hundred entries.
    // The renderer owns native blobs and releases them on eviction/disposal.
    private readonly LruCache<string, ChartLabel> _chartLabels = new(512, static label => label.Blob?.Dispose());
    private readonly record struct ChartLabel(float Width, SKTextBlob? Blob);

    private ChartLabel GetChartLabel(string text)
    {
        if (_chartLabels.TryGetValue(text, out var cached)) return cached;
        // Match normal UI typography/fallback (Segoe UI on Windows; configured fallback elsewhere).
        // SKTypeface.Default can be an empty face in a headless environment.
        var font = GetFont(new TextStyle { Size = 11 }).Font;
        var label = new ChartLabel(font.MeasureText(text.AsSpan()),
            text.Length == 0 ? null : SKTextBlob.Create(text.AsSpan(), font));
        _chartLabels.Add(text, label);
        return label;
    }

    private void DrawChartLabel(SKCanvas canvas, ChartLabel label, float x, float y, SKColor color)
    {
        if (label.Blob is not { } blob) return;
        var paint = ShapePaint;
        paint.Color = color;
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawText(blob, x, y, paint);
    }

    private void DrawChart(SkiaDrawingContext context, ChartDrawing chart)
    {
        var canvas = context.Canvas;
        float width = context.Width, height = context.Height;
        if (!float.IsFinite(width) || !float.IsFinite(height) || width <= 0 || height <= 0)
            return;
        var palette = context.Palette;
        var axisColor = ToSkia(palette[ThemeColor.SecondaryText]);
        if (chart.Values.Length == 0)
        {
            DrawChartLabel(canvas, GetChartLabel("Sin datos"), 6, Math.Min(height - 1, 16), axisColor);
            return;
        }

        // Default space for labels derives from the actual font, not a hard-coded number of digits.
        float labelWidth = 0;
        foreach (string label in chart.TickLabels)
            if (label.Length > 0)
                labelWidth = Math.Max(labelWidth, GetChartLabel(label).Width);
        var marks = chart.EffectiveMarks;
        // A bar is centered on its datum, so reserve half of its width beyond the
        // first/last centers. Numeric labels stay outside that bar allowance.
        float reserveBar = (marks & ChartMarks.Bars) == 0 ? 0 :
            chart.BarWidth == 0 ? 12 : Math.Min(chart.BarWidth * .5f, width * .25f);
        // High precision labels can be long on narrow canvases. Suppress them
        // when the automatic margins would consume the plot, rather than
        // erasing the actual data or painting misleading clipped numbers.
        bool numericLabels = chart.Insets is not null ||
            labelWidth + reserveBar + 6 + Math.Max(12, reserveBar + 6) + 12 <= width;
        if (!numericLabels) labelWidth = 0;
        var inset = chart.Insets ?? new ChartInsets(
            Math.Max(12, labelWidth + reserveBar + 6),
            chart.AxisLabels ? 9 : 6, Math.Max(12, reserveBar + 6),
            chart.AxisLabels && chart.CategoryLabels.Length > 0 ? 19 : 6);

        double left = inset.Left, right = width - (double)inset.Right;
        double top = inset.Top, bottom = height - (double)inset.Bottom;
        if (right <= left || bottom <= top) return;
        double plotWidth = right - left, plotHeight = bottom - top;
        int count = chart.Values.Length;
        double step = count == 1 ? plotWidth : plotWidth / (count - 1);
        // Keep narrow bars legible and avoid huge geometry when only one value is present.
        double barWidth = chart.BarWidth == 0 ? Math.Min(24, step * .65) : Math.Min(chart.BarWidth, plotWidth);
        var paint = ShapePaint;
        var grid = ToSkia(chart.GridColor ?? palette[ThemeColor.Border]);
        var bar = ToSkia(chart.BarColor ?? palette[ThemeColor.AccentButton]);
        var line = ToSkia(chart.LineColor ?? palette[ThemeColor.AccentText]);
        var point = ToSkia(chart.PointColor ?? palette[ThemeColor.AccentText]);

        double X(int i) => count == 1 ? (left + right) * .5 : left + i * step;
        double Y(double value) => top + plotHeight * (1d - chart.Normalize(value));
        double baseline = Y(0);

        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1;
        paint.Color = grid;
        double gridLeft = chart.GridInset ?? (float)left;
        double gridRight = chart.GridInset is { } gridInset ? width - (double)gridInset : right;
        if (gridRight > gridLeft)
        {
            for (int i = 0; i < chart.GridLines; i++)
            {
                double y = chart.GridLines == 1 ? bottom : top + i * plotHeight / (chart.GridLines - 1);
                canvas.DrawLine((float)gridLeft, (float)y, (float)gridRight, (float)y, paint);
            }
        }

        // Match the original graph's layering when requested; default puts the whole line above its bars.
        if (chart.Order == PlotOrder.ByPoint)
            for (int i = 0; i < count; i++)
            {
                if ((marks & ChartMarks.Bars) != 0) DrawBar(i);
                if ((marks & ChartMarks.Line) != 0) DrawLine(i);
                if ((marks & ChartMarks.Points) != 0) DrawPoint(i);
            }
        else
        {
            if ((marks & ChartMarks.Bars) != 0) for (int i = 0; i < count; i++) DrawBar(i);
            if ((marks & ChartMarks.Line) != 0) for (int i = 0; i < count; i++) DrawLine(i);
            if ((marks & ChartMarks.Points) != 0) for (int i = 0; i < count; i++) DrawPoint(i);
        }

        if (chart.AxisLabels)
        {
            double axisRight = left - ((marks & ChartMarks.Bars) == 0 ? 0 : barWidth * .5) - 4;
            float lastY = float.NegativeInfinity;
            for (int i = 0; numericLabels && i < chart.TickLabels.Length; i++)
            {
                if (chart.TickLabels[i].Length == 0) continue;
                var label = GetChartLabel(chart.TickLabels[i]);
                float y = (float)(chart.TickLabels.Length == 1 ? bottom : top + i * plotHeight / (chart.TickLabels.Length - 1));
                float drawY = Math.Clamp(y + 4, 1, Math.Max(1,height - 1));
                if (drawY - lastY < 12) continue;
                float labelX = Math.Max(1, (float)axisRight - label.Width);
                DrawChartLabel(canvas, label, labelX, drawY, axisColor);
                lastY = drawY;
            }

            // Skip category labels which would collide. Geometry/data are never discarded.
            double lastRight = double.NegativeInfinity;
            int labels = chart.CategoryLabels.Length;
            // At most 32 candidate labels per frame, regardless of data count. This also bounds cold glyph work.
            int stride = labels == 0 ? 1 : (labels - 1) / 32 + 1;
            for (long index = 0; index < labels; index += stride)
            {
                int i = (int)index;
                var label = GetChartLabel(chart.CategoryLabels[i]);
                double x = Math.Clamp(X(i) - label.Width * .5, 1, Math.Max(1, width - label.Width - 1));
                if (x < lastRight + 4) continue;
                DrawChartLabel(canvas, label, (float)x, Math.Min(height - 1, (float)bottom + 14), axisColor);
                lastRight = x + label.Width;
            }
        }

        // Local functions are invoked directly (not converted into delegates), so the hot path has no closure allocation.
        void DrawBar(int i)
        {
            double x = X(i), y = Y(chart.Values[i]);
            double y0 = Math.Min(y, baseline), y1 = Math.Max(y, baseline);
            if (y1 <= y0 || barWidth <= 0) return;
            var rect = new SKRect((float)(x-barWidth*.5), (float)y0, (float)(x+barWidth*.5), (float)y1);
            if (rect.IsEmpty) return;
            if (chart.BarGradient is { } gradient && !palette.IsHighContrast)
                ShapeGradient(canvas, rect, chart.BarRadius, gradient);
            else
            {
                paint.Color = bar;
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawRoundRect(rect, chart.BarRadius, chart.BarRadius, paint);
            }
        }
        void DrawLine(int i)
        {
            if (i == 0)
            {
                // A singleton line has no segment. Represent it with a marker
                // drawn in its own paint order and styled by the line, rather
                // than overriding explicit Points or borrowing their style.
                if (count == 1 && (marks & ChartMarks.Points) == 0)
                {
                    paint.Color = line;
                    paint.Style = SKPaintStyle.Fill;
                    canvas.DrawCircle((float)X(i), (float)Y(chart.Values[i]), chart.LineWidth * .5f, paint);
                }
                return;
            }
            paint.Color = line;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = chart.LineWidth;
            canvas.DrawLine((float)X(i-1), (float)Y(chart.Values[i-1]),
                (float)X(i), (float)Y(chart.Values[i]), paint);
        }
        void DrawPoint(int i)
        {
            if (chart.PointRadius <= 0) return;
            paint.Color = point;
            paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle((float)X(i), (float)Y(chart.Values[i]), chart.PointRadius, paint);
        }
    }
}
