using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using static FluentWinUI.Core.Fluent;

bool baseline=args.Contains("--baseline",StringComparer.Ordinal);
int checks=0;
void Check(bool ok,string label){checks++;if(!ok)throw new InvalidOperationException(label);}
(int entries,List<SKTextBlob> blobs) OwnedLabels(SkiaRenderer renderer)
{
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var cache=typeof(SkiaRenderer).GetField("_chartLabels",flags)!.GetValue(renderer)!;
    var entries=(IDictionary)cache.GetType().GetField("_entries",flags)!.GetValue(cache)!;
    var blobs=new List<SKTextBlob>();
    foreach(DictionaryEntry pair in entries)
    {
        var node=pair.Value!;var tuple=node.GetType().GetProperty("Value")!.GetValue(node)!;
        var label=tuple.GetType().GetField("Item2")!.GetValue(tuple)!;
        if(label.GetType().GetProperty("Blob")!.GetValue(label) is SKTextBlob blob && blob.Handle!=IntPtr.Zero)blobs.Add(blob);
    }
    return (entries.Count,blobs);
}
(int entries,int blobs) LabelCache(SkiaRenderer renderer)
{
    var owned=OwnedLabels(renderer);return (owned.entries,owned.blobs.Count);
}
FluentElement Build(int variant,int id=0)
{
    int points=variant==4?4:64;
    double lo=10_000_000d+id*10_000;
    double[] series=Enumerable.Range(0,points).Select(i=>lo+i*3.625).ToArray();
    string[] labels=Enumerable.Range(0,points).Select(i=>variant==4
        ? new[]{"j","A\u0301","東京","(Å)"}[i] : $"{id:D4}/{i:D2} " + new string('W',i%2==0?136:60)).ToArray();
    var chart=Chart("chart",series).Line(width:1.5).Points(radius:1.5)
        .Domain(lo,lo+2000).GridLines(variant==4?4:64).Axes(labels);
    switch(variant)
    {
        case 0:return chart.Size(20,20).PlotInsets(14,14,14,14); // impossible plot: no label can draw.
        case 1:return chart.Size(80,80); // auto numeric labels suppressed.
        case 2:return chart.Size(160,68).PlotInsets(35,5,10,15); // crowded ticks + categories.
        case 3:return chart.Size(200,102).PlotInsets(18,5,10,15).Rotate(8).Opacity(.7);
        case 4:return chart.Size(400,188).Axes(labels).GridLines(4); // normal visible labels.
        case 5:return chart.Size(180,80).Axes(false);
        case 6:return Chart("empty",Array.Empty<double>()).Size(100,60);
        default:return chart.Size(160,68).PlotInsets(35,5,10,15);
    }
}
(int width,int height) View(int variant)=>variant switch
{
    0=>(40,40),1=>(96,96),2=>(176,84),3=>(220,122),4=>(416,204),5=>(196,96),_=>(116,76)
};
(string hash,(int entries,int blobs) resources) RunImage(int variant,float dpi,FluentPalette palette)
{
    using var renderer=new SkiaRenderer();var scene=new RenderScene{Palette=palette};var v=View(variant);
    scene.Mount(Build(variant));scene.Arrange(v.width,v.height,renderer);
    using var surface=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(v.width*dpi),(int)Math.Ceiling(v.height*dpi)));
    surface.Canvas.Scale(dpi);surface.Canvas.Clear(SKColors.Transparent);renderer.Draw(surface.Canvas,scene);
    using var p=surface.PeekPixels();
    return (Convert.ToHexString(SHA256.HashData(p.GetPixelSpan())),LabelCache(renderer));
}

var hidden=RunImage(0,1,FluentPalette.Light).resources;
var crowded=RunImage(2,1,FluentPalette.Light).resources;
var narrow=RunImage(1,1,FluentPalette.Light).resources;
Console.WriteLine($"Resource impossible plot entries={hidden.entries} blobs={hidden.blobs}; crowded entries={crowded.entries} blobs={crowded.blobs}; narrow entries={narrow.entries} blobs={narrow.blobs}");
if(baseline)Check(hidden.blobs>0 && crowded.blobs>=50,"Baseline did not reproduce wasted native label blobs.");
else {
    Check(hidden.entries==0 && hidden.blobs==0,"Impossible plot retained labels.");
    Check(crowded.blobs<=8 && crowded.entries<=40,"Crowded chart retained suppressed native labels.");
    Check(narrow.blobs<=2,"Narrow chart retained suppressed label blobs.");
}
foreach(int variant in Enumerable.Range(0,7))
foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
foreach(var palette in new[]{FluentPalette.Light,FluentPalette.Dark})
{
    var image=RunImage(variant,dpi,palette);
    Console.WriteLine($"Hash {variant} {dpi} {(palette.IsDark?"dark":"light")} {image.hash}");
}
// Confirm both real glyph owners and width-only entries retain normal eviction semantics.
{
    var r=new SkiaRenderer();
    using var surface=SKSurface.Create(new SKImageInfo(176,84));
    List<SKTextBlob> last=[];
    try
    {
        void Render(int id)
        {
            var sc=new RenderScene();sc.Mount(Build(2,id));sc.Arrange(176,84,r);
            surface.Canvas.Clear(SKColors.Transparent);r.Draw(surface.Canvas,sc);sc.Unmount();
        }
        Render(0);var first=OwnedLabels(r).blobs;
        Check(first.Count>0,"Ownership fixture must paint visible glyphs.");
        for(int i=1;i<=28;i++)Render(i);
        var owned=OwnedLabels(r);last=owned.blobs;
        Check(owned.entries<=512,"Label LRU exceeded its existing capacity.");
        Check(first.All(blob=>blob.Handle==IntPtr.Zero),"An evicted glyph owner was not released.");
    }
    finally{r.Dispose();}
    Check(last.Count>0&&last.All(blob=>blob.Handle==IntPtr.Zero),"Renderer disposal did not release remaining glyph owners.");
}

if(args.Contains("--benchmark",StringComparer.Ordinal))
foreach(int variant in new[]{2,4})
{
    var v=View(variant);
    using var renderer=new SkiaRenderer();using var surface=SKSurface.Create(new SKImageInfo(v.width,v.height));
    var scenes=new RenderScene[128];
    for(int i=0;i<scenes.Length;i++){var sc=new RenderScene();sc.Mount(Build(variant,i));sc.Arrange(v.width,v.height,renderer);scenes[i]=sc;}
    void Draw(RenderScene sc){surface.Canvas.Clear(SKColors.White);renderer.Draw(surface.Canvas,sc);}
    using var process=Process.GetCurrentProcess();
    process.Refresh();var c0=process.TotalProcessorTime;long g0=GC.GetAllocatedBytesForCurrentThread(),t0=Stopwatch.GetTimestamp();
    foreach(var sc in scenes)Draw(sc);
    double cold=Stopwatch.GetElapsedTime(t0).TotalMilliseconds;long coldBytes=GC.GetAllocatedBytesForCurrentThread()-g0;
    process.Refresh();double coldCpu=(process.TotalProcessorTime-c0).TotalMilliseconds;
    using var p=surface.PeekPixels();string hash=Convert.ToHexString(SHA256.HashData(p.GetPixelSpan()));
    var cacheCold=LabelCache(renderer);
    for(int i=0;i<32;i++)Draw(scenes[^1]);
    double[] timings=new double[3];double[] cpu=new double[3];long bytes=0;
    for(int i=0;i<3;i++){
        process.Refresh();var ci=process.TotalProcessorTime;long gi=GC.GetAllocatedBytesForCurrentThread(),ti=Stopwatch.GetTimestamp();
        for(int j=0;j<160;j++)Draw(scenes[^1]);
        timings[i]=Stopwatch.GetElapsedTime(ti).TotalMilliseconds/160;bytes+=GC.GetAllocatedBytesForCurrentThread()-gi;
        process.Refresh();cpu[i]=(process.TotalProcessorTime-ci).TotalMilliseconds/160;
    }
    Array.Sort(timings);Array.Sort(cpu);
    Console.WriteLine($"Bench {variant} coldMs={cold:F3} coldCpu={coldCpu:F3} coldManaged={coldBytes} entries={cacheCold.entries} blobs={cacheCold.blobs} hotMedian={timings[1]:F6} hotCpuMedian={cpu[1]:F6} hotManaged={bytes} hash={hash}");
    foreach(var sc in scenes)sc.Unmount();
}
Console.WriteLine($"PASS {checks} resource assertions; 56 image hashes recorded.");
