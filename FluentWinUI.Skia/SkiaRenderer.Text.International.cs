using System.Globalization;
using System.Text;
using FluentWinUI.Core;
using HarfBuzzSharp;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Homogeneous script shaping, not a Unicode paragraph bidi implementation.
    // Mixed scripts, RTL numbers and directional controls require itemization.
    private enum InternationalScript { None, Arabic, Hebrew, Indic, EastAsian, Emoji }

    private static InternationalScript GetInternationalScript(ReadOnlySpan<char> text)
    {
        InternationalScript script = InternationalScript.None;
        int indicBlock = -1;
        bool hasNumber = false;
        foreach (Rune r in text.EnumerateRunes())
        {
            int c = r.Value;
            var category = Rune.GetUnicodeCategory(r);
            if (Rune.IsWhiteSpace(r) || c is 0x200C or 0x200D or 0xFE0E or 0xFE0F ||
                category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                continue;
            InternationalScript next =
                c is >= 0x0600 and <= 0x08FF && Rune.IsLetter(r) ? InternationalScript.Arabic :
                c is >= 0x0590 and <= 0x05FF && Rune.IsLetter(r) ? InternationalScript.Hebrew :
                c is >= 0x0900 and <= 0x0DFF && Rune.IsLetter(r) ? InternationalScript.Indic :
                c is >= 0x3040 and <= 0x30FF or >= 0x3400 and <= 0x9FFF or >= 0xAC00 and <= 0xD7AF or >= 0x20000 and <= 0x2FA1F ? InternationalScript.EastAsian :
                c is >= 0x1F000 and <= 0x1FAFF or >= 0x2600 and <= 0x27BF ? InternationalScript.Emoji :
                InternationalScript.None;
            if (next == InternationalScript.None)
            {
                if (Rune.IsNumber(r)) { hasNumber = true; continue; }
                if (Rune.IsPunctuation(r)) continue;
                return InternationalScript.None;
            }
            if (script != InternationalScript.None && script != next)
                return InternationalScript.None;
            if (next == InternationalScript.Indic)
            {
                int block = c >> 7;
                if (indicBlock != -1 && indicBlock != block) return InternationalScript.None;
                indicBlock = block;
            }
            script = next;
        }
        // Arabic/Hebrew digits need bidi subruns even in otherwise homogeneous
        // labels. Keep the legacy path until a paragraph-level bidi engine.
        return hasNumber && script is InternationalScript.Arabic or InternationalScript.Hebrew
            ? InternationalScript.None : script;
    }

    private static bool TryCreateInternationalLine(string source, ReadOnlySpan<char> line, SKFont requested,
        TextStyle style, out TextLine result, out SKFontMetrics metrics)
    {
        result = default;
        metrics = default;
        if (line.IsEmpty || Ascii.IsValid(line)) return false;
        var script = GetInternationalScript(line);
        if (script == InternationalScript.None || !TryGetRunFont(requested, style, line, out var fallback)) return false;
        using var owned = fallback;
        var font = fallback ?? requested;
        SKTextBlob? blob;
        float width;
        if (script == InternationalScript.EastAsian)
        {
            if (fallback is null || style.LetterSpacing != 0) return false;
            blob = SKTextBlob.Create(line, font); width = font.MeasureText(line);
        }
        else
        {
            using var shaper = RunShaper.Open(font);
            if (shaper is null || !shaper.Shape(line, style.LetterSpacing, script, true, out width, out blob)) return false;
        }
        metrics = font.Metrics;
        if (blob is null || !(float.IsFinite(width) && width >= 0 &&
            float.IsFinite(metrics.Ascent) && float.IsFinite(metrics.Descent) && metrics.Descent > metrics.Ascent))
        { blob?.Dispose(); return false; }
        source.AsSpan().Overlaps(line, out int start);
        result = new TextLine { Start=start, Length=line.Length, Width=width, Blob=blob };
        return true;
    }

    private static bool HasGlyphCoverage(SKFont font, ReadOnlySpan<char> line, out int missing)
    {
        int count=font.CountGlyphs(line);
        Span<ushort> glyphs = count <= 128 ? stackalloc ushort[count] : new ushort[count];
        font.GetGlyphs(line, glyphs);
        int i = 0;
        foreach (Rune r in line.EnumerateRunes())
        {
            if (i >= glyphs.Length) { missing = r.Value; return false; }
            ushort glyph = glyphs[i++];
            if (Rune.IsWhiteSpace(r) || IgnoreGlyphCoverage(r.Value)) continue;
            if (glyph == 0) { missing = r.Value; return false; }
        }
        missing = 0;
        return true;
    }

    private static bool IgnoreGlyphCoverage(int c) =>
        c is 0x00AD or 0x061C or 0x180E or >=0x200B and <=0x200F or >=0x202A and <=0x202E or
            >=0x2060 and <=0x206F or >=0xFE00 and <=0xFE0F or 0xFEFF or
            >=0xE0000 and <=0xE007F or >=0xE0100 and <=0xE01EF;

    // Each request opens the exact font once, regardless of how many trial
    // prefixes the line fitter inspects. The bounded LRU retains only final blobs.
    private sealed class RunShaper(SKFont skFont, SKData bytes, HarfBuzzSharp.Font native) : IDisposable
    {
        private readonly HarfBuzzSharp.Buffer _buffer = new();
        public bool SmallEnoughToReuse => bytes.Size <= 2 * 1024 * 1024;
        public bool EmittedGlyphs { get; private set; }
        public static RunShaper? Open(SKFont font)
        {
            if (font.Size > int.MaxValue / 64d) return null;
            using var stream = font.Typeface.OpenStream(out int index);
            if (stream is null || stream.Length <= 0 || stream.Length > 32 * 1024 * 1024) return null;
            var data = SKData.Create(stream);
            if (data is null || data.Size <= 0) { data?.Dispose(); return null; }
            HarfBuzzSharp.Font? hb = null;
            try
            {
                using var hbBlob = new Blob(data.Data, checked((int)data.Size), MemoryMode.ReadOnly);
                using var face = new Face(hbBlob, index);
                hb = new HarfBuzzSharp.Font(face);
                hb.SetFunctionsOpenType();
                var axes = font.Typeface.VariationDesignPosition;
                if (axes.Length != 0)
                {
                    Span<Variation> vars = axes.Length <= 16 ? stackalloc Variation[axes.Length] : new Variation[axes.Length];
                    for (int i = 0; i < axes.Length; i++)
                        vars[i] = new() { Tag = (uint)axes[i].Axis, Value = axes[i].Value };
                    hb.SetVariations(vars);
                }
                int scale = (int)Math.Clamp(Math.Round(font.Size * 64d), 1, int.MaxValue);
                hb.SetScale(scale, scale);
                return new(font, data, hb);
            }
            catch { hb?.Dispose(); data.Dispose(); throw; }
        }

        internal bool Shape(ReadOnlySpan<char> text, float tracking, InternationalScript script, bool build,
            out float width, out SKTextBlob? blob, SKTextBlobBuilder? output = null, float origin = 0,
            Direction? direction = null, Script? explicitScript = null)
        {
            width = 0; blob = null; EmittedGlyphs=false;
            if (text.IsEmpty) return true;
            _buffer.Reset();
            _buffer.AddUtf16(text);
            if (direction is { } dir)
            {
                _buffer.Direction = dir;
                _buffer.Flags = BufferFlags.RemoveDefaultIgnorables;
            }
            if (explicitScript is { } scr) _buffer.Script = scr;
            _buffer.GuessSegmentProperties();
            native.Shape(_buffer);
            var info = _buffer.GetGlyphInfoSpan();
            var pos = _buffer.GetGlyphPositionSpan();
            if (info.Length == 0) return direction is not null;
            if (info.Length != pos.Length) return false;
            EmittedGlyphs=true;
            int count = build ? info.Length : 0;
            Span<ushort> glyphs = count <= 128 ? stackalloc ushort[count] : new ushort[count];
            Span<SKPoint> xy = count <= 128 ? stackalloc SKPoint[count] : new SKPoint[count];
            float x = 0, y = 0;
            for (int i = 0; i < info.Length; i++)
            {
                uint cluster = info[i].Cluster;
                if (info[i].Codepoint > ushort.MaxValue || (direction is null && info[i].Codepoint == 0) ||
                    cluster >= text.Length) return false;
                if (i != 0 && tracking != 0 && cluster != info[i-1].Cluster)
                {
                    // Never pull a combining mark or ligature apart. For cursive
                    // Arabic conservatively track only across whitespace.
                    if (script != InternationalScript.Arabic || char.IsWhiteSpace(text[(int)cluster]) ||
                        char.IsWhiteSpace(text[(int)info[i-1].Cluster])) x += tracking;
                }
                if (build)
                {
                    glyphs[i] = (ushort)info[i].Codepoint;
                    xy[i] = new(origin + x + pos[i].XOffset/64f, y - pos[i].YOffset/64f);
                }
                x += pos[i].XAdvance/64f; y -= pos[i].YAdvance/64f;
            }
            if (!float.IsFinite(x)) return false;
            width = Math.Max(0, x);
            if (!build) return true;
            if (output is not null)
            {
                output.AddPositionedRun(glyphs, skFont, xy);
                return true;
            }
            using var builder = new SKTextBlobBuilder();
            builder.AddPositionedRun(glyphs, skFont, xy);
            blob = builder.Build();
            return blob is not null;
        }
        public void Dispose() { _buffer.Dispose(); native.Dispose(); bytes.Dispose(); }
    }

    private static bool TryGetRunFont(SKFont requested, TextStyle style, ReadOnlySpan<char> text, out SKFont? replacement)
    {
        replacement = null;
        if (HasGlyphCoverage(requested, text, out int missing)) return true;
        using var face = SKFontManager.Default.MatchCharacter(style.Family, (int)style.Weight,
            (int)SKFontStyleWidth.Normal, style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright,
            null, missing);
        if (face is null) return false;
        var font = new SKFont(face, requested.Size) { Edging = requested.Edging };
        if (!HasGlyphCoverage(font, text, out _)) { font.Dispose(); return false; }
        replacement = font; return true;
    }

    // This path handles one script and one face. A paragraph bidi engine and
    // multi-face itemizer must precede it for mixed-direction/rich text.
    private bool TryFitInternational(string source, TextStyle style, SKFont requested, float width, float height,
        ref float baseline, ref float firstHeight, ref float lineHeight, out TextLine[] result)
    {
        result = [];
        if (Ascii.IsValid(source)) return false;
        var script = GetInternationalScript(source);
        if (script is InternationalScript.None or InternationalScript.EastAsian ||
            !TryGetRunFont(requested, style, source, out var fallback)) return false;
        using var owned = fallback;
        var font = fallback ?? requested;
        var metrics = font.Metrics;
        if (!(metrics.Descent > metrics.Ascent && float.IsFinite(metrics.Ascent) && float.IsFinite(metrics.Descent))) return false;
        using var shaper = RunShaper.Open(font);
        if (shaper is null) return false;

        float baseY = Math.Max(baseline, -metrics.Ascent);
        float high = baseY + Math.Max(firstHeight - baseline, metrics.Descent);
        float step = style.LineHeight is null ? Math.Max(lineHeight, high) : lineHeight;
        int limit = (int)Math.Clamp(1 + Math.Floor(((double)height-high)/step), 1, int.MaxValue);
        var lines = _lineBuffer;
        lines.Clear();
        try
        {
            var it = source.AsSpan().EnumerateLines();
            bool more = it.MoveNext();
            while (more && lines.Count < limit)
            {
                var paragraph = it.Current;
                more = it.MoveNext();
                int[] indices = StringInfo.ParseCombiningCharacters(paragraph.Length == source.Length ? source : paragraph.ToString());
                int n = indices.Length, start = 0, paragraphLength = paragraph.Length;
                do
                {
                    int offset = At(start);
                    int fit = Prefix(paragraph, start, n, false);
                    if (fit < 0) return false;
                    int end = style.Wrap ? fit : n;
                    if (style.Wrap && fit < n)
                    {
                        int space = fit;
                        while (space > start && !IsBreakSpace(paragraph[At(space)])) space--;
                        end = space > start ? space : Math.Max(start+1, fit);
                    }
                    int next = end;
                    while (next < n && IsBreakSpace(paragraph[At(next)])) next++;
                    bool mark = style.Ellipsis && ((!style.Wrap && fit < n) ||
                        (lines.Count+1 == limit && (next < n || more)) || end > fit && style.Wrap);
                    // Do not trim paragraph-final whitespace unless adding the marker.
                    var chars = paragraph[offset..At(end)];
                    if (end < n || mark) chars = chars.TrimEnd();
                    if (mark)
                    {
                        int markedEnd = Prefix(paragraph, start, end, true);
                        if (markedEnd == -1) return false; // font can't shape marker
                        if (markedEnd == -2) { lines.Add(default); start = next; continue; }
                        chars = paragraph[offset..At(markedEnd)].TrimEnd();
                    }
                    Span<char> scratch = default; // heap only for the truncating line, never warm
                    scoped ReadOnlySpan<char> display = mark ? AppendMarker(chars, scratch) : chars;
                    if (!shaper.Shape(display, style.LetterSpacing, script, true, out float lineWidth, out var blob)) return false;
                    source.AsSpan().Overlaps(chars, out int sourceOffset);
                    lines.Add(new TextLine { Start=sourceOffset, Length=chars.Length, Width=lineWidth, Blob=blob });
                    start = next;
                } while (start < n && lines.Count < limit);

                int At(int i) => i == n ? paragraphLength : indices[i];
                // Exponential probes avoid shaping the entire remaining paragraph
                // for each narrow line. All accepted ends are grapheme boundaries.
                int Prefix(ReadOnlySpan<char> p, int from, int to, bool marker)
                {
                    if (!float.IsFinite(width) && !marker) return to;
                    int lo=from, hi=from;
                    if (marker)
                    {
                        if (!shaper.Shape("…", style.LetterSpacing, script, false, out float markerWidth, out _)) return -1;
                        if (markerWidth>width) return -2;
                    }
                    // Contextual ligatures can be narrower than a prefix (e.g. lam–alef).
                    // Check a short complete label before searching approximate breakpoints.
                    if (from == 0 && to <= 256 && !marker && Fits(p,from,to,false) == 1) return to;
                    while (hi < to)
                    {
                        hi = (int)Math.Min(to,(long)from+Math.Max(1L,2L*(hi-from)));
                        int probe = Fits(p, from, hi, marker);
                        if (probe<0) return -1;
                        if (probe==0) break;
                        lo=hi;
                    }
                    while (lo+1 < hi)
                    {
                        int mid=lo+(hi-lo)/2; int probe=Fits(p,from,mid,marker);
                        if(probe<0) return -1;
                        if(probe!=0) lo=mid; else hi=mid;
                    }
                    return lo;
                }
                int Fits(ReadOnlySpan<char> p, int from, int to, bool marker)
                {
                    var trial=p[At(from)..At(to)];
                    Span<char> tmp=marker && trial.Length<256 ? stackalloc char[trial.Length+1] : default;
                    scoped ReadOnlySpan<char> display=marker ? AppendMarker(trial,tmp) : trial;
                    return !shaper.Shape(display,style.LetterSpacing,script,false,out float w,out _) ? -1 : w<=width ? 1 : 0;
                }
            }
            result = RentLines(lines.Count); lines.CopyTo(result); lines.Clear();
            baseline=baseY; firstHeight=high; lineHeight=step;
            return true;
        }
        finally
        {
            // A missing glyph in any probe must not leak previously prepared blobs.
            foreach (var line in lines) line.Blob?.Dispose();
            lines.Clear();
        }
    }
}
