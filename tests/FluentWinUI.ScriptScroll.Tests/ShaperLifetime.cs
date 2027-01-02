using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

internal static class ShaperLifetime
{
    // Independent fresh renderer is the oracle after every change of font,
    // weight, fitting constraint, fallback and cache eviction.
    public static void Run(string family)
    {
        using var live=new SkiaRenderer();using var target=SKSurface.Create(new SKImageInfo(530,110));using var oracle=SKSurface.Create(new SKImageInfo(530,110));
        int cases=0;string arabic="الطاقة والمشروع موعد اليوم والاجتماع";
        void Paint(SkiaRenderer renderer,SKSurface surface,string text,string face,double size,bool wrap,bool bold)
        {
            var scene=new RenderScene();scene.Mount(Panel("title").Size(530,110).Text(text).Font(face,size).Font(size,bold?TextWeight.Bold:TextWeight.Normal)
                .TextColor("#112233").TextAlign(TextAlignment.Right).WrapText(wrap));
            try{scene.Arrange(530,110,renderer);surface.Canvas.Clear(SKColors.White);renderer.Draw(surface.Canvas,scene);}
            finally{scene.Unmount();}
        }
        void Match(string text,string face,double size,bool wrap=false,bool bold=false)
        {
            using var fresh=new SkiaRenderer();Paint(live,target,text,face,size,wrap,bold);Paint(fresh,oracle,text,face,size,wrap,bold);
            using var a=target.PeekPixels();using var b=oracle.PeekPixels();
            if(!a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()))throw new Exception($"old shaper reused for {face}, {size}, {wrap}, {bold}");
            if(live.CachedFontCount>64||live.CachedTextRunCount>512)throw new Exception("cache budget");
            cases++;
        }
        for(int i=0;i<80;i++)
        {
            Match(arabic+i%2+" ",family,8+i*.25,wrap:i%3==0,bold:i%2==1); // mixed digits intentionally keep legacy path
            Match(arabic+(i%2==0?" أ":" ب"),family,8+i*.25,wrap:i%3==0,bold:i%2==1);
        }
        // Evict the cached requested font through unrelated Latin fonts.
        Match(arabic,family,29);
        for(int i=0;i<66;i++)Match("control",family,50+i*.25);
        Match(arabic+" دراف",family,29,wrap:true);
        // Longer input deliberately bypasses the reusable shaper; after it,
        // a short label must retain exact metrics/ink. Fallback also cannot
        // outlive the temporary SKFont chosen for this draw.
        Match(string.Concat(Enumerable.Repeat(arabic+" ",48)),family,19);
        Match(arabic+" ب",family,19);
        Match(arabic,"Arial",18,true);
        Match(arabic+" ج",family,19,true);
        using(var indic=SKTypeface.FromFamilyName("Noto Sans Devanagari"))
        using(var font=new SKFont(indic,19))
        {
            string text="नमस्ते भारत प्रयोग";
            if(font.GetGlyphs(text).All(g=>g!=0)){Match(text,"Noto Sans Devanagari",19,true);Match(text+" शब्द","Noto Sans Devanagari",19);Match(arabic,family,19);}
            else Console.WriteLine("SKIP Devanagari lifetime: no covered font");
        }
        Console.WriteLine($"PASS {cases} fresh/reused raster comparisons across font lifetimes.");
    }
}
