using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using HarfBuzzSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static string FindNirmalaPath(string fonts)
    {
        // Windows 11 may install Nirmala UI as a font collection. Both
        // Skia and HarfBuzz select face index 0 in these fixture checks.
        string single = Path.Combine(fonts, "Nirmala.ttf");
        return File.Exists(single) ? single : Path.Combine(fonts, "Nirmala.ttc");
    }

    private static void CheckReviewInternationalText()
    {
        CheckFittedShaping();
        const int seed = 20270101;
        var random = new Random(seed);
        var system = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] languages = ["Arabic", "Hindi", "Emoji"];
        string[] samples = ["السلام عليكم", "क्षि नमस्ते", "👩‍💻"];
        string[] linux = ["/usr/share/fonts/truetype/noto/NotoSansArabic-Regular.ttf",
            "/usr/share/fonts/truetype/noto/NotoSansDevanagari-Regular.ttf",
            "/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf"];
        string[] windows = [Path.Combine(system, "arial.ttf"), FindNirmalaPath(system),
            Path.Combine(system, "seguiemj.ttf")];
        int comparisons=0;
        using var renderer = new SkiaRenderer();
        using var bmp = new SKBitmap(1000,200);
        using var canvas = new SKCanvas(bmp);
        var scene=new RenderScene();

        for(int j=0;j<samples.Length;j++)
        {
            string file=OperatingSystem.IsWindows()?windows[j]:linux[j];
            if(!File.Exists(file)) { Console.WriteLine($"International {languages[j]} skipped: no fixture font.");continue; }
            using var face=SKTypeface.FromFile(file);
            if(face is null) { Console.WriteLine($"International {languages[j]} skipped: fixture decoder unavailable.");continue; }
            using var blob=Blob.FromFile(file);
            using var hbFace=new Face(blob,0);
            using var hb=new HarfBuzzSharp.Font(hbFace);
            hb.SetFunctionsOpenType();
            hb.SetScale(32*64,32*64);
            for(int i=0;i<9;i++)
            {
                string text= i==0 ? samples[j] : string.Join(" ", Enumerable.Repeat(samples[j],random.Next(1,4)));
                using var buffer=new HarfBuzzSharp.Buffer();
                buffer.AddUtf16(text);buffer.GuessSegmentProperties();hb.Shape(buffer);
                if(buffer.GlyphInfos.Any(g=>g.Codepoint==0))
                { Console.WriteLine($"International {languages[j]} skipped: fixture lacks glyph.");break; }
                float expected = buffer.GlyphPositions.Sum(g=>g.XAdvance)/64f;
                scene.Mount(Text(text,size:32).FontFile(file).Color("#000000"));
                scene.Arrange(1000,200,renderer);
                var style=scene.Boxes[0].Node.Style.Typography;
                var actual=renderer.MeasureText(text,style);
                Require(Math.Abs(actual.Width-expected)<=1 && actual.Height>0 && float.IsFinite(actual.Height),
                    $"International {languages[j]} seed {seed} case {i}: expected {expected}, actual {actual.Width}.");
                canvas.Clear(SKColors.White);renderer.Draw(canvas,scene);
                Require(bmp.Pixels.Any(c=>c.Red<180&&c.Alpha>0),"International shaped run must paint actual pixels.");
                comparisons++;
            }
        }

        if(comparisons>0)
        {
            for(int i=0;i<10;i++){canvas.Clear(SKColors.White);renderer.Draw(canvas,scene);}
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++){canvas.Clear(SKColors.White);renderer.Draw(canvas,scene);}
            Require(GC.GetAllocatedBytesForCurrentThread()-start==0,"International shaped blob must be allocation-free when warm.");
        }
        // Independent fallback control: explicitly choose a font missing the
        // CJK text, verify an installed fallback has all required glyphs.
        const string latin="/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf";
        const string cjk="こんにちは";
        if(File.Exists(latin))
        {
            using var primaryFace=SKTypeface.FromFile(latin);
            using var primary=new SKFont(primaryFace,32);
            using var fallbackFace=SKFontManager.Default.MatchCharacter("Segoe UI", (int)TextWeight.Normal,
                (int)SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, (int)'こ');
            if(fallbackFace is not null)
            {
                using var fallback=new SKFont(fallbackFace,32);
                if(primary.GetGlyphs(cjk).All(g=>g==0)&&fallback.GetGlyphs(cjk).All(g=>g!=0))
                {
                    scene.Mount(Text(cjk,size:32).FontFile(latin).Color("#000000"));
                    scene.Arrange(1000,200,renderer);
                    var measure=renderer.MeasureText(cjk,scene.Boxes[0].Node.Style.Typography);
                    Require(Math.Abs(measure.Width-fallback.MeasureText(cjk))<=2,"CJK must use the available fallback instead of tofu.");
                    canvas.Clear(SKColors.White);renderer.Draw(canvas,scene);
                    Require(bmp.Pixels.Any(c=>c.Red<180),"CJK fallback paints ink.");
                    comparisons++;
                }
            }
            // Existing Latin/ASCII metrics stay exact.
            const string ordinary="España + a\u0301 + English";
            scene.Mount(Text(ordinary,size:32).FontFile(latin));
            scene.Arrange(1000,200,renderer);
            Require(renderer.MeasureText(ordinary,scene.Boxes[0].Node.Style.Typography).Width==primary.MeasureText(ordinary),
                "Existing Latin metrics must not change.");
        }
        Console.WriteLine($"International text: {comparisons} contextual/fallback reference comparisons, seed {seed}; Latin legacy and cached render allocation checks.");
    }

    private static void CheckFittedShaping()
    {
        string fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string root = "/usr/share/fonts/truetype/noto/";
        string[] paths = OperatingSystem.IsWindows()
            ? [Path.Combine(fonts,"arial.ttf"),FindNirmalaPath(fonts),Path.Combine(fonts,"seguiemj.ttf")]
            : [root+"NotoSansArabic-Regular.ttf",root+"NotoSansDevanagari-Regular.ttf",root+"NotoColorEmoji.ttf"];
        string[] words = ["السلام", "क्षि", "👩‍💻"];
        int cases=0;
        using var renderer=new SkiaRenderer();
        for(int i=0;i<paths.Length;i++)
        {
            string path=paths[i], word=words[i], two=word+" "+word;
            if(!File.Exists(path)) continue; // platform fixtures, not bundled fonts
            using var face=SKTypeface.FromFile(path);
            if(face is null) continue;
            using var hbData=Blob.FromFile(path); using var hbFace=new Face(hbData,0);
            using var hb=new HarfBuzzSharp.Font(hbFace); hb.SetFunctionsOpenType(); hb.SetScale(32*64,32*64);
            using var sk=new SKFont(face,32);
            float advance=Width(word);
            if(!float.IsFinite(advance)) continue; // no glyphs in installed version
            NativePixels();
            for(int mode=0;mode<3;mode++)
            {
                var st=Style(mode!=1,mode!=0);
                var actual=renderer.MeasureText(word,st,640,200);
                Require(Math.Abs(actual.Width-advance)<.02,$"Enabling wrap/ellipsis must preserve contextual width: {word} expected {advance}, got {actual.Width}, option {mode}.");
                SamePixels(word,word,640,120,mode!=1,mode!=0,0);
            }
            float width=advance+1;
            SamePixels(two,word+"\n"+word,width,160,true,false,0);
            SamePixels(two,word+"\n"+word,width,160,true,false,0,1.5f);
            var wrapped=Style(true,false);
            Require(renderer.MeasureText(two,wrapped,640,160).Width>renderer.MeasureText(two,wrapped,width,160).Width,
                "An exact-width cache must not reuse a wrapped result for a wider box.");
            if(float.IsFinite(Width(word+"…")))
            {
                // With room for one word and marker, the next line is hidden by height.
                float w=Width(word+"…")+1;
                if(Width(two)>w)
                    SamePixels(two,word+"…",w,sk.Metrics.Descent-sk.Metrics.Ascent+2,true,true,0);
            }
            // Tracking separates shaping clusters, not UTF-16 units or the components of an emoji/Indic ligature.
            if(i!=0)
            {
                float baseWidth=Width(word+word);
                using var b=new HarfBuzzSharp.Buffer();b.AddUtf16(word+word);b.GuessSegmentProperties();hb.Shape(b);
                int groups=b.GlyphInfos.Select(x=>x.Cluster).Distinct().Count();
                if(float.IsFinite(baseWidth))
                {
                    var actual=renderer.MeasureText(word+word,Style(false,false,2));
                    Require(Math.Abs(actual.Width-(baseWidth+2*(groups-1)))<.02,"Tracking must not split shaped glyph clusters.");
                    cases++;
                }
            }
            else
                Require(Math.Abs(renderer.MeasureText(word,Style(false,false,2)).Width-advance)<.02,
                    "Tracking must not disconnect intra-word cursive Arabic joins.");
            var scene=new RenderScene();scene.Mount(Label(two,width,160).WrapText());scene.Arrange(800,220,renderer);
            var semantic=new RenderScene(); semantic.Mount(Text(two,size:32).FontFile(path).Width(width).WrapText());
            semantic.Arrange(800,220,renderer);
            Require(scene.Boxes[0].Node.Text==two && semantic.Boxes[0].Node.AutomationName==two,
                "Visible content and accessibility must retain the original logical order.");
            using var bitmap = new SKBitmap(800,220); using var canvas = new SKCanvas(bitmap);
            for(int n=0;n<32;n++)renderer.Draw(canvas,scene);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int n=0;n<128;n++)renderer.Draw(canvas,scene);
            Require(GC.GetAllocatedBytesForCurrentThread()==before,"Cached shaped fitted runs must not allocate during drawing.");
            cases++;

            void NativePixels()
            {
                const int w=640,h=160;
                var s=new RenderScene();
                s.Mount(Label(word,w,h).WrapText());s.Arrange(w,h,renderer);
                using var a=new SKBitmap(w,h);using var e=new SKBitmap(w,h);
                using var ca=new SKCanvas(a);using var ce=new SKCanvas(e);
                ca.Clear(SKColors.White);ce.Clear(SKColors.White);renderer.Draw(ca,s);
                using var b=new HarfBuzzSharp.Buffer();b.AddUtf16(word);b.GuessSegmentProperties();hb.Shape(b);
                var ids=b.GlyphInfos.Select(g=>(ushort)g.Codepoint).ToArray();
                var offsets=b.GlyphPositions;var points=new SKPoint[ids.Length];
                float x=0,y=0;
                for(int g=0;g<ids.Length;g++)
                {
                    points[g]=new(x+offsets[g].XOffset/64f,y-offsets[g].YOffset/64f);
                    x+=offsets[g].XAdvance/64f;y-=offsets[g].YAdvance/64f;
                }
                sk.Edging=SKFontEdging.Antialias;
                using var builder=new SKTextBlobBuilder();builder.AddPositionedRun(ids,sk,points);
                using var blob=builder.Build();using var paint=new SKPaint{Color=SKColors.Black,IsAntialias=true};
                var rect=s.Boxes[0].ContentBounds;var m=sk.Metrics;
                float baseline=rect.Y+(rect.Height-(m.Descent-m.Ascent))*.5f-m.Ascent;
                ce.DrawText(blob,rect.X,baseline,paint);
                if(!a.GetPixelSpan().SequenceEqual(e.GetPixelSpan()))
                {
                    var ia=a.Pixels; var ie=e.Pixels;
                    var ix=Enumerable.Range(0,ia.Length).Where(k=>ia[k]!=SKColors.White).ToArray();
                    var ex=Enumerable.Range(0,ie.Length).Where(k=>ie[k]!=SKColors.White).ToArray();
                    throw new InvalidOperationException($"Native pixels for {word}: widget {ix.Length} ink (first {ix.FirstOrDefault()}), oracle {ex.Length} (first {ex.FirstOrDefault()}), rect {rect}, baseline {baseline}.");
                }
                cases++;
            }

            float Width(string text)
            {
                using var b=new HarfBuzzSharp.Buffer();b.AddUtf16(text);b.GuessSegmentProperties();hb.Shape(b);
                return b.GlyphInfos.Any(g=>g.Codepoint==0) ? float.NaN : b.GlyphPositions.Sum(g=>g.XAdvance)/64f;
            }
            FluentElement Label(string s,float w,float h) => FluentElement.Panel("label").Size(w,h).Text(s).FontSize(32).FontFile(path).Color("#000000");
            TextStyle Style(bool wrap,bool ellipsis,float tracking=0)
            {
                var s=new RenderScene();s.Mount(Label(word,640,180).WrapText(wrap).TextEllipsis(ellipsis).LetterSpacing(tracking));
                s.Arrange(800,220,renderer); return s.Boxes[0].Node.Style.Typography;
            }
            void SamePixels(string actual,string expected,float w,float h,bool wrap,bool ellipsis,float tracking,float dpi=1)
            {
                using var a=Render(actual,wrap,ellipsis);using var e=Render(expected,false,false);
                Require(e.Pixels.Any(c=>c.Red<200&&c.Alpha>0),"The reference must have visible ink.");
                Require(a.GetPixelSpan().SequenceEqual(e.GetPixelSpan()),$"Fitted shaping pixels differ from independent line breaks for {actual}, {w} DIP, {dpi}x.");
                cases++;
                SKBitmap Render(string value,bool doWrap,bool doEllipsis)
                {
                    var s=new RenderScene(); s.Mount(Label(value,w,h).WrapText(doWrap).TextEllipsis(doEllipsis).LetterSpacing(tracking));
                    s.Arrange(800,220,renderer);var bmp=new SKBitmap((int)(800*dpi),(int)(220*dpi)); using var c=new SKCanvas(bmp);
                    c.Clear(SKColors.White); c.Scale(dpi); renderer.Draw(c,s); return bmp;
                }
            }
        }
        Console.WriteLine($"Fitted shaping: {cases} checked reference/cluster/raster/cache cases; missing system fonts skipped.");
    }
}
