using System.Globalization;
using System.Text;
using FluentWinUI.Core;
using HarfBuzzSharp;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Preserve Latin-only metrics, fitting intervals and lazy blobs. This
    // gate selects labels requiring language itemization or emoji fallback;
    // it does not change the normal Latin path for ñ, accents or UI bullets.
    private static bool NeedsMixedShaping(ReadOnlySpan<char> text)
    {
        if (Ascii.IsValid(text)) return false;
        foreach (Rune r in text.EnumerateRunes())
        {
            int c=r.Value;
            if(c is >=0x0590 and <=0x0DFF or >=0x200E and <=0x200F or >=0x202A and <=0x202E or
                >=0x2066 and <=0x2069 or >=0x3040 and <=0x30FF or >=0x3400 and <=0x9FFF or
                >=0xAC00 and <=0xD7AF or >=0x1F000 and <=0x1FAFF or >=0x20000 and <=0x2FA1F or
                0xFE0F or 0x200D) return true;
        }
        return false;
    }

    private readonly record struct ScriptItem(int Start,int End,Script Script,int Font,bool Rtl=false);
    private static class MixedScripts
    {
        public static readonly Script Common=Script.Parse("Zyyy");
        public static readonly Script Inherited=Script.Parse("Zinh");
        public static readonly Script Unknown=Script.Parse("Zzzz");
        public static readonly Script Arabic=Script.Parse("Arab");
        public static readonly Script Latin=Script.Parse("Latn");
    }

    // A single small primary-font scratch avoids reopening the same font
    // file on every dynamic label. It belongs to the renderer's font LRU.
    private SKFont? _mixedPrimaryFont;
    private RunShaper? _mixedPrimaryShaper;
    private readonly List<SKFont> _mixedFonts=new(4);
    private readonly List<RunShaper?> _mixedShapers=new(4);
    private readonly List<ScriptItem> _mixedItems=[];
    private readonly List<ScriptItem> _mixedVisual=[];

    private RunShaper? AcquireMixedPrimary(SKFont font)
    {
        if(ReferenceEquals(_mixedPrimaryFont,font))return _mixedPrimaryShaper;
        ReleaseMixedPrimary();
        var shaper=RunShaper.Open(font);
        if(shaper?.SmallEnoughToReuse==true)
        {
            _mixedPrimaryFont=font;_mixedPrimaryShaper=shaper;
        }
        return shaper;
    }

    private void ReleaseMixedPrimary()
    {
        _mixedPrimaryShaper?.Dispose();_mixedPrimaryShaper=null;_mixedPrimaryFont=null;
    }

    private void ReleaseTextFont(FontData data)
    {
        if(ReferenceEquals(_mixedPrimaryFont,data.Font))ReleaseMixedPrimary();
        data.Font.Dispose();
    }

    private bool TryCreateMixedLine(string source, ReadOnlySpan<char> text, SKFont requested,
        TextStyle style, out TextLine result, out float maxAscent, out float maxDescent) =>
        TryCreateMixedLine(source,text,requested,style,float.PositiveInfinity,out result,out maxAscent,out maxDescent,out _);

    private bool TryCreateMixedLine(string source, ReadOnlySpan<char> text, SKFont requested,
        TextStyle style,float limit, out TextLine result, out float maxAscent, out float maxDescent,out float rejectedBelow)
    {
        result=default;maxAscent=maxDescent=0;rejectedBelow=float.PositiveInfinity;
        // Bound cold-work costs for arbitrary application-provided strings.
        // Labels longer than this retain the prior renderer.
        if(text.Length>16384 || !NeedsMixedShaping(text) || !BidiEngine.TryGetRuns(source,text,out var directions))
            return false;
        var fonts=_mixedFonts;fonts.Add(requested);
        var shapers=_mixedShapers;shapers.Add(null);
        var items=_mixedItems;
        var visual=_mixedVisual;
        Span<byte> asciiCoverage=stackalloc byte[128];asciiCoverage.Clear();
        float x=0, ascent=0, descent=0;
        try
        {
            foreach(var run in directions)
            {
                var slice=text.Slice(run.Start,run.Length);
                items.Clear();
                int offset=0;
                while(offset<slice.Length)
                {
                    int len=GraphemeLength(slice[offset..]);
                    var cluster=slice.Slice(offset,len);
                    int chosen=ChooseFont(cluster,asciiCoverage);
                    var script=ClusterScript(cluster);
                    if(items.Count>0)
                    {
                        var previous=items[^1];
                        if(chosen==previous.Font && IsCommon(script)) script=previous.Script;
                        if(chosen==previous.Font && (script==previous.Script || IsCommon(previous.Script)))
                        {
                            items[^1]=previous with{End=offset+len,Script=script};
                            offset+=len;continue;
                        }
                    }
                    items.Add(new(offset,offset+len,script,chosen));offset+=len;
                }
                for(int j=0;j<items.Count;j++)
                {
                    var item=items[run.Rtl?items.Count-1-j:j];
                    visual.Add(item with {Start=item.Start+run.Start,End=item.End+run.Start,Rtl=run.Rtl});
                }
            }

            // A primary-face advance is a real lower bound when tracking
            // is non-negative. Check it before loading large fallback font
            // streams for a label that cannot fit unbroken anyway.
            if (float.IsFinite(limit) && style.LetterSpacing>=0)
            {
                float lower=0;
                foreach(var item in visual)
                {
                    if(item.Font!=0)continue;
                    var shaper=shapers[0]??=AcquireMixedPrimary(requested);
                    if(shaper is null)return false;
                    if(!shaper.Shape(text[item.Start..item.End],style.LetterSpacing,
                        item.Script==MixedScripts.Arabic?InternationalScript.Arabic:InternationalScript.None,
                        false,out float w,out _,direction:item.Rtl?Direction.RightToLeft:Direction.LeftToRight,
                        explicitScript:IsCommon(item.Script)?null:item.Script))return false;
                    lower+=w;
                    if(lower>limit){rejectedBelow=MathF.BitDecrement(lower);return false;}
                }
            }
            using var builder=new SKTextBlobBuilder();
            foreach(var item in visual)
            {
                var selected=fonts[item.Font];
                var chars=text[item.Start..item.End];
                bool onlyControls=true;
                foreach(Rune rune in chars.EnumerateRunes())
                    if(Rune.GetUnicodeCategory(rune)!=UnicodeCategory.Format){onlyControls=false;break;}
                if(onlyControls)continue;
                var shaper=shapers[item.Font]??=(item.Font==0?AcquireMixedPrimary(requested):RunShaper.Open(selected));
                if(shaper is null) return false;
                var m=selected.Metrics;
                if(!float.IsFinite(m.Ascent)||!float.IsFinite(m.Descent)||m.Descent<=m.Ascent) return false;
                ascent=Math.Max(ascent,-m.Ascent);descent=Math.Max(descent,m.Descent);
                if(x!=0) x+=style.LetterSpacing;
                var sr=item.Script==MixedScripts.Arabic?InternationalScript.Arabic:InternationalScript.None;
                if(!shaper.Shape(chars,style.LetterSpacing,sr,true,out float w,out _,
                    builder,x,item.Rtl?Direction.RightToLeft:Direction.LeftToRight,IsCommon(item.Script)?null:item.Script))
                    return false;
                x+=w;
                if(!float.IsFinite(x)) return false;
                if(style.LetterSpacing>=0 && x>limit){rejectedBelow=MathF.BitDecrement(x);return false;}
            }
            maxAscent=ascent;maxDescent=descent;
            source.AsSpan().Overlaps(text,out int start);
            result=new TextLine {Start=start,Length=text.Length,Width=Math.Max(0,x),Blob=builder.Build()};
            return result.Blob is not null;
        }
        finally
        {
            foreach(var shaper in shapers)
                if(!ReferenceEquals(shaper,_mixedPrimaryShaper))shaper?.Dispose();
            for(int i=1;i<fonts.Count;i++)fonts[i].Dispose();
            fonts.Clear();shapers.Clear();items.Clear();visual.Clear();
            if(items.Capacity>256)items.Capacity=256;
            if(visual.Capacity>256)visual.Capacity=256;
        }

        int ChooseFont(ReadOnlySpan<char> cluster,Span<byte> ascii)
        {
            bool primary;
            if(cluster.Length==1 && char.IsAscii(cluster[0]))
            {
                ref byte known=ref ascii[cluster[0]];
                if(known==0)known=HasGlyphCoverage(requested,cluster,out _)?(byte)2:(byte)1;
                primary=known==2;
            }
            else primary=HasGlyphCoverage(requested,cluster,out _);
            if(primary)return 0;
            for(int i=1;i<fonts.Count;i++)
                if(HasGlyphCoverage(fonts[i],cluster,out _))return i;
            if(fonts.Count>=16)return 0;
            // Never split a grapheme across different faces. Try all of its
            // missing codepoints: a match for the first may not cover the
            // complete cluster, especially Indic conjuncts and emoji ZWJ.
            foreach(Rune rune in cluster.EnumerateRunes())
            {
                if(Rune.IsWhiteSpace(rune) || Rune.GetUnicodeCategory(rune)==UnicodeCategory.Format ||
                    rune.Value is 0xFE0E or 0xFE0F)continue;
                using var face=SKFontManager.Default.MatchCharacter(style.Family,(int)style.Weight,
                    (int)SKFontStyleWidth.Normal,style.Italic?SKFontStyleSlant.Italic:SKFontStyleSlant.Upright,null,rune.Value);
                if(face is null)continue;
                var candidate=new SKFont(face,requested.Size){Edging=requested.Edging};
                if(!HasGlyphCoverage(candidate,cluster,out _)){candidate.Dispose();continue;}
                fonts.Add(candidate);shapers.Add(null);return fonts.Count-1;
            }
            // Missing cluster: draw .notdef using the primary face but retain
            // all covered surrounding text; do not abandon the whole line.
            return 0;
        }
    }

    private static Script ClusterScript(ReadOnlySpan<char> cluster)
    {
        if(cluster.Length==1 && char.IsAscii(cluster[0]))
            return char.IsAsciiLetter(cluster[0])?MixedScripts.Latin:MixedScripts.Common;
        foreach(Rune r in cluster.EnumerateRunes())
        {
            var s=UnicodeFunctions.Default.GetScript(r.Value);
            if(!IsCommon(s))return s;
        }
        return MixedScripts.Common;
    }
    private static bool IsCommon(Script script) =>
        script==MixedScripts.Common || script==MixedScripts.Inherited || script==MixedScripts.Unknown;


    private bool TryMeasureWholeMixed(string text, TextStyle style, float width, float height,
        out TextRun result,out float rejectedBelow)
    {
        result=default;rejectedBelow=float.PositiveInfinity;
        var primary=GetFont(style);
        float ink=primary.Metrics.Descent-primary.Metrics.Ascent;
        float step=style.LineHeight??primary.Spacing;
        float high=Math.Max(ink,step),baseY=(high-ink)/2-primary.Metrics.Ascent;
        var lines=_lineBuffer;lines.Clear();
        bool mixed=false;
        float maxWidth=0;
        try
        {
            foreach(var line in text.AsSpan().EnumerateLines())
            {
                TextLine measured;
                if(TryCreateInternationalLine(text,line,primary.Font,style,out measured,out var m))
                    Expand(-m.Ascent,m.Descent);
                else if(NeedsMixedShaping(line))
                {
                    if(!TryCreateMixedLine(text,line,primary.Font,style,width,out measured,out float a,out float d,out rejectedBelow))
                        return false;
                    Expand(a,d);mixed=true;
                }
                else measured=MeasureLine(text,line,primary.Font,style.LetterSpacing);
                lines.Add(measured);
                maxWidth=Math.Max(maxWidth,measured.Width);
                if(maxWidth>width){rejectedBelow=MathF.BitDecrement(maxWidth);return false;}
                if(high+(lines.Count-1)*step>height){rejectedBelow=float.PositiveInfinity;return false;}
            }
            if(!mixed)return false;
            var storage=RentLines(lines.Count);lines.CopyTo(storage);
            result=new(storage,new(maxWidth,high+(lines.Count-1)*step),baseY,step,true);
            lines.Clear();return true;

            void Expand(float a,float d)
            {
                float ascent=Math.Max(baseY,a),descent=Math.Max(high-baseY,d);
                baseY=ascent;high=ascent+descent;
                if(style.LineHeight is null)step=Math.Max(step,high);
            }
        }
        finally { foreach(var line in lines)line.Blob?.Dispose();lines.Clear(); }
    }
}
