using FluentWinUI.Core;
using SkiaSharp;
using System.Globalization;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer : IRichTextMeasurer
{
    private readonly record struct RichPiece(string Text, int Inline, TextStyle Style, ColorRef? Color,
        ElementImage? Image, float Width, float Height, float Baseline, int Link);
    private sealed class RichWord(List<RichPiece> parts, bool space = false, bool hardBreak = false)
    {
        internal readonly List<RichPiece> Parts = parts;
        internal readonly bool Space = space, HardBreak = hardBreak;
        internal float Width => Parts.Sum(p => p.Width);
    }

    RichLayout IRichTextMeasurer.MeasureRich(RichParagraph doc, TextStyle style, TextAlignment align, float width, float height)
    {
        if (!(width > 0) || !(height > 0)) return new(default, []);
        var words = new List<RichWord>();
        List<RichPiece> group = [];
        void Flush()
        {
            if (group.Count == 0) return;
            words.Add(new(group)); group = [];
        }
        RichPiece Piece(string text, int i)
        {
            var item = doc.Inlines[i];
            var font = style with { Size = item.Size ?? style.Size, Weight = item.Weight ?? style.Weight,
                Italic = style.Italic || item.Italic, Wrap = false, Ellipsis = false };
            if (item.Image is { } image)
            {
                float side = item.Size!.Value;
                return new(text, i, font, item.Color, image, side, side, side, -1);
            }
            using var run = MeasureRun(text, font);
            return new(text, i, font, item.Color, null, run.Measurement.Width, run.Measurement.Height, run.Baseline, doc.LinkIndices[i]);
        }
        for (int i = 0; i < doc.Inlines.Length; i++)
        {
            var item = doc.Inlines[i];
            if (item.Image is not null)
            {
                Flush(); words.Add(new([Piece(item.Text,i)])); continue;
            }
            bool link = item.Click is not null;
            if (link) Flush();
            string text = item.Text;
            var atomic = link ? new List<RichPiece>() : null;
            var graphemes = StringInfo.ParseCombiningCharacters(text);
            int j = 0;
            while (j < graphemes.Length)
            {
                int start = graphemes[j], end = At(j+1);
                var span = text.AsSpan(start,end-start);
                if (span[0] is '\r' or '\n' or '\f' or '\u0085' or '\u2028' or '\u2029')
                {
                    Flush(); words.Add(new([], hardBreak:true)); j++; continue;
                }
                bool space = IsBreakSpaceElement(span);
                var script = GetInternationalScript(span);
                bool indivisible = script is InternationalScript.EastAsian or InternationalScript.Emoji;
                int k = j+1;
                // Coalesce whole contextual words; split CJK/emoji only at
                // grapheme boundaries, and never split a combining sequence.
                if (!indivisible)
                {
                    while (k < graphemes.Length)
                    {
                        var next = text.AsSpan(At(k),At(k+1)-At(k));
                        if (next[0] is '\r' or '\n' or '\f' or '\u0085' or '\u2028' or '\u2029' || IsBreakSpaceElement(next) != space) break;
                        var nextScript = GetInternationalScript(next);
                        if (nextScript is InternationalScript.EastAsian or InternationalScript.Emoji) break;
                        if (!space && nextScript != script && !char.IsPunctuation(next[0]) && !char.IsPunctuation(span[0])) break;
                        k++;
                    }
                }
                var piece = Piece(text[start..At(k)], i);
                if (atomic is not null) atomic.Add(piece);
                else if (space || indivisible)
                {
                    Flush(); words.Add(new([piece],space));
                }
                else group.Add(piece);
                j = k;
            }
            if (atomic is { Count: >0 }) words.Add(new(atomic));
            int At(int n) => n == graphemes.Length ? text.Length : graphemes[n];
        }
        Flush();
        using var baseRun = MeasureRun(" ", style with { Wrap = false, Ellipsis = false });
        var markerStyle = style with { Wrap = false, Ellipsis = false };
        using var markerRun = MeasureRun("…", markerStyle);
        var marker = new RichPiece("…", -1, markerStyle, null, null, markerRun.Measurement.Width,
            markerRun.Measurement.Height, markerRun.Baseline, -1);
        var lines = new List<List<RichWord>>();
        List<RichWord> current = [];
        float used = 0;
        bool clipped = false, wrappedStart = false;
        void EndLine(bool wrapped = true)
        {
            while (current.Count != 0 && current[^1].Space) { used -= current[^1].Width; current.RemoveAt(current.Count-1); }
            lines.Add(current); current = []; used = 0; wrappedStart = wrapped;
        }
        void Add(RichWord word)
        {
            current.Add(word); used += word.Width; wrappedStart = false;
        }
        RichPiece Resize(RichPiece p, string text)
        {
            using var run = MeasureRun(text,p.Style);
            return p with { Text=text, Width=run.Measurement.Width, Height=run.Measurement.Height, Baseline=run.Baseline, Link=-1 };
        }
        foreach (var word in words)
        {
            if (word.HardBreak) { EndLine(wrapped:false); continue; }
            if (word.Space && current.Count == 0 && wrappedStart) continue;
            float w = word.Width;
            if (used + w <= width) { Add(word); continue; }
            if (!style.Wrap)
            {
                // Fit a visible Latin prefix before the final ellipsis (if any),
                // never split an inline link or a contextual word to make room.
                if (!word.Parts.Any(p=>p.Link>=0 || p.Image is not null ||
                    doc.RightToLeft[p.Inline] || GetInternationalScript(p.Text)==InternationalScript.Indic))
                {
                    float budget=width-used-(style.Ellipsis?marker.Width:0);
                    foreach(var part in word.Parts)
                    {
                        if(part.Width<=budget){Add(new([part]));budget-=part.Width;continue;}
                        int[] boundaries=StringInfo.ParseCombiningCharacters(part.Text);int lo=0,hi=boundaries.Length+1;
                        while(lo+1<hi)
                        {
                            int m=(lo+hi)/2;
                            var prefix=Resize(part,part.Text[..(m==boundaries.Length?part.Text.Length:boundaries[m])]);
                            if(prefix.Width<=budget)lo=m;else hi=m;
                        }
                        if(lo>0)Add(new([Resize(part,part.Text[..(lo==boundaries.Length?part.Text.Length:boundaries[lo])])]));
                        break;
                    }
                }
                clipped = true; break;
            }
            if (word.Space) { EndLine(); continue; }
            if (current.Count != 0) EndLine();
            if (w <= width) { Add(word); continue; }

            // A link (or image) is an atomic item: a too-wide link is never
            // partially clickable. Contextual words remain whole rather than
            // inventing a broken joining boundary in the middle of a glyph run.
            if (word.Parts.Any(p=>p.Link>=0 || p.Image is not null) ||
                word.Parts.Any(p=>doc.RightToLeft[p.Inline] || GetInternationalScript(p.Text)==InternationalScript.Indic))
            {
                if (marker.Width <= width) Add(new([marker]));
                EndLine();
                continue;
            }
            // A long Latin word may wrap, but only at complete grapheme boundaries.
            foreach (var part in word.Parts)
            {
                if (part.Width <= width-used) { Add(new([part])); continue; }
                var boundaries = StringInfo.ParseCombiningCharacters(part.Text);
                int from = 0;
                while (from < boundaries.Length)
                {
                    int lo = from, hi = boundaries.Length+1;
                    int at = boundaries[from];
                    while (lo+1<hi)
                    {
                        int m=(lo+hi)/2;
                        var measured=Resize(part,part.Text[at..(m==boundaries.Length?part.Text.Length:boundaries[m])]);
                        if (measured.Width <= width-used) lo=m; else hi=m;
                    }
                    if (lo == from)
                    {
                        if (current.Count != 0) { EndLine(); continue; }
                        // No full grapheme can fit. Render a marker if possible.
                        if (style.Ellipsis && marker.Width <= width) Add(new([marker]));
                        from++; EndLine(); continue;
                    }
                    Add(new([Resize(part,part.Text[at..(lo==boundaries.Length?part.Text.Length:boundaries[lo])])]));
                    from=lo;
                    if (from < boundaries.Length) EndLine();
                }
            }
        }
        if (current.Count>0 || lines.Count==0 || (words.Count>0 && words[^1].HardBreak)) EndLine();
        var rowMetrics=new List<(float Ascent,float Descent,float Width)>();
        float total=0, widest=0;
        int visible=0;
        foreach (var row in lines)
        {
            float ascent=baseRun.Baseline, descent=baseRun.Measurement.Height-ascent, rowWidth=0;
            foreach (var word in row) foreach (var p in word.Parts)
            { ascent=Math.Max(ascent,p.Baseline); descent=Math.Max(descent,p.Height-p.Baseline); rowWidth+=p.Width; }
            if (total+ascent+descent>height) { clipped=true; break; }
            rowMetrics.Add((ascent,descent,rowWidth));total+=ascent+descent;visible++;
        }
        if (visible==0) return new(default,[]);
        if (clipped && style.Ellipsis && marker.Width<=width)
        {
            var row=lines[visible-1];var m=rowMetrics[^1];float remain=m.Width;
            while(row.Count>0 && (row[^1].Space || remain+marker.Width>width))
            { remain-=row[^1].Width;row.RemoveAt(row.Count-1); }
            row.Add(new([marker]));
            rowMetrics[^1]=(m.Ascent,m.Descent,remain+marker.Width);
        }
        foreach (var m in rowMetrics) widest=Math.Max(widest,m.Width);
        var fragments = new List<RichFragment>();
        var rowTop = 0f;
        for (int row=0;row<visible;row++)
        {
            var m=rowMetrics[row];
            float w=float.IsFinite(width)?width:widest;
            float x=align switch { TextAlignment.Center=>(w-m.Width)/2, TextAlignment.Right=>w-m.Width,
                TextAlignment.Auto when doc.Direction==ReadingDirection.RightToLeft=>w-m.Width,_=>0 };
            // Directional isolates: shape each span using the existing script
            // shaper. Reverse RTL span fragments within an LTR line; reverse
            // isolate order in an authored RTL paragraph. No implicit UAX#9.
            var logical=lines[row].SelectMany(g=>g.Parts).ToList();
            var visual=new List<RichPiece>(logical.Count);
            for (int i=0;i<logical.Count;)
            {
                int n=i+1;while(n<logical.Count&&logical[n].Inline==logical[i].Inline)n++;
                bool rtl=logical[i].Inline>=0&&doc.RightToLeft[logical[i].Inline];
                if(rtl)for(int k=n-1;k>=i;k--)visual.Add(logical[k]);
                else for(int k=i;k<n;k++)visual.Add(logical[k]);
                i=n;
            }
            if(doc.Direction==ReadingDirection.RightToLeft)
            {
                // Reverse the isolate sequence, while preserving the already
                // reordered content within each isolate.
                visual.Reverse();
                for(int i=0;i<visual.Count;)
                {int n=i+1;while(n<visual.Count&&visual[n].Inline==visual[i].Inline)n++;visual.Reverse(i,n-i);i=n;}
            }
            foreach(var p in visual)
            {
                fragments.Add(new(p.Text,p.Style,p.Color,p.Image,
                    new(x,rowTop+m.Ascent-p.Baseline,p.Width,p.Height),p.Baseline,p.Link));
                x+=p.Width;
            }
            rowTop+=m.Ascent+m.Descent;
        }
        return new(new(widest,total),fragments.ToArray());
    }

    private void DrawRichLabel(SKCanvas canvas,in LayoutBox box,SKRect rect,ElementStyle style,FluentPalette palette,RichLayout plan)
    {
        int saved=canvas.Save();
        try
        {
            canvas.ClipRect(rect);
            float top=rect.Top+(rect.Height-plan.Measurement.Height)/2;
            foreach(var f in plan.Fragments)
            {
                var target=SKRect.Create(rect.Left+f.Bounds.X,top+f.Bounds.Y,f.Bounds.Width,f.Bounds.Height);
                if(canvas.QuickReject(target))continue;
                if(f.Image is { } image)
                {
                    DrawImage(canvas,target,canvas.TotalMatrix.MapRect(target),style with { Image=image, Radius=0, CornerRadii=null, ImageSections=null },0);
                    continue;
                }
                var color=box.IsEnabled&&f.Color is { } c?(c.Token is { } token?palette[token]:c.Literal):style.Foreground;
                _paint.Color=ToSkia(color);
                using var run=GetTextRun(f.Text,f.Style);
                float baseline=target.Top+f.Baseline;
                foreach(var line in run.Lines??[])
                {
                    if(line.Blob is not null)canvas.DrawText(line.Blob,target.Left,baseline,_paint);
                    baseline+=run.LineHeight;
                }
                if(f.Link>=0)
                {
                    float thickness=Math.Min(1,target.Height*.1f);
                    canvas.DrawRect(target.Left,Math.Min(target.Bottom-thickness,target.Top+f.Baseline+1),target.Width,thickness,_paint);
                }
            }
        }
        finally {canvas.RestoreToCount(saved);}
    }
}
