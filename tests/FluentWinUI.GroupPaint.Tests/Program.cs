using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

int errors=0,checks=0,compared=0,ink=0,clear=0;
void Verify(bool value,string what) { checks++; if(!value) { errors++; if(errors<25) Console.WriteLine("FAIL "+what); } }
using var renderer=new SkiaRenderer();
SKBitmap Render(RenderScene scene,float dpi=1,int w=180,int h=140, Action<SKCanvas>? before=null)
{
    scene.Arrange(w,h,renderer);
    var bitmap=new SKBitmap((int)Math.Ceiling(w*dpi),(int)Math.Ceiling(h*dpi));
    using var canvas=new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent); canvas.Scale(dpi); before?.Invoke(canvas);
    int count=canvas.SaveCount; renderer.Draw(canvas,scene); Verify(canvas.SaveCount==count,"balanced canvas");
    return bitmap;
}
var notch=GroupMask.Polygon((0,0),(1,0),(1,.4f),(.4f,.4f),(.4f,1),(0,1));
var copy=new (float X,float Y)[]{(0,0),(1,0),(1,.4f),(.4f,.4f),(.4f,1),(0,1)};
var independent=GroupMask.Polygon(copy); Array.Fill(copy,(0,0));
RenderScene Solid(GroupMask? mask, bool tilt=false, bool nested=false)
{
    var scene=new RenderScene();
    var content=Panel("ink").Size(120,88).Background("#FF0000").OnClick(()=>{});
    var parent=Panel("cover").Size(120,88).Overlay().Place(left:30,top:23).Mask(mask);
    if(tilt) parent.Rotate(x:-13,y:35).Perspective(280);
    if(nested) parent.Child(Panel("inner").Size(120,88).Overlay().Mask(notch).Child(content));
    else parent.Child(content);
    scene.Mount(Panel("root").Overlay().Child(parent));
    return scene;
}
foreach(var dpi in new[]{1f,1.25f,1.5f,2f})
foreach(bool tilted in new[]{false,true})
foreach(var mask in new[]{GroupMask.Rectangle,GroupMask.Ellipse,GroupMask.Diamond,notch,independent})
foreach(bool nested in new[]{false,true})
{
    var scene=Solid(mask,tilted,nested); using var frame=Render(scene,dpi);
    int painted=0;
    for(int py=3;py<frame.Height-3;py+=7)
    for(int px=3;px<frame.Width-3;px+=7)
    {
        var c=frame.GetPixel(px,py); bool red=c==SKColors.Red;
        if(!red&&c.Alpha!=0 || c!=frame.GetPixel(px-2,py) || c!=frame.GetPixel(px+2,py) ||
            c!=frame.GetPixel(px,py-2) || c!=frame.GetPixel(px,py+2)) continue;
        float x=(px+.5f)/dpi,y=(py+.5f)/dpi;
        scene.MovePointer(x,y,false); bool hit=scene.Hovered?.Id=="ink";
        Verify(red==hit,$"raster != hit ({x},{y}) at {dpi}x, tilt={tilted}");
        compared++; if(red){ink++;painted++;}else clear++;
    }
    Verify(painted>25,"nonempty painted shape");
    Verify(!scene.CanRedrawRegion,"unknown clip not replayed as full region");
}
using(var source=Render(Solid(null)))
using(var after=Render(Solid(GroupMask.Diamond)))
{
    Verify(source.GetPixel(35,28)==SKColors.Red&&after.GetPixel(35,28).Alpha==0,"R14 unmasked corner vs diamond after");
    Verify(after.GetPixel(85,65)==SKColors.Red,"same center");
}
{
    var scene=new RenderScene();
    scene.Mount(Panel("m").Size(100,100).Overlay().Mask(notch).Child(
        Panel("cut").Size(12).Place(left:75,top:73).OnClick(()=>{}),
        Panel("in").Size(12).Place(left:3,top:68).OnClick(()=>{})));
    using var b=Render(scene); Verify(!scene.FocusNode(scene.Boxes[1].Node),"fully clipped child cannot focus");
    Verify(scene.FocusNode(scene.Boxes[2].Node),"visible child focus");
    Verify(!scene.Activate(scene.Boxes[1].Node),"fully clipped child cannot activate");
}
{
    var scene=new RenderScene();
    scene.Mount(Panel("clip").Size(80,80).Overlay().Mask(GroupMask.Diamond).Child(
        Panel("scroller").Size(80,80).Scroll().Child(Panel("tall").Height(260))));
    using var image=Render(scene);
    Verify(!scene.ScrollBy(3,3,20),"wheel rejected in transparent corner");
    Verify(scene.ScrollBy(40,40,20),"wheel accepted in middle");
}
{
    var scene=new RenderScene();
    scene.Mount(Panel("clip").Size(120,90).Mask(GroupMask.Ellipse).Child(TextBox("editor","Name")));
    using var image=Render(scene);
    Verify(scene.FlattenedEditorCompositions==1,"count native editor fallback");
    Verify(scene.IsTextBoxVisible(scene.Boxes[1]),"native editor still accessible");
}
{
    RenderScene Layers(GroupBlend blend,double alpha=1,double blur=0)
    {
        var s=new RenderScene();
        s.Mount(Panel("root").Overlay().Background("#FF0000").Child(Panel("group").Size(75,65).Overlay()
            .Blend(blend).GroupBlur(blur).Opacity(alpha).Child(
                Panel("inside").Size(40).Place(left:8,top:8).Background("#00FF00"))));
        return s;
    }
    using var normal=Render(Layers(GroupBlend.Normal));
    using var multiplied=Render(Layers(GroupBlend.Multiply));
    using var screen=Render(Layers(GroupBlend.Screen));
    using var faded=Render(Layers(GroupBlend.Multiply,.5));
    using var blurred=Render(Layers(GroupBlend.Normal,1,3));
    Verify(normal.GetPixel(25,25)==SKColors.Lime,"normal green over red");
    Verify(multiplied.GetPixel(25,25)==SKColors.Black,"multiply composite");
    Verify(screen.GetPixel(25,25)==SKColors.Yellow,"screen composite");
    Verify(faded.GetPixel(25,25).Red is >=126 and <=129,"alpha applied once with blend");
    Verify(blurred.GetPixel(49,26).Green>0 && blurred.GetPixel(49,26).Red<255,"group blur spreads child beyond child rect");
    Verify(blurred.GetPixel(79,26)==SKColors.Red,"group blur clipped to owner");
}
{
    var scene=new RenderScene();scene.Mount(Panel("outer").Size(80).Overlay().Mask(GroupMask.Diamond).Child(
        Panel("inner").Size(80).Background("#112233").Mask(GroupMask.Ellipse).Child(
        UI.Text("A visible label").Color("#FFFFFF"))));
    using var b=Render(scene);
    Verify(b.GetPixel(1,1).Alpha==0,"outer diamond clips inner label and background");
    Verify(b.Pixels.Any(x=>x.Red>150&&x.Alpha>200),"label ink present inside");
}
{
    var scene=new RenderScene();
    var target=Panel("m").Size(3000).Blend(GroupBlend.Multiply).Background("#00FF00");
    scene.Mount(target);
    using var big=Render(scene,w:2050,h:2050,before:c=>c.Clear(SKColors.Red));
    Verify(renderer.GroupEffectFallbacks==1 && big.GetPixel(800,800)==SKColors.Lime,"budget fallback to clipped normal paint");
    using var clipped=Render(scene,w:2050,h:2050,before:c=>{c.Clear(SKColors.Red);c.ClipRect(new(0,0,80,80));});
    Verify(renderer.GroupEffectFallbacks==0 && clipped.GetPixel(40,40)==SKColors.Black,"bounded visible clip instead of full surface size");
}
{
    var s=new RenderScene();s.Mount(Panel("bad").Size(80).GroupBlur(4).Mask(GroupMask.Ellipse).Draw(_=>throw new ApplicationException("draw")));
    s.Arrange(120,120,renderer);
    using var frame=new SKBitmap(120,120);using var c=new SKCanvas(frame);int before=c.SaveCount;
    try{renderer.Draw(c,s);Verify(false,"draw propagated");}catch(ApplicationException){}
    Verify(c.SaveCount==before,"unwind on drawing exception");
    s.Mount(Panel("new").Size(40).Background("#00FF00"));s.Arrange(120,120,renderer);renderer.Draw(c,s);
    Verify(c.SaveCount==before && frame.GetPixel(2,2)==SKColors.Lime,"subsequent draws restore prior frame state");
}
void Invalid(Action action) { try{action();Verify(false,"invalid accepted");}catch(ArgumentOutOfRangeException){Verify(true,"reject");} }
Invalid(()=>GroupMask.Polygon((0,0),(1,0),(float.NaN,1)));
Invalid(()=>GroupMask.Polygon((0,0),(1,0)));
Invalid(()=>GroupMask.Polygon((0,0),(.5f,.5f),(1,1)));
Invalid(()=>GroupMask.Polygon((1,1),(1,1),(1,1)));
{
    var scene=new RenderScene();
    scene.Mount(Panel("zero").Size(0,80).Mask(GroupMask.Ellipse).Child(Panel("child").Background("#FF0000").OnClick(()=>{})));
    using var image=Render(scene); scene.MovePointer(0,10,false);
    Verify(image.GetPixel(0,10).Alpha==0 && scene.Hovered is null,"empty mask has neither pixels nor hits");
}
Invalid(()=>Panel("bad").GroupBlur(double.PositiveInfinity));Invalid(()=>Panel("bad").Blend((GroupBlend)99));
{
    var s=Solid(independent);s.Arrange(180,140,renderer);using var buffer=new SKBitmap(180,140);using var c=new SKCanvas(buffer);
    for(int i=0;i<128;i++)renderer.Draw(c,s);
    long before=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<512;i++)renderer.Draw(c,s);
    long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Console.WriteLine($"Warm geometric mask: {bytes} managed bytes / 512 draws."); Verify(bytes==0,"no per-frame managed allocations");
}
// Native ownership is not visible in GC byte counts. Keep wrappers alive across eviction and Dispose.
{
    using var scratch=new SKBitmap(32,32); using var canvas=new SKCanvas(scratch);
    var isolated=new SkiaRenderer();
    T Resource<T>(string cacheField,object key) where T:SKObject
    {
        var cache=typeof(SkiaRenderer).GetField(cacheField,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(isolated)!;
        object?[] arguments=[key,null];
        Verify((bool)cache.GetType().GetMethod("TryGetValue")!.Invoke(cache,arguments)!,"cache entry present");
        return (T)arguments[1]!;
    }
    var paths=new List<SKPath>();var filters=new List<SKImageFilter>();
    try
    {
        for(int i=1;i<=40;i++)
        {
            var mask=GroupMask.Polygon((0,0),(1,0),(.5f,1));
            float sigma=i*.125f;
            var scene=new RenderScene();scene.Mount(Panel("scope").Size(30).Mask(mask).GroupBlur(sigma).Background("#CC66FF"));
            scene.Arrange(32,32,isolated);isolated.Draw(canvas,scene);
            paths.Add(Resource<SKPath>("_groupPaths",mask));filters.Add(Resource<SKImageFilter>("_groupFilters",sigma));
        }
        Verify(paths.Take(8).All(p=>p.Handle==0)&&paths.Skip(8).All(p=>p.Handle!=0),"32 polygon cache, evictions disposed");
        Verify(filters.Take(32).All(f=>f.Handle==0)&&filters.Skip(32).All(f=>f.Handle!=0),"8 filters, evictions disposed");
    }
    finally { isolated.Dispose(); }
    Verify(paths.All(p=>p.Handle==0)&&filters.All(f=>f.Handle==0),"Dispose releases all retained handles");
}
Console.WriteLine($"{checks} assertions; {compared} raster/hit comparisons ({ink} painted, {clear} outside); {errors} failures.");
return errors==0?0:1;
