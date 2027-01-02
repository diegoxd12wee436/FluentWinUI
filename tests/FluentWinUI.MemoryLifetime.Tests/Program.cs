using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using static FluentWinUI.Core.Fluent;

int failures=0, checks=0;
bool evidence=args.Contains("--evidence");
if (args.Contains("--pressure-only"))
{
    using var r = new SkiaRenderer();
    using var s = SKSurface.Create(new SKImageInfo(1280,800,SKColorType.Bgra8888,SKAlphaType.Premul));
    int size = args.Contains("--full") ? 1280 : 480;
    var n = Panel("leaf").Size(size,args.Contains("--full")?800:400).Bg("#00FF00");
    for (int i=0;i<16;i++)
        n=Panel("deep"+i).Size(size,args.Contains("--full")?800:400).Bg(i%2==0?"#AA0000":"#0000AA").Opacity(.99).Child(n);
    var sc = new RenderScene();
    sc.Mount(Panel("root").Size(1280,800).Bg("#101010").Child(n));
    sc.Arrange(1280,800,r);
    long start = Stopwatch.GetTimestamp();
    for(int i=0;i<20;i++) { s.Canvas.Clear(SKColors.Transparent); r.Draw(s.Canvas,sc); }
    using var px=s.PeekPixels();
    Console.WriteLine($"PRESSURE {size}x{(args.Contains("--full")?800:400)} {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F3}ms {Convert.ToHexString(SHA256.HashData(px.GetPixelSpan()))}");
    return 0;
}
void Check(bool value, string name)
{
    checks++;
    if (!value) { failures++; Console.WriteLine("FAIL " + name); }
}
const BindingFlags Priv=BindingFlags.Instance | BindingFlags.NonPublic;
var type=typeof(SkiaRenderer);
using var renderer=new SkiaRenderer();
using var target=SKSurface.Create(new SKImageInfo(1280,800,SKColorType.Bgra8888,SKAlphaType.Premul));
var scene=new RenderScene();
void Mount(FluentElement root)
{
    scene.Mount(root);
    scene.Arrange(1280,800,renderer);
}
void Render()
{
    target.Canvas.Clear(SKColors.Transparent);
    renderer.Draw(target.Canvas,scene);
    Check(target.Canvas.SaveCount==1,"canvas balanced");
}
string Hash(SKSurface surface)
{
    using var pixels=surface.PeekPixels();
    return Convert.ToHexString(SHA256.HashData(pixels.GetPixelSpan()));
}
var retained=type.GetField("_retained",Priv)!;
var slots=(Array)type.GetField("_backdrops",Priv)!.GetValue(renderer)!;
var page=type.GetField("_pageBackdrop",Priv)!.GetValue(renderer)!;
SKBitmap? Buffer(object slot,string field)=>(SKBitmap?)slot.GetType().GetField(field)!.GetValue(slot);
long Bytes(object slot)=>(Buffer(slot,"Input")?.ByteCount??0)+(Buffer(slot,"Output")?.ByteCount??0);
long Total()=>slots.Cast<object>().Sum(Bytes);
void Begin()=>type.GetMethod("BeginParticleHostFrame",Priv)!.Invoke(renderer,null);
void End()=>type.GetMethod("EndParticleHostFrame",Priv)!.Invoke(renderer,null);
FluentElement Flat()=>Panel("flat").Bg("#102030").Child(Text("Ready"));
Mount(Flat());
Check(renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _),"retained accepted");
var old=(SKSurface)retained.GetValue(renderer)!;
Check(old.Handle!=0,"live retained handle");
Mount(Panel("mask").Size(1280,800).Mask(GroupMask.Ellipse).Bg("#102030").Child(Text("Ready")));
Render();
Check(old.Handle==0 && retained.GetValue(renderer)==null,"full incompatible draw releases retained surface");
Console.WriteLine("retained-full="+(retained.GetValue(renderer)==null));
Mount(Flat()); Check(renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _),"rebuild retained after fallback");
old=(SKSurface)retained.GetValue(renderer)!;
Mount(Panel("mask").Size(1280,800).Mask(GroupMask.Ellipse).Bg("#102030"));
Check(!renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _),"incompatible update rejected");
Check(old.Handle==0 && retained.GetValue(renderer)==null,"declined retained update releases handle");

FluentElement Glass()=>Overlay(Panel("bg").Size(1280,800).Gradient("#BAABBA","#DDBBAA",35),
    Panel("g1").Size(200,180).Glass(8).Place(left:50,top:40),
    Panel("g2").Size(200,180).Glass(8).Place(left:350,top:40),
    Panel("g3").Size(200,180).Glass(8).Place(left:650,top:40));
Mount(Glass()); for(int i=0;i<8;i++)Render();
long blur=Total();
Check(blur>0,"glass fixture creates cache");
var blurHash=Hash(target);
var oldInput=Buffer(slots.GetValue(0)!,"Input")!;
Mount(Flat()); Render();
Check(Total()==0 && oldInput.Handle==0,"unused blur slots released immediately after complete direct Draw");
Console.WriteLine($"blur bytes {blur}->{Total()}");
Mount(Glass()); for(int i=0;i<8;i++)Render();
Check(Hash(target)==blurHash,"glass rebuild is pixel exact");
var backdrop=Buffer(slots.GetValue(0)!,"Input")!;
var fg=new RenderScene(); fg.Mount(Panel("fg").Size(100).Bg("#445566")); fg.Arrange(1280,800,renderer);
Begin(); Render(); renderer.Draw(target.Canvas,fg); End();
Check(ReferenceEquals(backdrop,Buffer(slots.GetValue(0)!,"Input")) && backdrop.Handle!=0,"multi-scene host frame preserves used glass slot");
Begin(); renderer.Draw(target.Canvas,fg); End();
Check(Total()==0,"host frame with no blur releases inactive slots");
var material=new BackdropMaterial(5,new UiColor(120,80,130,80));
for(int i=0;i<8;i++)
{
    Begin(); target.Canvas.Clear(SKColors.White);
    renderer.DrawPageBackdrop(target.Canvas,200,180,material);
    renderer.Draw(target.Canvas,fg); End();
}
Check(Bytes(page)>0,"page backdrop warmed in a host frame");
var pageInput=Buffer(page,"Input")!;
Begin(); renderer.Draw(target.Canvas,fg); End();
Check(Bytes(page)==0 && pageInput.Handle==0,"host frame with no page glass releases its cache");

// Full scene and partial replay must remain byte-exact when layers are tight.
// Compare clipped nested boxes and controls for fractional transforms, overflow,
// shadows, labels, projection and custom effects with the R18 evidence run.
for(int j=0;j<10;j++)
{
    var rect=Panel("p"+j).Size(152,133).Place(left:37,top:29).Bg("#E0334499");
    FluentElement leaf=Panel("leaf").Size(90,82).Margin(64,54,0,0).Bg("#B0C0EFDA").BorderRadius(9)
                     .Child(Text("Opacity: café").Font(17).Color("#FFFFFF"));
    if(j==2) leaf.Translate(80,-17);
    if(j==3) leaf.Shadow("#AA000000",13,3,3);
    if(j==4) leaf.Rotate(y:30).Perspective(190);
    if(j==5) leaf.Draw(d=>{ });
    if(j==6) leaf.Glass(6);
    for(int i=0;i<5;i++)
        leaf=Panel("layer"+i).Size(152,133).Bg(i%2==0?"#AABBCC80":"#88AA5580").BorderRadius(8)
            .Opacity(.88).Overlay().Child(leaf);
    Mount(Overlay(Panel("wall").Size(1280,800).Gradient("#304050","#92B1B4",28),rect.Overlay().Child(leaf)));
    target.Canvas.Clear(SKColors.White);
    var matrix=target.Canvas.TotalMatrix;
    if(j==1)target.Canvas.Scale(1.25f);
    if(j==7)target.Canvas.Translate(9,7);
    if(j==8)target.Canvas.Scale(2);
    if(j==9)target.Canvas.ClipRect(new SKRect(45,39,140,123));
    renderer.Draw(target.Canvas,scene);
    Console.WriteLine($"PIXEL {j} {Hash(target)}");
    target.Canvas.SetMatrix(matrix);
}

using var pressure=SKSurface.Create(new SKImageInfo(1280,800,SKColorType.Bgra8888,SKAlphaType.Premul));
using var pressureRenderer=new SkiaRenderer();
var deep=Panel("leaf").Size(120,110).Bg("#00FF00");
for(int i=0;i<16;i++)deep=Panel("deep"+i).Size(128,128).Bg(i%2==0?"#AA0000":"#0000AA").Opacity(.99).Child(deep);
var deepScene=new RenderScene(); deepScene.Mount(Panel("root").Size(1280,800).Bg("#101010").Child(deep));
deepScene.Arrange(1280,800,pressureRenderer);
// Warm the tiered-JIT transition before measuring steady-state allocations.
for(int i=0;i<256;i++) { pressure.Canvas.Clear(SKColors.Transparent); pressureRenderer.Draw(pressure.Canvas,deepScene); }
long before=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<100;i++) { pressure.Canvas.Clear(SKColors.Transparent); pressureRenderer.Draw(pressure.Canvas,deepScene); }
long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
Console.WriteLine($"ALLOC {allocated} managed bytes /100 draws; PIXEL pressure {Hash(pressure)}");
Check(allocated==0,"warm nested opacity no allocations");
Console.WriteLine($"Memory lifetime {checks} checks, {failures} failures.");
return evidence?0:failures==0?0:1;
