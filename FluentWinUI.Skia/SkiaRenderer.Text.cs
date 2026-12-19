using System.Diagnostics;
using System.Globalization;
using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly LruCache<FontKey, SKFont> _fonts = new(64, static font => font.Dispose());
    private readonly LruCache<(string Label, TextStyle Style, float Width, float Height), TextRun> _labels =
        new(512, DisposeTextRun);
    // Keep only the lookup key, never a second reference to an evictable native blob.
    private readonly LruCache<(string, TextStyle, float), FitRange> _fits = new(128);
    private readonly List<TextLine> _lineBuffer = [];

    public int CachedTextRunCount => _labels.Count;
    long? ITextMeasurer.MeasurementVersion => 0;
    public int CachedFontCount => _fonts.Count;

    public TextMeasurement MeasureText(string text, TextStyle style) =>
        text.Length == 0 ? default : GetTextRun(text, style).Measurement;

    public TextMeasurement MeasureText(string text, TextStyle style, float maxWidth, float maxHeight) =>
        text.Length == 0 ? default : GetTextRun(text, style, maxWidth, maxHeight).Measurement;

    private void DrawLabel(SKCanvas canvas, in LayoutBox box, SKRect rect, ElementStyle style)
    {
        string label = box.Node.DisplayText;
        if ((label.Length == 0 && style.Icon is null) || canvas.QuickReject(rect))
            return;

        float inset = box.Node.IsButton ? Math.Min(12, rect.Width / 2) : 0;
        float available = rect.Width - inset * 2;
        float iconSize = style.Icon is { } glyph ? Math.Min(glyph.Size, Math.Min(rect.Height, available)) : 0;
        float reserve = style.Icon is { } icon && label.Length > 0
            ? iconSize + Math.Min(icon.Gap, Math.Max(0, available - iconSize))
            : iconSize;
        var run = label.Length == 0 ? default : GetTextRun(label, style.Typography, available - reserve, rect.Height);
        float baseline = rect.Top + (rect.Height - run.Measurement.Height) / 2 + run.Baseline;
        var alignment = style.TextAlignment == TextAlignment.Auto
            ? (box.Node.IsButton ? TextAlignment.Center : TextAlignment.Left)
            : style.TextAlignment;

        canvas.Save();
        canvas.ClipRect(rect);
        if (style.Icon is { } image && iconSize > 0)
        {
            float width = Math.Min(available, run.Measurement.Width + reserve);
            float x = alignment switch
            {
                TextAlignment.Center => rect.MidX - width / 2,
                TextAlignment.Right => rect.Right - inset - width,
                _ => rect.Left + inset
            };
            var target = SKRect.Create(x, rect.MidY - iconSize / 2, iconSize, iconSize);
            var iconStyle = style with { Image = image.Source, Radius = 0, CornerRadii = null };
            if (DrawImage(canvas, target, canvas.TotalMatrix.MapRect(target), iconStyle, 0))
            {
                rect.Left = x + reserve;
                rect.Right = x + width;
                inset = 0;
                alignment = TextAlignment.Left;
                canvas.ClipRect(rect);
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

    private TextRun GetTextRun(string text, TextStyle style,
        float maxWidth = float.PositiveInfinity, float maxHeight = float.PositiveInfinity)
    {
        if (style.Size == 0)
            style = new TextStyle();

        if (!style.Wrap && !style.Ellipsis)
            maxWidth = maxHeight = float.PositiveInfinity;
        if (!(maxWidth > 0) || !(maxHeight > 0))
            return default;

        var key = (text, style, maxWidth, maxHeight);
        if (TryGetRun(text, style, maxWidth, maxHeight, out var cached))
            return cached;

        if (float.IsFinite(maxHeight) && TryGetRun(text, style, maxWidth, float.PositiveInfinity, out cached) &&
            cached.Measurement.Height <= maxHeight)
            return cached;

        var font = GetFont(style);
        var metrics = font.Metrics;
        float inkHeight = metrics.Descent - metrics.Ascent;
        float lineHeight = style.LineHeight ?? font.Spacing;
        float firstLineHeight = Math.Max(inkHeight, lineHeight);
        float baseline = (firstLineHeight - inkHeight) / 2 - metrics.Ascent;
        int lineLimit = (int)Math.Clamp(1 + Math.Floor(((double)maxHeight - firstLineHeight) / lineHeight), 1, int.MaxValue);
        var lines = float.IsFinite(maxWidth) || float.IsFinite(maxHeight)
            ? CreateFittedLines(text, style, font, maxWidth, maxHeight, lineLimit)
            : CreateLines(text, font, style.LetterSpacing);
        float width = 0;
        foreach (var line in lines)
            width = Math.Max(width, line.Width);

        var measurement = new TextMeasurement(width, firstLineHeight + (lines.Length - 1) * lineHeight);
        var result = new TextRun(lines, measurement, baseline, lineHeight);
        _labels.Add(key, result);
        return result;
    }

    private static TextLine[] CreateLines(string text, SKFont font, float spacing)
    {
        int count = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
            count++;

        var lines = new TextLine[count];
        int index = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
            lines[index++] = CreateLine(line, font, spacing);
        return lines;
    }

    private bool TryGetRun(string text, TextStyle style, float width, float height, out TextRun run)
    {
        if (_labels.TryGetValue((text, style, width, height), out run))
            return true;
        return float.IsFinite(width) && _fits.TryGetValue((text, style, height), out var fit) &&
            fit.Contains(width, style.LetterSpacing) && _labels.TryGetValue((text, style, fit.Width, height), out run);
    }

    // A fit remains identical until one of the comparisons in FittingPrefix changes.
    // Track the marker separately to reproduce the exact float subtraction at boundaries.
    private sealed class FitRange
    {
        public float Width;
        public double Min, Max, PrefixMin, PrefixMax;
        public float Marker;

        public bool Contains(float width, float spacing)
        {
            float prefix = width - Marker - spacing;
            return width >= Min && width < Max && prefix >= PrefixMin && prefix < PrefixMax;
        }
    }

    private TextLine[] CreateFittedLines(string text, TextStyle style, SKFont font, float width, float height, int limit)
    {
        var key = (text, style, height);
        if (!_fits.TryGetValue(key, out var range))
            _fits.Add(key, range = new());
        range.Width = width;
        range.Min = range.PrefixMin = double.NegativeInfinity;
        range.Max = range.PrefixMax = double.PositiveInfinity;
        range.Marker = 0;
        var lines = _lineBuffer;
        lines.Clear();
        var paragraphs = text.AsSpan().EnumerateLines();
        bool more = paragraphs.MoveNext();
        while (more)
        {
            var remaining = paragraphs.Current;
            more = paragraphs.MoveNext();
            do
            {
                int fit = FittingPrefix(remaining, font, style.LetterSpacing, width, ref range.Min, ref range.Max);
                int consumed = remaining.Length;
                if (style.Wrap && fit < remaining.Length)
                {
                    int wordBreak = fit;
                    while (wordBreak > 0 && !IsBreakSpace(remaining[wordBreak]))
                        wordBreak--;
                    consumed = wordBreak > 0 ? wordBreak : Math.Max(fit, StringInfo.GetNextTextElementLength(remaining));
                }

                var line = consumed < remaining.Length ? remaining[..consumed].TrimEnd() : remaining;
                remaining = remaining[consumed..];
                while (!remaining.IsEmpty && IsBreakSpace(remaining[0]))
                    remaining = remaining[1..];

                bool last = lines.Count + 1 == limit;
                if (style.Ellipsis && (line.Length > fit || (last && (more || !remaining.IsEmpty))))
                    lines.Add(CreateEllipsisLine(line, font, style.LetterSpacing, width, range));
                else
                    lines.Add(CreateLine(line, font, style.LetterSpacing));
                if (last)
                    return FinishLines();
            } while (!remaining.IsEmpty);
        }
        return FinishLines();

        TextLine[] FinishLines()
        {
            var result = lines.ToArray();
            lines.Clear();
            return result;
        }
    }

    private static bool IsBreakSpace(char value) =>
        char.IsWhiteSpace(value) && value is not ('\u00A0' or '\u2007' or '\u202F');

    private static TextLine CreateEllipsisLine(ReadOnlySpan<char> text, SKFont font, float spacing, float width, FitRange range)
    {
        const string ellipsis = "…";
        float markerWidth = range.Marker = font.MeasureText(ellipsis);
        if (markerWidth > width)
        {
            range.Max = Math.Min(range.Max, markerWidth);
            return default;
        }

        range.Min = Math.Max(range.Min, markerWidth);
        int prefix = FittingPrefix(text, font, spacing, width - markerWidth - spacing,
            ref range.PrefixMin, ref range.PrefixMax);
        return CreateLine(string.Concat(text[..prefix].TrimEnd(), ellipsis.AsSpan()), font, spacing);
    }

    private static int FittingPrefix(ReadOnlySpan<char> text, SKFont font, float spacing, float width,
        ref double min, ref double max)
    {
        double advance = 0;
        int fit = 0;
        while (fit < text.Length)
        {
            int length = StringInfo.GetNextTextElementLength(text[fit..]);
            advance += font.MeasureText(text.Slice(fit, length)) + (fit == 0 ? 0 : spacing);
            if (advance > width)
            {
                max = Math.Min(max, advance);
                break;
            }
            min = Math.Max(min, advance);
            fit += length;
        }
        return fit;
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
        _fits.Clear();
        _fonts.Clear();
    }

    private readonly record struct FontKey(string Family, string? Path, int FaceIndex, float Size, TextWeight Weight,
        bool Italic);

    private readonly record struct TextLine(SKTextBlob? Blob, float Width);
    private readonly record struct TextRun(TextLine[] Lines, TextMeasurement Measurement, float Baseline, float LineHeight);
}
