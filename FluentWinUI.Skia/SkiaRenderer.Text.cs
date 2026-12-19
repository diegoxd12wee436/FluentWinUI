using System.Diagnostics;
using System.Globalization;
using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly LruCache<FontKey, SKFont> _fonts = new(64, static font => font.Dispose());
    private readonly LruCache<(string Label, TextStyle Style), TextRun> _labels = new(512, DisposeTextRun);

    public int CachedTextRunCount => _labels.Count;
    public int CachedFontCount => _fonts.Count;

    public TextMeasurement MeasureText(string text, TextStyle style) =>
        text.Length == 0 ? default : GetTextRun(text, style).Measurement;

    private void DrawLabel(SKCanvas canvas, in LayoutBox box, SKRect rect, ElementStyle style)
    {
        string label = box.Node.DisplayText;
        if ((label.Length == 0 && style.Icon is null) || canvas.QuickReject(rect))
            return;

        var run = label.Length == 0 ? default : GetTextRun(label, style.Typography);
        float baseline = rect.Top + (rect.Height - run.Measurement.Height) / 2 + run.Baseline;
        float inset = box.Node.IsButton ? Math.Min(12, rect.Width / 2) : 0;
        var alignment = style.TextAlignment == TextAlignment.Auto
            ? (box.Node.IsButton ? TextAlignment.Center : TextAlignment.Left)
            : style.TextAlignment;

        canvas.Save();
        canvas.ClipRect(rect);
        if (style.Icon is { } icon)
        {
            float available = rect.Width - inset * 2;
            float size = Math.Min(icon.Size, Math.Min(rect.Height, available));
            float reserve = size + Math.Min(label.Length == 0 ? 0 : icon.Gap, Math.Max(0, available - size));
            float width = Math.Min(available, run.Measurement.Width + reserve);
            float x = alignment switch
            {
                TextAlignment.Center => rect.MidX - width / 2,
                TextAlignment.Right => rect.Right - inset - width,
                _ => rect.Left + inset
            };
            if (size > 0)
            {
                var target = SKRect.Create(x, rect.MidY - size / 2, size, size);
                var iconStyle = style with { Image = icon.Source, Radius = 0, CornerRadii = null };
                if (DrawImage(canvas, target, canvas.TotalMatrix.MapRect(target), iconStyle, 0))
                {
                    rect.Left = x + reserve;
                    rect.Right = x + width;
                    inset = 0;
                    alignment = TextAlignment.Left;
                    canvas.ClipRect(rect);
                }
            }
        }

        _paint.Color = ToSkia(style.Foreground);
        foreach (var line in run.Lines ?? [])
        {
            float x = alignment switch
            {
                TextAlignment.Center => rect.MidX - line.Width / 2,
                TextAlignment.Right => rect.Right - inset - line.Width,
                _ => rect.Left + inset
            };
            if (line.Blob is not null)
                canvas.DrawText(line.Blob, x, baseline, _paint);

            baseline += run.LineHeight;
        }

        canvas.Restore();
    }

    private TextRun GetTextRun(string text, TextStyle style)
    {
        if (style.Size == 0)
            style = new TextStyle();

        var key = (text, style);
        if (_labels.TryGetValue(key, out var cached))
            return cached;

        var font = GetFont(style);
        var metrics = font.Metrics;
        float inkHeight = metrics.Descent - metrics.Ascent;
        float lineHeight = style.LineHeight ?? font.Spacing;
        float firstLineHeight = Math.Max(inkHeight, lineHeight);
        float baseline = (firstLineHeight - inkHeight) / 2 - metrics.Ascent;
        int count = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
            count++;

        var lines = new TextLine[count];
        int index = 0;
        float width = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var run = CreateLine(line, font, style.LetterSpacing);
            width = Math.Max(width, run.Width);
            lines[index++] = run;
        }

        var measurement = new TextMeasurement(width, firstLineHeight + (lines.Length - 1) * lineHeight);
        var result = new TextRun(lines, measurement, baseline, lineHeight);
        _labels.Add(key, result);
        return result;
    }

    private static TextLine CreateLine(ReadOnlySpan<char> line, SKFont font, float spacing)
    {
        if (line.IsEmpty)
            return default;

        float width = font.MeasureText(line);
        if (spacing == 0)
            return new(SKTextBlob.Create(line, font), width);

        var positions = font.GetGlyphPositions(line);
        float offset = 0;
        int glyph = 0;
        int textOffset = 0;
        while (textOffset < line.Length)
        {
            var remaining = line[textOffset..];
            int length = StringInfo.GetNextTextElementLength(remaining);
            int glyphEnd = Math.Min(positions.Length, glyph + font.CountGlyphs(remaining[..length]));
            for (; glyph < glyphEnd; glyph++)
                positions[glyph].X += offset;

            textOffset += length;
            if (textOffset < line.Length)
                offset += spacing;
        }

        return new(SKTextBlob.CreatePositioned(line, font, positions), Math.Max(0, width + offset));
    }

    private SKFont GetFont(TextStyle style)
    {
        var key = new FontKey(style.Family, style.FontPath, style.FaceIndex, style.Size, style.Weight, style.Italic);
        if (_fonts.TryGetValue(key, out var cached))
            return cached;

        using var fileFace = key.Path is null ? null : SKTypeface.FromFile(key.Path, key.FaceIndex);
        if (key.Path is not null && fileFace is null)
            Trace.TraceWarning("FluentWinUI could not read font '{0}'. Using '{1}' instead.", key.Path, key.Family);

        using var familyFace = fileFace is null
            ? SKTypeface.FromFamilyName(key.Family, (int)key.Weight, (int)SKFontStyleWidth.Normal,
                key.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright)
            : null;
        using var weightedFace = fileFace is null ? null : ApplyFileFontWeight(fileFace, key);
        var face = weightedFace ?? fileFace ?? familyFace ?? SKTypeface.Default;
        var font = new SKFont(face, key.Size)
        {
            Edging = SKFontEdging.Antialias,
            Embolden = weightedFace is null && fileFace is not null &&
                key.Weight >= TextWeight.Bold && face.FontWeight < (int)TextWeight.Bold,
            SkewX = fileFace is not null && key.Italic && face.FontSlant == SKFontStyleSlant.Upright ? -.2f : 0
        };
        _fonts.Add(key, font);
        return font;
    }

    private static SKTypeface? ApplyFileFontWeight(SKTypeface face, FontKey key)
    {
        var weightTag = new SKFourByteTag('w', 'g', 'h', 't');
        foreach (var axis in face.VariationDesignParameters)
        {
            if (axis.Tag != weightTag)
                continue;

            float weight = Math.Clamp((int)key.Weight, axis.Min, axis.Max);
            Span<SKFontVariationPositionCoordinate> coordinates = stackalloc SKFontVariationPositionCoordinate[1];
            coordinates[0] = new() { Axis = weightTag, Value = weight };
            var weightedFace = face.Clone(new SKFontArguments
            {
                CollectionIndex = key.FaceIndex,
                VariationDesignPosition = coordinates
            });
            return ReferenceEquals(weightedFace, face) ? null : weightedFace;
        }

        return null;
    }

    private static void DisposeTextRun(TextRun run)
    {
        foreach (var line in run.Lines)
            line.Blob?.Dispose();
    }

    private void DisposeTextResources()
    {
        _labels.Clear();
        _fonts.Clear();
    }

    private readonly record struct FontKey(string Family, string? Path, int FaceIndex, float Size, TextWeight Weight,
        bool Italic);

    private readonly record struct TextLine(SKTextBlob? Blob, float Width);
    private readonly record struct TextRun(TextLine[] Lines, TextMeasurement Measurement, float Baseline, float LineHeight);
}
