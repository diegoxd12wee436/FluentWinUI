using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks = 0;
void Check(bool condition, string what)
{
    if (!condition) throw new Exception(what);
    checks++;
}
void Near(double result, double expected, string what, double tolerance = .0001) =>
    Check(Math.Abs(result-expected)<tolerance, $"{what}: {result} != {expected}");
void Invalid(Action action)
{
    try {action();} catch(ArgumentException) {checks++;return;}
    throw new Exception("Invalid track accepted");
}
TimeSpan At(double ms) => TimeSpan.FromMilliseconds(ms);

var track = Motion.Keyframes((0,0), (100,1), (250,.5), (400,2));
foreach (var (ms,v) in new (double,double)[]{(-10,0),(0,0),(50,.5),(100,1),(175,.75),(250,.5),(325,1.25),(400,2),(900,2)})
    Near(track.Sample(At(ms)),v,"one-shot timeline");
var loop = Motion.Keyframes(MotionPlayback.Loop, (0,0),(100,1),(200,0));
var ping = Motion.Keyframes(MotionPlayback.PingPong,(0,0),(100,1),(300,2));
Near(loop.Sample(At(225)),.25,"repeat wraps");
Near(ping.Sample(At(450)),1.25,"alternate traverses the actual keyframes backwards");
Near(ping.Sample(At(600)),0,"alternate cycle ends at origin");
var delayed = Motion.Delay(.05,Motion.Delay(.1,track));
Near(delayed.Sample(At(149)),0,"hold initial");
Near(delayed.Sample(At(200)),.5,"delay accumulates");
Near(delayed.Sample(At(550)),2,"delay endpoint");
var easing= Motion.Keyframes((0,0),(200,1,AnimationCurve.EaseIn),(400,0,AnimationCurve.EaseOut));
Check(easing.Sample(At(100))<.5,"first segment easing");
Check(easing.Sample(At(300))<.5,"second segment easing");
MotionKeyframe[] buffer = [(0,0),(100,1),(200,0)];
var immutable = Motion.Keyframes(buffer);
buffer[1]=(100,100);
Near(immutable.Sample(At(100)),1,"snapshot inputs");
var bounce = Motion.Keyframes((0,0),(100,2,AnimationCurve.Spring),(200,1));
Check(bounce.Sample(At(30))>2,"spring preserves overshoot");
var extreme = Motion.Keyframes((0,-(double)float.MaxValue),(100,float.MaxValue,AnimationCurve.Spring));
Check(float.IsFinite((float)extreme.Sample(At(30))),"sample must be finite in DIP range");
Invalid(()=>Motion.Keyframes());
Invalid(()=>Motion.Keyframes((0,0)));
Invalid(()=>Motion.Keyframes((10,0),(100,1)));
Invalid(()=>Motion.Keyframes((0,0),(0,1)));
Invalid(()=>Motion.Keyframes((0,0),(100,1),(99,2)));
Invalid(()=>Motion.Keyframes((0,0),(double.NaN,1)));
Invalid(()=>Motion.Keyframes((0,0),(1,double.PositiveInfinity)));
Invalid(()=>Motion.Keyframes((0,0),(TimeSpan.MaxValue.TotalMilliseconds*2,1)));
Invalid(()=>Motion.Keyframes((MotionPlayback)30,(0,0),(1,1)));

var clock = new FakeClock();
var scene = new RenderScene(clock);
using var renderer = new SkiaRenderer();
using var bitmap = new SKBitmap(180,120);
using var canvas = new SKCanvas(bitmap);

void Draw()
{
    canvas.Clear(SKColors.Transparent);
    renderer.Draw(canvas,scene);
}
void Mount(FluentElement element)
{
    scene.Mount(element);
    scene.Arrange(bitmap.Width,bitmap.Height,renderer);
    Draw();
}

var displacement = Motion.Keyframes((0,0),(100,20),(200,40));
var fade = Motion.Keyframes((0,0),(100,.5),(200,1));
Mount(Panel("stage").Size(180,120).Overlay().Child(
    Panel("mover").Size(20).Bg("#FF0000").Place(10,20).Translate(x:displacement).Opacity(fade),
    Panel("other").Size(20).Bg("#00FF00").Place(100,20).Scale(Motion.Keyframes((0,1),(200,1.2),(300,1))),
    Panel("gradient").Size(40).Place(10,60).Gradient(Motion.Keyframes((0,0),(100,90),(250,180)),("#FF0000",0),("#0000FF",1))));
Check(scene.HasActiveAnimations,"demand at entrance");
Check(bitmap.GetPixel(15,25).Alpha==0,"entrance begins transparent");
clock.Advance(100); Draw();
Check(bitmap.GetPixel(35,25).Red>200 && bitmap.GetPixel(35,25).Alpha is >=125 and <=130,"actual interpolated paint and alpha");
clock.Advance(100); Draw();
Check(bitmap.GetPixel(55,25)==SKColors.Red,"terminal translated pixel");
Check(scene.HasActiveAnimations,"longer track remains active");
clock.Advance(100); Draw();
Check(!scene.HasActiveAnimations,"all one-shot tracks stop requesting frames");
Check(bitmap.GetPixel(55,25)==SKColors.Red,"completion has final pose");
var pixel=bitmap.GetPixel(15,70);
clock.Advance(10000);Draw();
Check(bitmap.GetPixel(55,25)==SKColors.Red && bitmap.GetPixel(15,70)==pixel,"later redraw holds terminal pose");
long baseline=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<1024;i++) _=track.Sample(At(i%400));
long sampling=GC.GetAllocatedBytesForCurrentThread()-baseline;
Check(sampling==0,$"no allocation on hot sampling ({sampling} B)");
for(int i=0;i<12;i++)Draw();
baseline=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<128;i++)Draw();
long idleDraw=GC.GetAllocatedBytesForCurrentThread()-baseline;
Check(!scene.HasActiveAnimations,"redraw never restarts");

scene.PaintMotionEnabled=false;
Draw();
Check(!scene.HasActiveAnimations && bitmap.GetPixel(55,25)==SKColors.Red && bitmap.GetPixel(15,70)==pixel,"reduced motion renders final once pose (including angle/opacity)");
scene.PaintMotionEnabled=true;
Draw();
Check(!scene.HasActiveAnimations && bitmap.GetPixel(55,25)==SKColors.Red && bitmap.GetPixel(15,70)==pixel,
    "reenable preserves completed finite track and gradient");
scene.FinishAnimations();Draw();
Check(!scene.HasActiveAnimations && bitmap.GetPixel(55,25)==SKColors.Red && bitmap.GetPixel(15,70)==pixel,
    "explicit finish after completion does not replay");
scene.Unmount();
// Arranging the native host and its first paint are not necessarily in
// the same frame. All keyframe properties of a projected node must agree.
scene.Mount(Panel("sync").Size(80).Rotate(y:Motion.Keyframes((0,0),(100,30)))
    .Perspective(300).Bg("#FF0000").Opacity(Motion.Keyframes((0,0),(100,1))));
scene.Arrange(bitmap.Width,bitmap.Height,renderer);
clock.Advance(50); Draw();
Check(bitmap.GetPixel(40,40).Alpha is >=125 and <=130,"projected paint tracks share the projection clock");
clock.Advance(50); Draw();
Check(!scene.HasActiveAnimations && bitmap.GetPixel(40,40)==SKColors.Red,"projected mixed tracks settle together");
scene.Unmount();
Mount(Panel("projection").Size(80).Rotate(y:Motion.Keyframes((0,0),(50,10),(100,30))).Perspective(300).Bg("#FF0000"));
Check(scene.HasActiveAnimations,"projected finite track requests frames");
clock.Advance(100); Draw();
Check(!scene.HasActiveAnimations,"projection stops at last keyframe");
var finalBox=scene.Boxes[0].ProjectedBounds;
clock.Advance(1000);Draw();
Check(scene.Boxes[0].ProjectedBounds==finalBox,"projected final pose survives redraw");
scene.PaintMotionEnabled=false;Draw();
Check(scene.Boxes[0].ProjectedBounds==finalBox,"reduced projection retains final");
scene.Unmount();
scene.PaintMotionEnabled=true;
Mount(Panel("mixed").Size(40).Bg("#FF0000").Translate(x:displacement).Scale(Motion.Loop(1,1.1,1)));
clock.Advance(500);Draw();
Check(scene.HasActiveAnimations,"loop still active alongside completed track");
scene.PaintMotionEnabled=false; Draw();
Check(!scene.HasActiveAnimations,"reduced disables loop");
scene.PaintMotionEnabled=true; Draw();
Check(scene.HasActiveAnimations && bitmap.GetPixel(55,15)==SKColors.Red,
    "loop restarts while the finite translation remains completed");
Near(scene.Boxes[0].Node.ResolvePaintTransform(default).ScaleX,1,"loop initial after restart");
Near(scene.Boxes[0].Node.ResolvePaintTransform(default).TranslationX,40,"finite translation held");
scene.FinishAnimations();Draw();
Check(scene.HasActiveAnimations && bitmap.GetPixel(55,15)==SKColors.Red,"explicit finish restarts loop without replaying finite");
Mount(Panel("interrupted").Size(40).Bg("#FF0000").Opacity(fade));
clock.Advance(50);Draw();
Check(bitmap.GetPixel(10,10).Alpha is >=63 and <=65,"interrupted motion is still active");
scene.PaintMotionEnabled=false;Draw();
Check(bitmap.GetPixel(10,10)==SKColors.Red,"reduced mode snaps interrupted animation visually");
scene.PaintMotionEnabled=true;Draw();
Check(bitmap.GetPixel(10,10).Alpha==0 && scene.HasActiveAnimations,"interrupted track follows original restart policy");
clock.Advance(200);Draw();
Check(bitmap.GetPixel(10,10)==SKColors.Red,"interrupted track completes after replay");
scene.Mount(Panel("interrupted").Size(40).Bg("#FF0000").Opacity(fade));
scene.Arrange(bitmap.Width,bitmap.Height,renderer);Draw();
Check(bitmap.GetPixel(10,10).Alpha==0 && scene.HasActiveAnimations,"fresh mount deliberately replays even with same ID");

var visible = new State<bool>(true);
Mount(Panel("visibility-root").Size(180,120).Overlay().Child(
    Panel("hideable").Size(40).Place(0,0).Bg("#FF0000").Opacity(fade).Visibility(()=>visible.Value ? ElementVisibility.Visible : ElementVisibility.Hidden)));
clock.Advance(200);Draw();
Check(bitmap.GetPixel(10,10)==SKColors.Red,"hideable animation complete");
visible.Value=false;scene.Arrange(bitmap.Width,bitmap.Height,renderer);Draw();
Check(bitmap.GetPixel(10,10).Alpha==0,"hidden paint prunes clock");
visible.Value=true;scene.Arrange(bitmap.Width,bitmap.Height,renderer);Draw();
Check(bitmap.GetPixel(10,10)==SKColors.Red && !scene.HasActiveAnimations,"same mounted node stays completed after hide/reopen");


// Full-frame and the actual retained/dirty-region path must agree before and
// after completion, including when the host chooses to redraw a settled track.
var retainedClock = new FakeClock();
var retainedScene = new RenderScene(retainedClock);
var fullScene = new RenderScene(retainedClock);
using var fullRenderer = new SkiaRenderer();
using var incrementalRenderer = new SkiaRenderer();
using var actual = SKSurface.Create(new SKImageInfo(180,120,SKColorType.Rgba8888,SKAlphaType.Premul));
using var expected = SKSurface.Create(new SKImageInfo(180,120,SKColorType.Rgba8888,SKAlphaType.Premul));
FluentElement BuildComparison() => Panel("root").Size(180,120).Bg("#000000").Overlay().Child(
    Panel("a").Size(20).Bg("#FF0055").Place(20,20).Translate(x:displacement),
    Panel("b").Size(20).Bg("#55FF00").Place(20,60).Translate(x:displacement));
retainedScene.Mount(BuildComparison());
fullScene.Mount(BuildComparison());
retainedScene.Arrange(180,120,incrementalRenderer);
fullScene.Arrange(180,120,fullRenderer);
foreach (int step in new[] {0,30,70,42,58,1,500,1000})
{
    retainedClock.Advance(step);
    expected.Canvas.Clear(SKColors.Black);
    int beforeReads = retainedClock.ReadCount;
    fullRenderer.Draw(expected.Canvas,fullScene);
    Check(retainedClock.ReadCount-beforeReads==1,"one clock read per full frame with two tracks");
    Check(incrementalRenderer.TryDrawUpdated(actual.Canvas,retainedScene,default,SKColors.Black,out _),
        "retained route is actually supported");
    using var actualPixels=actual.PeekPixels();
    using var expectedPixels=expected.PeekPixels();
    Check(actualPixels.GetPixelSpan().SequenceEqual(expectedPixels.GetPixelSpan()),"exact raster equality retained/full");
    Check(retainedScene.HasActiveAnimations==fullScene.HasActiveAnimations,"equal clock demand");
}
Check(!fullScene.HasActiveAnimations && !retainedScene.HasActiveAnimations,"retained settles");
retainedScene.PaintMotionEnabled=false;fullScene.PaintMotionEnabled=false;
expected.Canvas.Clear(SKColors.Black);fullRenderer.Draw(expected.Canvas,fullScene);
Check(incrementalRenderer.TryDrawUpdated(actual.Canvas,retainedScene,default,SKColors.Black,out _),"retained reduced frame");
retainedScene.PaintMotionEnabled=true;fullScene.PaintMotionEnabled=true;
expected.Canvas.Clear(SKColors.Black);fullRenderer.Draw(expected.Canvas,fullScene);
Check(incrementalRenderer.TryDrawUpdated(actual.Canvas,retainedScene,default,SKColors.Black,out _),"retained resumed frame");
using(var resumed=actual.PeekPixels()) using(var full=expected.PeekPixels())
    Check(resumed.GetPixelSpan().SequenceEqual(full.GetPixelSpan()),"retained resumed exact raster parity");
Check(!retainedScene.HasActiveAnimations && !fullScene.HasActiveAnimations,"retained and full remain settled");
using(var finalPixels=actual.PeekPixels()) Check(finalPixels.GetPixelColor(65,25).Red>200,"retained terminal pose");

var rng = new Random(5015);
for(int i=0;i<64;i++)
{
    double a=rng.Next(-1000,1000), b=rng.Next(-1000,1000), c=rng.Next(-1000,1000);
    int t1=rng.Next(1,100), t2=t1+rng.Next(1,200);
    var randomTrack=Motion.Keyframes((0,a),(t1,b),(t2,c));
    for(int j=0;j<8;j++)
    {
        int t=rng.Next(t2+40);
        double want=t<=t1 ? a+(b-a)*(double)t/t1 : t<t2 ? b+(c-b)*(double)(t-t1)/(t2-t1) : c;
        Near(randomTrack.Sample(At(t)),want,"seeded interpolation",.0002);
    }
}

Console.WriteLine($"PASS {checks} checks, hot sampling {sampling} B/1024, idle drawn {idleDraw} B/128 draws; no idle frame demand.");

sealed class FakeClock : TimeProvider
{
    long now;
    public override long TimestampFrequency => 1000;
    public int ReadCount {get; private set;}
    public override long GetTimestamp(){ReadCount++;return now;}
    internal void Advance(long milliseconds)=>now+=milliseconds;
}
