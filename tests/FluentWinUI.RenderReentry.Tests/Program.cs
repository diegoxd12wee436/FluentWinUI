using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

int failures=0, passes=0;
void Verify(bool okay,string what) { if(!okay) throw new InvalidOperationException(what); }
void Case(string name,Action run)
{
    try { run(); passes++; Console.WriteLine($"PASS {name}"); }
    catch(Exception ex) { failures++; Console.WriteLine($"FAIL {name}: {ex}"); }
}
using var renderer = new SkiaRenderer();
using var bitmap = new SKBitmap(320,240);
using var canvas = new SKCanvas(bitmap);
void Draw(RenderScene s) { canvas.Clear(SKColors.Transparent); renderer.Draw(canvas,s); Verify(canvas.SaveCount==1,"unbalanced canvas"); }
FluentElement Destination(bool projected) => projected
    ? Panel("next").Size(180,100).Overlay().Child(Panel("badge").Size(60,60).Center().Depth(15).Background("#00FF00"))
    : Panel("next").Size(180,100).Background("#00FF00");

foreach(bool projected in new[]{false,true})
foreach(bool switchComposition in new[]{false,true})
{
    Case($"progress notification -> {(switchComposition ? (projected ? "ordered smaller scene" : "flat smaller scene") : "control")} ", () =>
    {
        var scene = new RenderScene();
        double value=.25;
        scene.Mount(Panel("page").Width(200).Child(
            ProgressBar("progress", .25).Progress(()=>value),
            Panel("row1").Height(30).Background("#FF0000"),
            Panel("row2").Height(30).Background("#FF0000"),
            Panel("row3").Height(30).Background("#FF0000")));
        scene.Arrange(320,240,renderer);
        Draw(scene);
        int notifications=0;
        scene.ControlValueChanged += (node,from,to) =>
        {
            if(node.Id!="progress") return;
            notifications++;
            if (switchComposition)
            {
                scene.Mount(Destination(projected));
                scene.Arrange(320,240,renderer);
            }
        };
        value=.75;
        Draw(scene);
        Verify(notifications==1,"progress change must notify exactly once");
        if(switchComposition)
        {
            Verify(scene.Boxes[0].Node.Id=="next","expected replacement");
            Draw(scene);
            Verify(bitmap.GetPixel(projected?90:10,projected?50:10).Green>200,"new content failed to paint after replacement");
        }
    });
}

foreach(bool replace in new[]{false,true})
{
    Case($"focus animation notification -> {(replace?"smaller ordered scene":"control")}", () =>
    {
        var clock=new FakeClock();
        var scene=new RenderScene(clock);
        scene.Mount(Panel("page").Width(240).Child(
            Panel("flip").Size(200,100).Child(Panel("front").Size(200,100).Background("#FF0000"))
                .Back(Panel("back").Size(200,100).Background("#0000FF")).FlipOnClick(),
            Panel("extra").Size(40,20),Panel("extra2").Size(40,20)));
        scene.Arrange(320,240,renderer);
        var owner=scene.Boxes.ToArray().Single(b=>b.Node.Id=="flip").Node;
        Verify(scene.FocusNode(owner),"flip must be focusable");
        Verify(scene.Activate(owner),"flip must activate");
        int events=0;
        scene.FocusChanged+=()=>
        {
            if(scene.Focused is not null) return;
            events++;
            if(replace)
            {
                scene.Mount(Destination(true));
                scene.Arrange(320,240,renderer);
            }
        };
        clock.Advance(160);
        Draw(scene);
        Verify(events==1,"edge-on flip should drop focus exactly once");
        if(replace)
        {
            Verify(scene.Boxes[0].Node.Id=="next","expected replacement");
            Draw(scene);
            Verify(bitmap.GetPixel(90,50).Green>200,"new content failed to paint after replacement");
        }
    });
}

// The retained-raster path has its own pre-sampling cached indices.
foreach(bool preserve in new[]{false,true})
foreach(bool replace in new[]{false,true})
{
    Case($"retained ({(preserve?"preserved":"offscreen")}) focus -> {(replace?"smaller ordered scene":"control")}", () =>
    {
        using var target=SKSurface.Create(new SKImageInfo(320,240,SKColorType.Bgra8888,SKAlphaType.Premul));
        var clock=new FakeClock();
        var scene=new RenderScene(clock);
        scene.Mount(Panel("page").Width(240).Child(
            Panel("turn").Size(180,96).Rotate(y:Motion.Loop(0,180,1)).Background("#FF0000").OnClick(()=>{}),
            Panel("rounded1").Size(60,30).BorderRadius(8).Background("#0000FF"),
            Panel("rounded2").Size(60,30).BorderRadius(8).Background("#0000FF")));
        scene.Arrange(320,240,renderer);
        var turn=scene.Boxes.ToArray().Single(b=>b.Node.Id=="turn").Node;
        Verify(scene.FocusNode(turn),"turn must be focusable");
        Verify(renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _,null,preserve),"retained should be initially eligible");
        int events=0;
        scene.FocusChanged+=()=>
        {
            if(scene.Focused is not null) return;
            events++;
            if(replace)
            {
                scene.Mount(Destination(true));
                scene.Arrange(320,240,renderer);
            }
        };
        clock.Advance(650);
        if(!renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _,null,preserve))
        {
            target.Canvas.Clear(SKColors.Transparent);
            renderer.Draw(target.Canvas,scene);
        }
        Verify(events==1,"backface turn should drop focus exactly once");
        Verify(target.Canvas.SaveCount==1,"retained canvas balanced");
        if(replace)
        {
            Verify(scene.Boxes[0].Node.Id=="next","replacement survived");
            // Re-render next frame and check actual replacement appears.
            if(!renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _,null,preserve))
            {
                target.Canvas.Clear(SKColors.Transparent);
                renderer.Draw(target.Canvas,scene);
            }
            using var snapshot=target.Snapshot();
            using var pixels=SKBitmap.FromImage(snapshot);
            Verify(pixels.GetPixel(90,50).Green>200,"new content must be visible on next frame");
        }
        renderer.ReleaseRetainedFrame();
    });
}

// Focus (and cooperative async cancellation) can occur while virtual
// rows are detached in the middle of a scroll layout transaction.
foreach(bool cancelWork in new[]{false,true})
foreach(bool replace in new[]{false,true})
{
    Case($"virtual eviction {(cancelWork?"async cancellation":"focus lost")} -> {(replace?"replace":"control")}", () =>
    {
        var scene=new RenderScene();
        int events=0;
        void OnEviction()
        {
            events++;
            if(replace)
            {
                scene.Mount(Destination(false));
                scene.Arrange(320,240,renderer);
            }
        }
        scene.Mount(VirtualList("list",100,32,i=>
        {
            var button=Button($"row-{i}").Text($"Row {i}").Height(32);
            if (cancelWork && i==0)
                button.OnClickAsync(async token=>
                {
                    var done=new TaskCompletionSource();
                    using var registration=token.Register(()=>{ OnEviction(); done.TrySetResult(); });
                    await done.Task;
                });
            else button.OnClick(()=>{});
            return button;
        }).Size(220,128));
        scene.Arrange(320,240,renderer);
        var row=scene.Boxes.ToArray().Single(b=>b.Node.Id=="row-0").Node;
        var owner=scene.Boxes[0].Node;
        if(cancelWork) Verify(scene.Activate(row),"async row must activate");
        else
        {
            Verify(scene.FocusNode(row),"first row must focus");
            scene.FocusChanged+=()=>{if(scene.Focused is null)OnEviction();};
        }
        Verify(scene.ScrollTo(owner,1000),"scroll must displace realized row");
        scene.Arrange(320,240,renderer);
        Verify(events==1,"eviction notification exactly once");
        if(replace)
        {
            Verify(scene.Boxes.Length==1 && scene.Boxes[0].Node.Id=="next","replacement must remain arranged without stale rows");
            Draw(scene);
            Verify(bitmap.GetPixel(10,10).Green>200,"replacement must be painted");
        }
        else
        {
            Verify(scene.Boxes[0].Node.Id=="list" && scene.Boxes.ToArray().All(b=>b.Node.Id!="row-0"),"row eviction expected");
        }
    });
}

// A retained dynamic leaf can run a normal synchronous paint callback.
// Mutating its layout must discard the cached frame, restore the canvas,
// request one fresh frame, and let the caller use the ordinary full fallback.
foreach(bool preserve in new[]{false,true})
foreach(bool arrangeInCallback in new[]{false,true})
{
    Case($"retained opacity remount preserve={preserve} arrange={arrangeInCallback}", () =>
    {
        using var target=SKSurface.Create(new SKImageInfo(320,240,SKColorType.Bgra8888,SKAlphaType.Premul));
        var scene=new RenderScene();
        bool replace=false;
        int calls=0, notifications=0;
        scene.Mount(Panel("owner").Width(240).Child(
            Panel("moving").Size(180,96).Background("#FF0000").Opacity(()=>
            {
                if(replace)
                {
                    replace=false;
                    calls++;
                    scene.Mount(Destination(false));
                    if(arrangeInCallback) scene.Arrange(320,240,renderer);
                }
                return 1;
            }), Panel("extra").Size(60,30).BorderRadius(8)));
        scene.Arrange(320,240,renderer);
        Verify(renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out _,null,preserve),"retained initially eligible");
        scene.LayoutInvalidated+=()=>notifications++;
        replace=true;
        Verify(!renderer.TryDrawUpdated(target.Canvas,scene,default,SKColors.Transparent,out int painted,null,preserve) && painted==0,
            "interrupted retained frame must return false and publish no counts");
        Verify(calls==1 && notifications==1,"paint callback and fresh frame request exactly once");
        Verify(target.Canvas.SaveCount==1,"interrupted retained canvas balanced");
        if(!arrangeInCallback) scene.Arrange(320,240,renderer);
        target.Canvas.Clear(SKColors.Transparent);renderer.Draw(target.Canvas,scene);
        using var image=target.Snapshot();using var pixels=SKBitmap.FromImage(image);
        Verify(pixels.GetPixel(10,10).Green>200,"fresh replacement painted");
        Verify(calls==1 && notifications==1 && target.Canvas.SaveCount==1,"no extra callback/retry");
        renderer.ReleaseRetainedFrame();
    });
}

Case("direct progress unmount without arrange", () =>
{
    var scene=new RenderScene();double value=.25;int events=0, requests=0;
    scene.Mount(Panel("page").Width(200).Child(ProgressBar("progress",.25).Progress(()=>value),Panel("tail").Height(30)));
    scene.Arrange(320,240,renderer);Draw(scene);
    scene.ControlValueChanged+=(node,_,_)=>{if(node.Id=="progress"){events++;scene.Unmount();}};
    scene.LayoutInvalidated+=()=>requests++;
    value=.8;Draw(scene);
    Verify(scene.Boxes.IsEmpty && events==1 && requests==1,"unmount must cancel old frame and request next once");
    scene.Mount(Destination(false));scene.Arrange(320,240,renderer);Draw(scene);
    Verify(bitmap.GetPixel(10,10).Green>200 && events==1,"next scene paints after one interruption");
});

Console.WriteLine($"Render/layout reentry: {passes} passes, {failures} failures");
return failures==0?0:1;

sealed class FakeClock:TimeProvider
{
    private long _ticks;
    public override long TimestampFrequency=>1000;
    public override long GetTimestamp()=>_ticks;
    public void Advance(int ms)=>_ticks+=ms;
}
