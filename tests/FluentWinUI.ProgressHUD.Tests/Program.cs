using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks=0;
void Check(bool condition,string why)
{
    if(!condition) throw new Exception(why);
    checks++;
}
void Invalid(Action action)
{
    try {action();}catch(ArgumentException){checks++;return;}
    catch(InvalidOperationException){checks++;return;}
    throw new Exception("Invalid progress modifier accepted.");
}
var fill=new SKColor(0,255,0);
var track=new SKColor(48,48,48);
var trail=new SKColor(255,0,0);
const string Green="#00FF00", Grey="#303030", Red="#FF0000";
double[] scales=[1,1.25,1.5,2];
FluentElement Placed(FluentElement control,double x=20,double y=20) =>
    Overlay(control.Place(left:x,top:y)).Size(180,140);

Invalid(()=>Panel("bad").Segments(2));
Invalid(()=>ProgressRing("bad").Direction(ProgressDirection.RightToLeft));
Invalid(()=>ProgressBar("bad").Arc());
Invalid(()=>ProgressBar("bad").Segments(0));
Invalid(()=>ProgressBar("bad").Segments(129));
Invalid(()=>ProgressBar("bad").Segments(5,-1));
Invalid(()=>ProgressBar("bad").Segments(5,double.NaN));
Invalid(()=>ProgressBar("bad").Direction((ProgressDirection)77));
Invalid(()=>ProgressRing("bad").Arc(sweep:0));
Invalid(()=>ProgressRing("bad").Arc(sweep:361));
Invalid(()=>ProgressRing("bad").Arc(double.NaN));
Invalid(()=>ProgressRing("bad").Arc(thickness:double.PositiveInfinity));
Invalid(()=>ProgressRing("bad").Arc(thickness:0));
Invalid(()=>ProgressBar("bad").Trail(durationMs:0));
Invalid(()=>ProgressBar("bad").Trail(delayMs:-1));

foreach(double scale in scales)
{
    using var f=new Fixture(scale);
    // Opting into colors alone without overriding them should preserve normal paint.
    foreach(double value in new[] {0d,.35,1})
    {
        f.Mount(Placed(ProgressBar("bar",value).Size(100,10)));
        byte[] normal=f.Bitmap.GetPixelSpan().ToArray();
        f.Mount(Placed(ProgressBar("bar",value).Size(100,10).ProgressColors()));
        Check(normal.AsSpan().SequenceEqual(f.Bitmap.GetPixelSpan()),$"bar default raster {scale} {value}");
        f.Mount(Placed(ProgressRing("ring",value).Size(60)));
        normal=f.Bitmap.GetPixelSpan().ToArray();
        f.Mount(Placed(ProgressRing("ring",value).Size(60).ProgressColors()));
        Check(normal.AsSpan().SequenceEqual(f.Bitmap.GetPixelSpan()),$"ring default raster {scale} {value}");
    }
    var directions=new[] {ProgressDirection.LeftToRight,ProgressDirection.RightToLeft,
        ProgressDirection.TopToBottom,ProgressDirection.BottomToTop};
    foreach(var direction in directions)
    {
        bool vertical=direction is ProgressDirection.TopToBottom or ProgressDirection.BottomToTop;
        bool reversed=direction is ProgressDirection.RightToLeft or ProgressDirection.BottomToTop;
        f.Mount(Placed(ProgressBar("bar",.45).Size(vertical?12:100,vertical?100:12)
            .Direction(direction).Segments(5,4).ProgressColors(Green,Grey)));
        SKColor Point(int along)=>vertical?f.Pixel(26,20+along):f.Pixel(20+along,26);
        Check(Point(reversed?90:10)==fill,$"fill direction {direction} {scale}");
        Check(Point(reversed?10:90)==track,$"track direction {direction} {scale}");
        Check(Point(40).Alpha==0,$"segment gap {direction} {scale}");
        Check(!f.Scene.HasActiveAnimations,"static HUD sleeps");
    }
    // Screen coordinates: positive Skia sweep is clockwise. A negative 180°
    // sweep starts at right and runs upward toward left.
    f.Mount(Placed(ProgressRing("ring",.5).Size(100).Arc(start:0,sweep:-180,thickness:8).ProgressColors(Green,Grey)));
    Check(f.Pixel(102,38)==fill,$"negative sweep first quadrant {scale}");
    Check(f.Pixel(38,38)==track,$"negative sweep unfilled quadrant {scale}");
    Check(f.Pixel(102,102).Alpha==0,$"partial arc not a full ring {scale}");
    f.Mount(Placed(ProgressRing("segments",.5).Size(100).Arc(thickness:8).Segments(4,10).ProgressColors(Green,Grey)));
    Check(f.Pixel(102,38)==fill && f.Pixel(38,38)==track,$"ring segment fill {scale}");
    Check(f.Pixel(70,24).Alpha==0,$"ring seam gap {scale}");
    f.Mount(Placed(ProgressRing("spinner").Size(100).Arc(0,-180,8).Segments(8,4).ProgressColors(Green,Grey)));
    Check(f.Scene.HasActiveAnimations,"indeterminate advanced ring starts");
    for(int frame=0;frame<5;frame++)
    {
        f.Clock.Advance(175);f.Draw();
        Check(f.Pixel(102,102).Alpha==0,"partial spinner stays in authored arc");
    }
    f.Scene.PaintMotionEnabled=false;f.Draw();
    Check(!f.Scene.HasActiveAnimations,"reduced spinner stops");
    f.Scene.PaintMotionEnabled=true;

    var state=new State<double>(.8);
    f.Mount(Placed(ProgressBar("life").Size(100,12).Progress(state).ProgressColors(Green,Grey)
        .Trail(Red,300,100)));
    Check(!f.Scene.NeedsBindingPoll,"observable source avoids binding poll");
    Check(!f.Scene.HasActiveAnimations && f.Pixel(85,26)==fill,"initial value no fake trail");
    int invalidations=0;
    f.Scene.LayoutInvalidated+=()=>invalidations++;
    state.Value=.3;
    Check(invalidations>0,"State changes wake host");
    f.Arrange();f.Draw();
    Check(f.Scene.Boxes.ToArray().Single(x=>x.Node.Id=="life").Node.Control?.ProgressValue==.3 &&
        f.Scene.HasActiveAnimations && f.Pixel(35,26)==fill && f.Pixel(85,26)==trail,"damage draws current and previous");
    f.Clock.Advance(99);f.Draw();
    Check(f.Pixel(85,26)==trail,"trail holds during delay");
    f.Clock.Advance(151);f.Draw();
    Check(f.Pixel(85,26)==track && f.Pixel(55,26)==trail,"trail contracts smoothly");
    state.Value=.1;f.Arrange();f.Draw();
    Check(f.Pixel(55,26)==trail && f.Pixel(85,26)==track,"rapid damage retargets from actual displayed value");
    f.Clock.Advance(400);f.Draw();
    Check(!f.Scene.HasActiveAnimations && f.Pixel(55,26)==track && f.Pixel(25,26)==fill,"trail reaches final and releases clock");
    state.Value=.9;f.Arrange();f.Draw();
    Check(!f.Scene.HasActiveAnimations && f.Pixel(100,26)==fill,"healing snaps");
    state.Value=.2;f.Arrange();f.Draw();
    Check(f.Scene.HasActiveAnimations,"another damage starts");
    f.Scene.PaintMotionEnabled=false;f.Draw();
    Check(!f.Scene.HasActiveAnimations && f.Pixel(85,26)==track,"reduced motion snaps damage");
    f.Scene.PaintMotionEnabled=true;f.Draw();
    Check(!f.Scene.HasActiveAnimations,"re-enable doesn't replay damage");

    state.Value=.9;f.Arrange();f.Draw();
    state.Value=.3;f.Arrange();f.Draw();
    f.Scene.Arrange(180,10,f.Renderer);f.Draw();
    Check(!f.Scene.HasActiveAnimations,"offscreen trail stops requesting frames");
    f.Clock.Advance(1000);f.Arrange();f.Draw();
    Check(!f.Scene.HasActiveAnimations && f.Pixel(85,26)==track,"return visible shows current value without resurrecting trail");
    f.Scene.Unmount();f.Draw();
    int before=invalidations;
    state.Value=.1;
    Check(invalidations==before && !f.Scene.HasActiveAnimations,"unmounted state detached");
}
foreach(double scale in scales)
{
    using var f=new Fixture(scale);
    double? value=.8;
    f.Mount(Placed(Panel("mask").Size(100).Overlay().Mask(GroupMask.Diamond).Child(
        ProgressBar("masked").Size(100,12).Place(0,30).Progress(()=>value)
            .ProgressColors(Green,Grey).Trail(Red,300,100))));
    Check(f.Pixel(25,56).Alpha==0 && f.Pixel(70,56)==fill,"mask clips advanced bar");
    value=.3;f.Draw();
    Check(f.Scene.HasActiveAnimations && f.Pixel(70,56)==trail && f.Pixel(25,56).Alpha==0,"mask clips active trail");
    f.Clock.Advance(400);f.Draw();
    Check(!f.Scene.HasActiveAnimations && f.Pixel(70,56)==track,"masked trail settles");
    int hiddenReads=0;
    f.Mount(Placed(Panel("hidden-mask").Size(100).Overlay().Mask(GroupMask.Diamond).Child(
        ProgressRing("hidden").Size(12).Place(1,1).Progress(()=>{hiddenReads++;return null;})
            .Arc(thickness:3).Segments(3))));
    Check(hiddenReads==0 && !f.Scene.HasActiveAnimations,"wholly masked HUD never samples nor demands frames");
    var source=new State<double?>(double.PositiveInfinity);
    f.Mount(Placed(ProgressBar("extreme").Size(100,10).Progress(source).Segments(128,1000)
        .ProgressColors(Green,Grey).Trail(Red,1,0)));
    Check(f.Scene.Boxes.ToArray().Single(x=>x.Node.Id=="extreme").Node.Control?.ProgressValue==1,"positive infinity clamped");
    source.Value=double.NegativeInfinity;f.Arrange();f.Draw();
    Check(f.Scene.Boxes.ToArray().Single(x=>x.Node.Id=="extreme").Node.Control?.ProgressValue==0,"negative infinity clamped");
    f.Clock.Advance(1);f.Draw();Check(!f.Scene.HasActiveAnimations,"extreme segments trail settles");
    source.Value=double.NaN;f.Arrange();f.Draw();Check(f.Scene.HasActiveAnimations,"NaN uses indeterminate");
    source.Value=.35;f.Arrange();f.Draw();Check(!f.Scene.HasActiveAnimations,"indeterminate to valid snaps");
}
using(var f=new Fixture(1))
{
    var unused=new State<double>(.2);
    var current=new State<double>(.3);
    f.Mount(Placed(ProgressBar("replacement").Progress(unused).Progress(current).Trail(Red)));
    int count=0;f.Scene.LayoutInvalidated+=()=>count++;
    unused.Value=.4;Check(count==0,"replacing binding releases obsolete source");
    current.Value=.5;Check(count==1,"replacement source observed once");
}
// Shared State is intentionally shared, while trail animation ownership is local.
using(var a=new Fixture(1))
using(var b=new Fixture(1))
{
    var state=new State<double?>(.9);
    var view=Placed(ProgressRing("ring").Size(100).Progress(state).Arc(thickness:8)
        .ProgressColors(Green,Grey).Trail(Red,300,100));
    a.Mount(view);b.Mount(view);state.Value=.25;
    a.Arrange();b.Arrange();a.Draw();b.Draw();
    Check(a.Scene.HasActiveAnimations && b.Scene.HasActiveAnimations,"both independent clocks start");
    a.Clock.Advance(400);a.Draw();
    Check(!a.Scene.HasActiveAnimations && b.Scene.HasActiveAnimations,"first completes independently");
    Check(a.Pixel(38,38)==track && b.Pixel(38,38)==trail,"separate ring trail storage");
    state.Value=null;b.Arrange();b.Draw();Check(b.Scene.HasActiveAnimations,"indeterminate transition starts spinner");
    state.Value=.5;b.Arrange();b.Draw();Check(!b.Scene.HasActiveAnimations,"indeterminate to determinate resets trail");
}
// Reentrant callbacks may replace the scene. Progress callbacks must not retain
// or mutate animated state from a stale LayoutBox after that replacement.
using(var f=new Fixture(1))
{
    double? value=.8;
    bool replace=false;
    f.Mount(Placed(ProgressBar("source").Size(100,12).Progress(()=>
    {
        if(replace) {replace=false;f.Scene.Unmount();f.Scene.Mount(Panel("replacement"));f.Arrange();}
        return value;
    }).Trail(Red)));
    replace=true;value=.2;f.Draw();
    Check(f.Scene.Boxes.ToArray().All(x=>x.Node.Id!="source") && !f.Scene.HasActiveAnimations,"source mounted replacement");
    value=.8;
    f.Mount(Placed(ProgressBar("event").Size(100,12).Progress(()=>value).Trail(Red)));
    f.Scene.ControlValueChanged+=(_,_,_)=>
    {
        f.Scene.Unmount();f.Scene.Mount(Panel("new"));f.Arrange();
    };
    value=.2;f.Draw();
    Check(f.Scene.Boxes.ToArray().All(x=>x.Node.Id!="event") && !f.Scene.HasActiveAnimations,"notification mounted replacement");
}
long activeBytes,idleBytes;
using(var f=new Fixture(1))
{
    double? value=1;
    f.Mount(Placed(HStack(
        ProgressBar("linear").Size(56,8).Progress(()=>value).Trail(Red,60000,0).Segments(7),
        ProgressRing("radial").Size(56).Progress(()=>value).Trail(Red,60000,0).Arc(thickness:5).Segments(7))));
    value=.2;f.Draw();
    for(int i=0;i<48;i++){f.Clock.Advance(1);f.Draw();}
    long before=GC.GetAllocatedBytesForCurrentThread();
    int clockReads=f.Clock.Reads;
    for(int i=0;i<128;i++){f.Clock.Advance(1);f.Draw();}
    activeBytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Check(f.Clock.Reads-clockReads==128,"two active indicators use one shared clock read per frame");
    Check(f.Scene.HasActiveAnimations,"measurement inside active trail");
    f.Clock.Advance(60000);f.Draw();
    for(int i=0;i<48;i++)f.Draw();
    before=GC.GetAllocatedBytesForCurrentThread();
    clockReads=f.Clock.Reads;
    for(int i=0;i<128;i++)f.Draw();
    idleBytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Check(f.Clock.Reads==clockReads,"settled indicators never sample the clock on redraw");
    Check(!f.Scene.HasActiveAnimations,"measurement inside idle HUD");
    Check(activeBytes==0 && idleBytes==0,$"hot HUD allocations active={activeBytes}, idle={idleBytes}");
}
if(args.Contains("--gl")) Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(GpuProgressProof.Run()));
Console.WriteLine($"PASS {checks} HUD checks; warm active {activeBytes} B/128 frames; idle {idleBytes} B/128 redraws.");

sealed class FakeClock:TimeProvider
{
    long now;
    public override long TimestampFrequency=>1000;
    public int Reads {get;private set;}
    public override long GetTimestamp(){Reads++;return now;}
    internal void Advance(long ms)=>now+=ms;
}
sealed class Fixture:IDisposable
{
    readonly double scale;
    public FakeClock Clock {get;}=new();
    public RenderScene Scene {get;}
    public SkiaRenderer Renderer {get;}=new();
    public SKBitmap Bitmap {get;}
    readonly SKCanvas canvas;
    public Fixture(double scale)
    {
        this.scale=scale;Scene=new(Clock);Bitmap=new((int)Math.Ceiling(180*scale),(int)Math.Ceiling(140*scale));
        canvas=new(Bitmap);canvas.Scale((float)scale);
    }
    public void Mount(FluentElement view){Scene.Unmount();Scene.Mount(view);Arrange();Draw();}
    public void Arrange()=>Scene.Arrange(180,140,Renderer);
    public void Draw(){canvas.Clear(SKColors.Transparent);Renderer.Draw(canvas,Scene);}
    public SKColor Pixel(double x,double y)=>Bitmap.GetPixel((int)(x*scale),(int)(y*scale));
    public void Dispose(){Scene.Unmount();canvas.Dispose();Bitmap.Dispose();Renderer.Dispose();}
}
