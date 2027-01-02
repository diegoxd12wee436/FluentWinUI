using System.Diagnostics;
using System.Globalization;
using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Bounds are conservative storage estimates, not native heap measurements.
    // Large documents are laid out/rendered once per request without retaining
    // the text, fit key, line arrays or native blobs in the drawing cache.
    private const int MaxCachedTextUnits = 4096;
    private const long TextRunBudget = 4 * 1024 * 1024;
    private const long TextFitBudget = 512 * 1024;
    private readonly LruCache<FontKey, FontData> _fonts;
    private readonly LruCache<(string Label, TextStyle Style, float Width, float Height), TextRun> _labels;
    // Keep only the lookup key, never a second reference to an evictable native blob.
    private readonly LruCache<(string, TextStyle, float), FitRange> _fits;
    private readonly List<TextLine> _lineBuffer = [];

    // Reuse only evicted storage, at most one array per common line count.
    private readonly TextLine[]?[] _spares = new TextLine[33][];
    private FitRange? _spareFit;

    public SkiaRenderer()
    {
        _fonts = new(64, DisposeFont);
        _labels = new(512, DisposeTextRun, maxWeight: TextRunBudget, getWeight: static run => run.Weight);
        _fits = new(128, fit => _spareFit = fit, maxWeight: TextFitBudget, getWeight: static fit => fit.Weight);
    }

    public int CachedTextRunCount => _labels.Count;
    /// <summary>Estimated run and fit storage. Does not measure native heap or font cache bytes.</summary>
    public long EstimatedTextCacheBytes => _labels.Weight + _fits.Weight;
    long? ITextMeasurer.MeasurementVersion => 0;
    public int CachedFontCount => _fonts.Count;

    public TextMeasurement MeasureText(string text, TextStyle style) =>
        MeasureText(text, style, float.PositiveInfinity, float.PositiveInfinity);

    public TextMeasurement MeasureText(string text, TextStyle style, float maxWidth, float maxHeight)
    {
        if (text.Length == 0) return default;
        using var run = MeasureRun(text, style, maxWidth, maxHeight);
        return run.Measurement;
    }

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
        using var run = label.Length == 0 ? default : GetTextRun(label, style.Typography, available - reserve, rect.Height);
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
        var run = MeasureRun(text, style, maxWidth, maxHeight);
        if (run.Lines is not { Length: > 0 } lines || lines[0].Ready)
            return run;

        // The cache or the temporary run owns blobs. A font may already have
        // been evicted since measurement.
        try
        {
            var font = GetFont(style.Size == 0 ? new TextStyle() : style).Font;
            foreach (ref var line in lines.AsSpan())
            {
                if (line.Blob is null)
                    line.Blob = CreateBlob(text.AsSpan(line.Start, line.Length), line.Ellipsis, font, style.LetterSpacing);
            }
            lines[0].Ready = true;
            return run;
        }
        catch
        {
            run.Dispose();
            throw;
        }
    }

    private TextRun MeasureRun(string text, TextStyle style,
        float maxWidth = float.PositiveInfinity, float maxHeight = float.PositiveInfinity)
    {
        if (style.Size == 0)
            style = new TextStyle();

        if (!style.Wrap && !style.Ellipsis)
            maxWidth = maxHeight = float.PositiveInfinity;
        if (!(maxWidth > 0) || !(maxHeight > 0))
            return default;

        bool cache = text.Length <= MaxCachedTextUnits;
        if (cache && TryGetRun(text, style, maxWidth, maxHeight, out var cached))
            return cached;

        if (cache && float.IsFinite(maxHeight) && TryGetRun(text, style, maxWidth, float.PositiveInfinity, out cached) &&
            cached.Measurement.Height <= maxHeight)
            return cached;

        AgeShaper();
        var font = GetFont(style);
        float inkHeight = font.Metrics.Descent - font.Metrics.Ascent;
        float lineHeight = style.LineHeight ?? font.Spacing;
        float firstLineHeight = Math.Max(inkHeight, lineHeight);
        float baseline = (firstLineHeight - inkHeight) / 2 - font.Metrics.Ascent;
        int lineLimit = (int)Math.Clamp(1 + Math.Floor(((double)maxHeight - firstLineHeight) / lineHeight), 1, int.MaxValue);
        TextLine[] lines;
        if (!float.IsFinite(maxWidth) && !float.IsFinite(maxHeight))
            lines = CreateLines(text, font, style, ref baseline, ref firstLineHeight, ref lineHeight);
        else if (!TryFitInternational(text, style, font.Font, maxWidth, maxHeight,
            ref baseline, ref firstLineHeight, ref lineHeight, out lines))
            lines = CreateFittedLines(text, style, font, maxWidth, maxHeight, lineLimit, cache);
        float width = 0;
        foreach (var line in lines)
            width = Math.Max(width, line.Width);

        var measurement = new TextMeasurement(width, firstLineHeight + (lines.Length - 1) * lineHeight);
        // UTF-16 key, possible glyph runs and a conservative per-line overhead.
        // Include the full source even if ellipsized into a short visual result.
        long weight = 128L + 16L * text.Length + 128L * lines.Length;
        int cacheWeight = cache && weight <= TextRunBudget ? (int)weight : -1;
        var result = new TextRun(lines, measurement, baseline, lineHeight, cacheWeight);
        if (!result.Temporary)
            _labels.Add((text, style, maxWidth, maxHeight), result);
        return result;
    }

    private TextLine[] CreateLines(string text, FontData font, TextStyle style, ref float baseline, ref float firstLineHeight, ref float lineHeight)
    {
        int count = 0;
        foreach (var _ in text.AsSpan().EnumerateLines())
            count++;

        var lines = RentLines(count);
        int index = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (TryCreateInternationalLine(text, line, font.Font, style, out var shaped, out var metrics))
            {
                // Shared line metrics accommodate the fallback font when a
                // different face has taller ink than the requested font.
                float ascent = Math.Max(baseline, -metrics.Ascent);
                float descent = Math.Max(firstLineHeight - baseline, metrics.Descent);
                baseline = ascent;
                firstLineHeight = ascent + descent;
                if (style.LineHeight is null)
                    lineHeight = Math.Max(lineHeight, firstLineHeight);
                lines[index++] = shaped;
            }
            else
                lines[index++] = MeasureLine(text, line, font.Font, style.LetterSpacing);
        }
        return lines;
    }

    private TextLine[] RentLines(int count)
    {
        if (count >= _spares.Length || _spares[count] is not { } lines)
            return new TextLine[count];
        _spares[count] = null;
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
        public int Weight;
        public double Min, Max, PrefixMin, PrefixMax;
        public float Marker;
        public bool ExactWidthOnly;

        public bool Contains(float width, float spacing)
        {
            if (ExactWidthOnly) return width == Width;
            float prefix = width - Marker - spacing;
            return width >= Min && width < Max && prefix >= PrefixMin && prefix < PrefixMax;
        }
    }

    private TextLine[] CreateFittedLines(string text, TextStyle style, FontData font, float width, float height, int limit, bool cache)
    {
        var key = (text, style, height);
        FitRange range;
        if (!cache)
            range = new();
        else if (!_fits.TryGetValue(key, out range!))
        {
            range = _spareFit ?? new();
            _spareFit = null;
            range.Weight = 128 + 2 * text.Length;
            _fits.Add(key, range);
        }
        // A fallback run (e.g. a font without a truncation marker) can become
        // shapeable at a different width. Its unshaped fit interval is not transferable.
        var script = System.Text.Ascii.IsValid(text) ? InternationalScript.None : GetInternationalScript(text);
        range.ExactWidthOnly = script != InternationalScript.None &&
            (script != InternationalScript.EastAsian ||
                style.LetterSpacing == 0 && !HasGlyphCoverage(font.Font, text, out _));
        range.Width = width;
        range.Min = range.PrefixMin = double.NegativeInfinity;
        range.Max = range.PrefixMax = double.PositiveInfinity;
        range.Marker = 0;
        var lines = cache ? _lineBuffer : new List<TextLine>();
        lines.Clear();
        var paragraphs = text.AsSpan().EnumerateLines();
        bool more = paragraphs.MoveNext();
        while (more)
        {
            var remaining = paragraphs.Current;
            more = paragraphs.MoveNext();
            do
            {
                int fit = FittingPrefix(remaining, font, style.LetterSpacing, width, ref range.Min, ref range.Max,
                    out int wordBreak, style.Wrap);
                int consumed = remaining.Length;
                if (style.Wrap && fit < remaining.Length)
                {
                    consumed = wordBreak > 0 ? wordBreak : fit;
                    if (consumed == 0) consumed = GraphemeLength(remaining);
                }

                var line = consumed < remaining.Length ? TrimEndElements(remaining[..consumed]) : remaining;
                remaining = remaining[consumed..];
                while (IsBreakSpaceElement(remaining))
                    remaining = remaining[1..];

                bool last = lines.Count + 1 == limit;
                if (style.Ellipsis && (line.Length > fit || (last && (more || !remaining.IsEmpty))))
                    lines.Add(CreateEllipsisLine(text, line, font, style.LetterSpacing, width, range));
                else
                    lines.Add(MeasureLine(text, line, font.Font, style.LetterSpacing));
                if (last)
                    return FinishLines();
            } while (!remaining.IsEmpty);
        }
        return FinishLines();

        TextLine[] FinishLines()
        {
            var result = RentLines(lines.Count);
            lines.CopyTo(result);
            lines.Clear();
            return result;
        }
    }

    private static bool IsBreakSpace(char value) =>
        char.IsWhiteSpace(value) && value is not ('\u00A0' or '\u2007' or '\u202F');

    // A space carrying an accent (or any extending character) is not a
    // disposable word separator. Only a whole singleton break space may be
    // consumed after a line break.
    private static bool IsBreakSpaceElement(ReadOnlySpan<char> text) =>
        !text.IsEmpty && IsBreakSpace(text[0]) && GraphemeLength(text) == 1;

    private static ReadOnlySpan<char> TrimEndElements(ReadOnlySpan<char> text)
    {
        var trimmed = text.TrimEnd();
        if (trimmed.Length == text.Length || System.Text.Ascii.IsValid(text)) return trimmed;
        // TrimEnd may remove the trailing whitespace inside a grapheme
        // (e.g. a Prepend character plus a space). Round to its full end.
        int end = 0;
        while (end < trimmed.Length) end += GraphemeLength(text[end..]);
        return text[..end];
    }

    private static TextLine CreateEllipsisLine(string source, ReadOnlySpan<char> text, FontData font,
        float spacing, float width, FitRange range)
    {
        const string ellipsis = "…";
        float markerWidth = range.Marker = font.Advance(ellipsis);
        if (markerWidth > width)
        {
            range.Max = Math.Min(range.Max, markerWidth);
            return default;
        }

        range.Min = Math.Max(range.Min, markerWidth);
        int prefix = FittingPrefix(text, font, spacing, width - markerWidth - spacing,
            ref range.PrefixMin, ref range.PrefixMax, out _);
        return MeasureLine(source, TrimEndElements(text[..prefix]), font.Font, spacing, ellipsis: true);
    }

    private static int FittingPrefix(ReadOnlySpan<char> text, FontData font, float spacing, float width,
        ref double min, ref double max, out int wordBreak, bool findWordBreak = false)
    {
        double advance = 0;
        int fit = 0;
        wordBreak = 0;
        while (fit < text.Length)
        {
            int length = GraphemeLength(text[fit..]);
            // Record at the actual grapheme boundary, including a separator
            // immediately after the last fitting element.
            if (findWordBreak && length == 1 && IsBreakSpace(text[fit]))
                wordBreak = fit;
            advance += font.Advance(text.Slice(fit, length)) + (fit == 0 ? 0 : spacing);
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

    // EnumerateLines already split CR/LF. An ASCII base can still take a non-ASCII combining mark.
    private static int GraphemeLength(ReadOnlySpan<char> text) =>
        text.Length == 1 || (char.IsAscii(text[0]) && char.IsAscii(text[1]))
            ? 1 : StringInfo.GetNextTextElementLength(text);

    private static TextLine MeasureLine(string source, ReadOnlySpan<char> line, SKFont font, float spacing,
        bool ellipsis = false)
    {
        if (line.IsEmpty && !ellipsis)
            return default;

        source.AsSpan().Overlaps(line, out int start);
        var result = new TextLine { Start = start, Length = line.Length, Ellipsis = ellipsis };
        Span<char> buffer = ellipsis && line.Length < 256 ? stackalloc char[line.Length + 1] : default;
        scoped ReadOnlySpan<char> value = ellipsis ? AppendMarker(line, buffer) : line;
        float width = font.MeasureText(value);
        if (spacing != 0)
        {
            // Preserve the original order of float additions, including negative tracking.
            float offset = 0;
            while (value.Length > 1)
            {
                value = value[GraphemeLength(value)..];
                if (!value.IsEmpty) offset += spacing;
            }
            width = Math.Max(0, width + offset);
        }
        result.Width = width;
        return result;
    }

    private static ReadOnlySpan<char> AppendMarker(ReadOnlySpan<char> prefix, Span<char> buffer)
    {
        if (buffer.IsEmpty) buffer = new char[prefix.Length + 1];
        prefix.CopyTo(buffer);
        buffer[^1] = '…';
        return buffer;
    }

    private static SKTextBlob? CreateBlob(scoped ReadOnlySpan<char> line, bool ellipsis, SKFont font, float spacing)
    {
        if (ellipsis)
        {
            Span<char> buffer = line.Length < 256 ? stackalloc char[line.Length + 1] : default;
            line = AppendMarker(line, buffer);
        }
        if (line.IsEmpty)
            return null;
        if (spacing == 0)
            return SKTextBlob.Create(line, font);

        int count = font.CountGlyphs(line);
        Span<SKPoint> positions = count <= 256 ? stackalloc SKPoint[count] : new SKPoint[count];
        font.GetGlyphPositions(line, positions);
        float offset = 0;
        int glyph = 0;
        var remaining = line;
        while (!remaining.IsEmpty)
        {
            int length = GraphemeLength(remaining);
            int size = length == 1 && !char.IsSurrogate(remaining[0]) ? 1 : font.CountGlyphs(remaining[..length]);
            int glyphEnd = Math.Min(positions.Length, glyph + size);
            for (; glyph < glyphEnd; glyph++)
                positions[glyph].X += offset;
            remaining = remaining[length..];
            offset += spacing;
        }
        return SKTextBlob.CreatePositioned(line, font, positions);
    }

    private sealed class FontData(SKFont font)
    {
        public SKFont Font => font;
        public readonly SKFontMetrics Metrics = font.Metrics;
        public readonly float Spacing = font.Spacing;
        // Direct-mapped slots compare the full code unit. Collisions only cost a fresh measurement.
        private (char Key, float Value)[]? _advances;
        private Dictionary<string, float>? _clusters;

        public float Advance(ReadOnlySpan<char> element)
        {
            if (element.Length != 1)
            {
                if (element.Length > 16) return font.MeasureText(element);
                _clusters ??= new(StringComparer.Ordinal);
                if (_clusters.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(element, out float value))
                    return value;
                value = font.MeasureText(element);
                if (_clusters.Count < 32) _clusters.Add(element.ToString(), value);
                return value;
            }
            if (element[0] == '\0') return font.MeasureText(element);
            _advances ??= new (char, float)[256];
            char c = element[0];
            ref var slot = ref _advances[c & 255];
            if (slot.Key != c)
                slot = (c, font.MeasureText(element));
            return slot.Value;
        }
    }

    private FontData GetFont(TextStyle style)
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
        font = EnsureUsableFont(font, key.Size, (int)key.Weight,
            key.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright, key.Family);
        var data = new FontData(font);
        _fonts.Add(key, data);
        return data;
    }

    // Some font managers return a non-null but unusable face (for example,
    // a font format their native decoder cannot read). Retrying only on bad
    // metrics preserves all healthy fonts and keeps the hot path cached.
    private static SKFont EnsureUsableFont(SKFont font, float size, int weight,
        SKFontStyleSlant slant, string requested)
    {
        if (HasUsableMetrics(font)) return font;
        font.Dispose();
        foreach (string family in new[] { "Segoe UI", "Arial", "Liberation Sans", "DejaVu Sans", "sans-serif" })
        {
            using var face = SKTypeface.FromFamilyName(family, weight, (int)SKFontStyleWidth.Normal, slant);
            if (face is null) continue;
            var fallback = new SKFont(face, size) { Edging = SKFontEdging.Antialias };
            if (HasUsableMetrics(fallback))
            {
                Trace.TraceWarning("FluentWinUI font '{0}' has unusable metrics; using '{1}'.", requested, face.FamilyName);
                return fallback;
            }
            fallback.Dispose();
        }
        throw new InvalidOperationException(
            $"No usable system font for '{requested}'. Install a supported TrueType/OpenType font or supply FontFile(path).");

        static bool HasUsableMetrics(SKFont candidate)
        {
            var metrics = candidate.Metrics;
            float ink = metrics.Descent - metrics.Ascent;
            return float.IsFinite(ink) && ink > 0 && float.IsFinite(candidate.Spacing) && candidate.Spacing > 0;
        }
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

    private void DisposeTextRun(TextRun run)
    {
        foreach (var line in run.Lines)
            line.Blob?.Dispose();
        if (run.Lines.Length < _spares.Length)
        {
            Array.Clear(run.Lines);
            _spares[run.Lines.Length] = run.Lines;
        }
    }

    private void DisposeTextResources()
    {
        _labels.Clear();
        _fits.Clear();
        ReleaseShaper();
        _fonts.Clear();
        Array.Clear(_spares);
        _spareFit = null;
    }

    private readonly record struct FontKey(string Family, string? Path, int FaceIndex, float Size, TextWeight Weight,
        bool Italic);

    private struct TextLine
    {
        public SKTextBlob? Blob;
        public int Start, Length;
        public float Width;
        public bool Ellipsis, Ready;
    }

    private readonly record struct TextRun(TextLine[] Lines, TextMeasurement Measurement, float Baseline, float LineHeight,
        int Weight) : IDisposable
    {
        public bool Temporary => Weight < 0;
        public void Dispose()
        {
            if (!Temporary || Lines is null) return;
            foreach (var line in Lines) line.Blob?.Dispose();
        }
    }
}
