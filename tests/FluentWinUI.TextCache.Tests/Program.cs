using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Reflection;
using static FluentWinUI.Core.Fluent;

int checks=0;
void Check(bool good,string message)
{
    if(!good)throw new InvalidOperationException(message);
    Console.WriteLine("PASS "+message);checks++;
}
string font=OperatingSystem.IsWindows()?"Segoe UI":"DejaVu Sans";
using var renderer=new SkiaRenderer();
var scene=new RenderScene();
void Mount(FluentElement root){scene.Mount(root);scene.Arrange(240,100,renderer);}
Mount(Text("Warm").Font(font,18));
TextStyle style=scene.Boxes[0].Node.Style.Typography;
using var bmp=new SKBitmap(240,100);using var canvas=new SKCanvas(bmp);
void Draw(){canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);}
Draw();int small=renderer.CachedTextRunCount;long initial=renderer.EstimatedTextCacheBytes;
for(int i=0;i<32;i++)Draw();
long before=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<128;i++)Draw();
Check(GC.GetAllocatedBytesForCurrentThread()==before && renderer.CachedTextRunCount==small,"short-label steady Draw 0B; cache keys unchanged");
string large=new('A',20_000);
for(int i=0;i<12;i++)
{
    string value=large+i;
    var m=renderer.MeasureText(value,style);
    Check(m.Width>100_000,"uncached large label measured");
}
Check(renderer.CachedTextRunCount==small&&renderer.EstimatedTextCacheBytes==initial,
    "oversized measurements retain no new text keys or estimated weight");
Mount(Text(large).Font(font,18).Size(180,72).Wrap().Ellipsis());
int cached=renderer.CachedTextRunCount;
long weight=renderer.EstimatedTextCacheBytes;
Draw();byte[] first=bmp.Bytes;
for(int i=0;i<4;i++)
{
    Draw();
    Check(first.AsSpan().SequenceEqual(bmp.Bytes),"transient rendered pixels stable");
}
Check(cached==renderer.CachedTextRunCount&&weight==renderer.EstimatedTextCacheBytes,"oversized draws leave retained cache unchanged");
for(int i=0;i<120;i++)
{
    string text=new string('M',4000)+i.ToString("D4");
    renderer.MeasureText(text,style);
}
Check(renderer.CachedTextRunCount<120,"large cacheable entries evicted by weight below count limit");
Check(renderer.EstimatedTextCacheBytes<=4_718_592,"aggregate estimated text cache <= 4.5MiB");
Mount(Text("Fitted").Font(font,18).Width(180).Wrap().Ellipsis());
var fitted=scene.Boxes[0].Node.Style.Typography;
for(int i=0;i<100;i++) renderer.MeasureText(new string('M',4000)+i.ToString("D4"),fitted,180,64);
Check(renderer.EstimatedTextCacheBytes<=4_718_592,"fitting entries share bounded aggregate estimate");
long weightBeforeDispose=renderer.EstimatedTextCacheBytes;
using(var independent=new SkiaRenderer())
{
    var m=independent.MeasureText(large,style);
    Check(m.Width>100_000 && independent.CachedTextRunCount==0&&independent.EstimatedTextCacheBytes==0,"temporary entries do not pollute independent renderer");
}
Check(renderer.EstimatedTextCacheBytes==weightBeforeDispose,"renderer ownership independent");
Mount(Text("Warm").Font(font,18));
Draw();for(int i=0;i<16;i++)Draw();
before=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<128;i++)Draw();
Check(GC.GetAllocatedBytesForCurrentThread()==before,"short-label drawing returns to 0B after large churn");
// A temporary run owns its native blobs; disposing a cached lease must
// leave cache-owned blobs live until eviction/disposal.
var get=typeof(SkiaRenderer).GetMethod("GetTextRun",BindingFlags.Instance|BindingFlags.NonPublic)!;
object Get(string text)=>get.Invoke(renderer,[text,style,float.PositiveInfinity,float.PositiveInfinity])!;
SKTextBlob Blob(object run)
{
    var lines=(Array)run.GetType().GetProperty("Lines")!.GetValue(run)!;
    object line=lines.GetValue(0)!;
    return (SKTextBlob)line.GetType().GetField("Blob")!.GetValue(line)!;
}
object scoped=Get(large);var temporary=Blob(scoped);
Check(temporary.Handle!=IntPtr.Zero,"temporary native blob initially live");
((IDisposable)scoped).Dispose();
Check(temporary.Handle==IntPtr.Zero,"temporary native blob released deterministically");
object warm=Get("warm lease");var shared=Blob(warm);
((IDisposable)warm).Dispose();
Check(shared.Handle!=IntPtr.Zero,"cached lease must not dispose shared native blob");
long retained = renderer.EstimatedTextCacheBytes;
renderer.Dispose();
Check(shared.Handle==IntPtr.Zero && renderer.EstimatedTextCacheBytes==0,"renderer dispose releases cache-owned blob and resets estimated weight");
Console.WriteLine($"TextCache {checks} checks. Estimated retained bytes before dispose {retained}.");
