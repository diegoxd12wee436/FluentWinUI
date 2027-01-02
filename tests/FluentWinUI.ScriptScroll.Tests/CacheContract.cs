using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Reflection;
using static FluentWinUI.Core.FluentElement;

internal static class CacheContract
{
    private const int SourceBudget=1024*1024;
    private const string Label="الطاقة والمشروع موعد اليوم";
    private static readonly FieldInfo Slot=typeof(SkiaRenderer).GetField("_shaper",BindingFlags.NonPublic|BindingFlags.Instance)!;
    private static readonly FieldInfo FontSlot=typeof(SkiaRenderer).GetField("_shaperFont",BindingFlags.NonPublic|BindingFlags.Instance)!;
    private static object? Cached(SkiaRenderer r)=>Slot.GetValue(r);
    private static SKFont? CachedFont(SkiaRenderer r)=>(SKFont?)FontSlot.GetValue(r);
    private static T Resource<T>(object run) where T:class =>
        (T)run.GetType().GetFields(BindingFlags.NonPublic|BindingFlags.Instance).Single(f=>typeof(T).IsAssignableFrom(f.FieldType)).GetValue(run)!;
    private static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
    private static void Measure(SkiaRenderer renderer,string family,string text=Label,double size=19,string? file=null)
    {
        var label=Panel("measure").Text(text).Font(family,size);
        if(file!=null)label.FontFile(file);
        var scene=new RenderScene();scene.Mount(label);
        try{scene.Arrange(530,100,renderer);}
        finally{scene.Unmount();}
    }
    private static void Released(object run)
    {
        Need(Resource<SKData>(run).Handle==IntPtr.Zero,"retired font bytes still owned");
        Need(Resource<HarfBuzzSharp.Font>(run).Handle==IntPtr.Zero,"retired HB font still owned");
        Need(Resource<HarfBuzzSharp.Buffer>(run).Handle==IntPtr.Zero,"retired buffer still owned");
    }
    public static void Run(string family)
    {
        if(Slot is null||FontSlot is null)throw new Exception("cache contract must run against the revised renderer");
        using var a=new SkiaRenderer();using var b=new SkiaRenderer();
        Measure(a,family);Measure(b,family);
        if(Cached(a) is not {} first || Cached(b) is not {} second)
        {
            Console.WriteLine("SKIP shaper ownership contract: no small covered font for this family");
            return;
        }
        var ownFont=CachedFont(a)!;
        Need(!ReferenceEquals(first,second)&&!ReferenceEquals(ownFont,CachedFont(b)),"renderers share mutable shaping state");
        Need(Resource<SKData>(first).Size is >0 and <=SourceBudget,"source budget");
        Measure(a,family,Label+" أ");
        Need(ReferenceEquals(first,Cached(a)),"same requested font did not reuse shaper");
        Measure(a,family,Label+" ب",size:20);
        Released(first);
        var third=Cached(a)??throw new Exception("replacement missing");
        Need(!ReferenceEquals(first,third),"cached object reused with different size");
        var otherFont=CachedFont(a)!;
        // A warm Latin cache hit does not allocate; unrelated new labels eventually
        // retire the optional shaping source without a new timer.
        for(int i=0;i<64;i++)Measure(a,family,"ordinary "+i,size:20);
        Need(Cached(a)==null&&CachedFont(a)==null,"unrelated labels retained old shaper");Released(third);
        Need(otherFont.Handle!=IntPtr.Zero,"aging disposed a shared cached font");
        // Ensure font evictions and final disposal do not leave native owners live.
        for(int i=0;i<65;i++)Measure(a,family,"plain "+i,size:100+i);
        Need(otherFont.Handle==IntPtr.Zero&&ownFont.Handle==IntPtr.Zero,"evicted font handle leaked");
        Measure(a,family,Label+" ت",size:21);
        var final=Cached(a)??throw new Exception("missing after eviction");var finalFont=CachedFont(a)!;
        a.Dispose();Released(final);Need(finalFont.Handle==IntPtr.Zero&&Cached(a)==null&&CachedFont(a)==null,"disposed renderer kept font");
        Measure(b,family,Label+" ث");Need(ReferenceEquals(second,Cached(b)),"disposing one renderer broke another");
        b.Dispose();Released(second);
        using(var largeLabel=new SkiaRenderer())
        {
            Measure(largeLabel,family,string.Concat(Enumerable.Repeat(Label+" ",60)));
            Need(Cached(largeLabel)==null,"long source cached shaper buffer");
        }
        // Installed fallback must not become a cached shaper for a temporary font.
        using(var face=SKTypeface.FromFamilyName("Lato"))
        using(var font=new SKFont(face,19))
        {
            if(font.GetGlyphs(Label).Any(g=>g==0))
            {
                using var fallback=new SkiaRenderer();Measure(fallback,"Lato");
                Need(Cached(fallback)==null,"temporary fallback retained");
                Console.WriteLine("PASS temporary fallback not cached.");
            }
            else Console.WriteLine("SKIP fallback ownership: no missing-glyph fixture.");
        }
        // The valid face stays unchanged; harmless trailing bytes exercise the
        // source-size guard without shipping a large font with the test.
        string source="/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf";
        if(File.Exists(source))
        {
            string temp=Path.Combine(Path.GetTempPath(),"fluent-large-"+Guid.NewGuid().ToString("N")+".ttf");
            try
            {
                File.Copy(source,temp);using(var file=File.OpenWrite(temp))file.SetLength(SourceBudget+4096);
                using var padded=SKTypeface.FromFile(temp);using var stream=padded?.OpenStream();
                if(stream?.Length>SourceBudget)
                {
                    using var r=new SkiaRenderer();Measure(r,family,file:temp);Need(Cached(r)==null,"oversize face retained");
                    Console.WriteLine("PASS >1MiB face not cached.");
                }
                else Console.WriteLine("SKIP padded-source fixture not preserved by this font manager.");
            }
            finally{File.Delete(temp);}
        }
        else Console.WriteLine("SKIP large source: no local reference font.");
        Parallel.For(0,4,_=>{using var r=new SkiaRenderer();Measure(r,family);var v=Cached(r);if(v!=null){Measure(r,family,Label+" ج");Need(ReferenceEquals(v,Cached(r)),"independent renderer reuse");}});
        Console.WriteLine("PASS one-source budget, age/dispose/eviction and independent renderer ownership.");
    }
}
