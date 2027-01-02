using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks = 0;
void Check(bool ok,string what)
{
    if (!ok) throw new Exception(what);
    checks++;
}
void Near(double value,double expected,string what,double tolerance = .0001) =>
    Check(Math.Abs(value-expected) <= tolerance, $"{what}: {value} != {expected}");
void Invalid(Action action)
{
    try { action(); } catch (ArgumentException) { checks++; return; }
    throw new Exception("Invalid input accepted.");
}
var clock = new FakeClock();
var scene = new RenderScene(clock);
using var renderer = new SkiaRenderer();
using var bitmap = new SKBitmap(180,140);
using var canvas = new SKCanvas(bitmap);
void Draw()
{
    canvas.Clear(SKColors.Transparent);
    renderer.Draw(canvas,scene);
}
void Arrange() => scene.Arrange(180,140,renderer);
void Mount(FluentElement element) { scene.Mount(element); Arrange(); Draw(); }
RenderNode Node(string id)
{
    foreach (ref readonly var box in scene.Boxes) if (box.Node.Id == id) return box.Node;
    throw new Exception("Missing node "+id);
}
void Step(int ms) { clock.Advance(ms); Draw(); }
var position = new State<double>(0);
var selected = new State<bool>(false);
int notifications = 0;
scene.LayoutInvalidated += () => notifications++;
Mount(Panel("root").Size(180,140).Overlay().Child(
    Panel("moving").Size(20).Place(10,20).Bg("#FF0000")
        .AnimateOnChange(position,MotionProperty.TranslateX,ms:200,curve:AnimationCurve.Linear)
        .AnimateOnChange(selected,MotionProperty.Opacity,whenTrue:1,whenFalse:.5,ms:300,curve:AnimationCurve.Linear),
    Panel("sibling").Size(20).Place(20,80).Bg("#00FF00")
        .AnimateOnChange(position,MotionProperty.TranslateX,ms:400,curve:AnimationCurve.Linear)));
var moving = Node("moving");
var brother = Node("sibling");
Check(!scene.HasActiveAnimations,"initial observable target is immediate");
Near(moving.ResolvePaintOpacity(),.5,"initial bool target");
Check(bitmap.GetPixel(15,25).Red>200 && bitmap.GetPixel(15,25).Alpha is >=126 and <=129,"initial rendered alpha");
int n = notifications;
position.Value=60;
Check(notifications==n+1,"two elements share one State subscription");
selected.Value=true;
Check(notifications==n+2,"bool change invalidates without polling");
Check(!scene.NeedsBindingPoll,"State animation never requests delegate polling");
Arrange();
long version = scene.LayoutVersion;
Draw();
Near(moving.ResolvePaintTransform().TranslationX,0,"retarget starts at old pose");
Step(50);
Near(moving.ResolvePaintTransform().TranslationX,15,"first linear segment");
Near(brother.ResolvePaintTransform().TranslationX,7.5,"longer sibling segment");
Near(moving.ResolvePaintOpacity(),.5+.5/6,"independent property timing");
Check(bitmap.GetPixel(30,25).Red>200,"actual moving pixels");
Check(scene.LayoutVersion==version,"frames do not re-arrange");
position.Value=20;
Arrange(); Draw();
Near(moving.ResolvePaintTransform().TranslationX,15,"interrupt exactly continuous");
Near(brother.ResolvePaintTransform().TranslationX,7.5,"sibling retarget continuous");
Step(100);
Near(moving.ResolvePaintTransform().TranslationX,17.5,"new target sampled");
Near(brother.ResolvePaintTransform().TranslationX,10.625,"sibling uses own duration");
Near(moving.ResolvePaintOpacity(),.75,"retargeting translation does not reset opacity");
position.Value=double.NaN;
Arrange(); Step(100);
Near(moving.ResolvePaintTransform().TranslationX,20,"invalid runtime numeric input keeps last valid target");
Check(scene.HasActiveAnimations,"other tracks still running");
Step(200);
Near(brother.ResolvePaintTransform().TranslationX,20,"sibling endpoint");
Near(moving.ResolvePaintOpacity(),1,"bool endpoint");
Check(!scene.HasActiveAnimations,"all settled");
position.Value=20;
Draw();
Check(!scene.HasActiveAnimations,"unchanged state remains idle");
position.Value=double.PositiveInfinity; Arrange(); Draw();
Near(moving.ResolvePaintTransform().TranslationX,20,"infinite source ignored");
Check(!scene.HasActiveAnimations,"invalid input cannot keep clock running");
position.Value=70; Arrange(); Draw(); Step(25);
scene.PaintMotionEnabled=false;
Draw();
Near(moving.ResolvePaintTransform().TranslationX,70,"reduced motion snaps active track");
Check(!scene.HasActiveAnimations,"no animation demand reduced");
position.Value=40; Arrange(); Draw();
Near(moving.ResolvePaintTransform().TranslationX,40,"new target immediate reduced");
scene.PaintMotionEnabled=true; Draw();
Check(!scene.HasActiveAnimations,"old motion does not revive");
position.Value=10; Arrange(); Draw(); Step(50);
scene.FinishAnimations(); Draw();
Near(moving.ResolvePaintTransform().TranslationX,10,"explicit finish holds final target");
Check(!scene.HasActiveAnimations,"explicit finish never restarts");
scene.SetActionsAttached(false);
n=notifications;position.Value=55;
Check(notifications==n,"detached node cannot notify host");
Draw();
Near(moving.ResolvePaintTransform().TranslationX,55,"detached sampled final");
Check(!scene.HasActiveAnimations,"detached state tracks no clock");
scene.SetActionsAttached(true); Arrange(); Draw();
position.Value=65; Arrange(); Draw();
Check(scene.HasActiveAnimations,"reattach subscribes and new change animates");
scene.Unmount();
n=notifications;position.Value=0;
Check(notifications==n,"unmount releases state subscription");
Check(!scene.HasActiveAnimations,"unmount cancels active clocks");

// State and one-shot entry were active when the same node collapsed.
var shown = new State<bool>(true);
var hiddenTrack = new State<double>(0);
Mount(Panel("collapsible").Size(30).Bg("#FF0000").Visible(shown).Enter(Entrance.Fade,200)
    .AnimateOnChange(hiddenTrack,MotionProperty.TranslateX,ms:200,curve:AnimationCurve.Linear));
hiddenTrack.Value=20;Arrange();Draw();Step(50);
shown.Value=false;Arrange();Draw();
Check(scene.Boxes.Length==0 && !scene.HasActiveAnimations,"collapsed branch has no frame demand");
scene.PaintMotionEnabled=false;scene.PaintMotionEnabled=true;
shown.Value=true;Arrange();Draw();
Near(Node("collapsible").ResolvePaintTransform().TranslationX,20,"collapsed active retarget finishes across reduced-mode change");
Near(Node("collapsible").ResolvePaintOpacity(),1,"collapsed entrance does not revive after reduced motion");
Check(!scene.HasActiveAnimations,"formerly hidden state motion stays settled");

// Default spring, bool/numeric clamps, and zero-duration option.
var visual = new State<double>(1);
Mount(Panel("s").Size(30).AnimateOnChange(visual,MotionProperty.Scale));
visual.Value=2; Arrange(); Draw(); Step(75);
Check(Node("s").ResolvePaintTransform().ScaleX>2,"default damped spring overshoots");
double before=Node("s").ResolvePaintTransform().ScaleX;
visual.Value=1.2; Arrange(); Draw();
Near(Node("s").ResolvePaintTransform().ScaleX,before,"overshoot interruption follows rendered pose");
Step(Motion.Slow);
Near(Node("s").ResolvePaintTransform().ScaleX,1.2,"spring settles exactly");
visual.Value=-1; Arrange(); Draw();
Near(Node("s").ResolvePaintTransform().ScaleX,1.2,"invalid scale ignored");
Mount(Panel("instant").Size(40).AnimateOnChange(visual,MotionProperty.Rotate,ms:0));
visual.Value=180; Arrange(); Draw();
Near(Node("instant").ResolvePaintTransform().Rotation,180,"ms zero immediate target");
Check(!scene.HasActiveAnimations,"ms zero no demand");

Invalid(()=>Panel().AnimateOnChange(visual,(MotionProperty)77));
Invalid(()=>Panel().AnimateOnChange(visual,MotionProperty.Rotate,ms:-1));
Invalid(()=>Panel().AnimateOnChange(selected,MotionProperty.Scale,whenTrue:0,whenFalse:1));
Invalid(()=>Panel().AnimateOnChange(selected,MotionProperty.Opacity,whenTrue:1,whenFalse:2));
Invalid(()=>Panel().Enter((Entrance)77));
Invalid(()=>Panel().Enter(Entrance.Fade,-1));

// Entrance style does not allocate a State binding. Every mount is independent.
foreach(var effect in Enum.GetValues<Entrance>())
{
    var entrance = Panel("enter").Size(50).Bg("#FF0000").Enter(effect,200);
    Mount(entrance);
    Check(scene.HasActiveAnimations,$"{effect} initial frame");
    Check(bitmap.GetPixel(25,25).Alpha==0,$"{effect} starts transparent");
    Step(80);
    Check(bitmap.GetPixel(25,25).Alpha>0,$"{effect} paints interpolated image");
    Step(120);
    Check(bitmap.GetPixel(25,25)==SKColors.Red && !scene.HasActiveAnimations,$"{effect} terminal");
    Step(1000);
    Check(bitmap.GetPixel(25,25)==SKColors.Red && !scene.HasActiveAnimations,$"{effect} retains final");
    Mount(entrance);
    Check(bitmap.GetPixel(25,25).Alpha==0 && scene.HasActiveAnimations,$"{effect} fresh mount");
    scene.PaintMotionEnabled=false; Draw();
    Check(bitmap.GetPixel(25,25)==SKColors.Red && !scene.HasActiveAnimations,$"{effect} reduced snaps");
    scene.PaintMotionEnabled=true; Draw();
    Check(bitmap.GetPixel(25,25)==SKColors.Red && !scene.HasActiveAnimations,$"{effect} never revives");
}
Mount(Panel("disabled-entry").Size(20).Bg("#FF0000").Enter(Entrance.Fade,0));
Check(bitmap.GetPixel(10,10)==SKColors.Red && !scene.HasActiveAnimations,"zero-duration entry immediate");

// Setter precedence and typed API chains: replacing one property leaves
// other tracks intact and removes stale State subscriptions.
var stale=new State<double>(1);
var current=new State<double>(10);
Mount(Panel("precedence").Size(30)
    .Scale(Motion.Loop(1,2,1)).AnimateOnChange(stale,MotionProperty.Scale)
    .AnimateOnChange(current,MotionProperty.TranslateX,ms:100,curve:AnimationCurve.Linear)
    .Scale(1.5).AnimateOnChange(selected,MotionProperty.RotateY,whenTrue:15,whenFalse:0)
    .Rotate(y:0));
Near(Node("precedence").ResolvePaintTransform().ScaleX,1.5,"constant after state wins");
Check(!scene.HasActiveAnimations,"replaced old Motion.Loop no demand");
n=notifications; stale.Value=2;selected.Value=!selected.Value;
Check(notifications==n,"replaced state tracks unsubscribed");
current.Value=30;Arrange();Draw();Step(100);
Near(Node("precedence").ResolvePaintTransform().TranslationX,30,"independent translation remains");
Mount(Panel("replaced").Size(30)
    .AnimateOnChange(stale,MotionProperty.Scale)
    .AnimateOnChange(current,MotionProperty.Scale,ms:0));
n=notifications; stale.Value=3;
Check(notifications==n,"same-property state replacement releases old source");
Near(Node("replaced").ResolvePaintTransform().ScaleX,30,"new source owns same property");
FluentSlider typed = ValueSlider("typed",25).Enter(Entrance.Pop)
    .AnimateOnChange(current,MotionProperty.TranslateX).OnChange(_ => { });
Check(typed.GetType()!=typeof(FluentElement),"typed chain remains typed");

// An opacity-changing group still paints its mask correctly and cannot certify
// its children as opaque geometry for a projected layer behind it.
var maskAlpha = new State<double>(1);
Mount(Panel("masked-parent").Size(100).Mask(GroupMask.Diamond).Overlay()
    .AnimateOnChange(maskAlpha,MotionProperty.Opacity,ms:200,curve:AnimationCurve.Linear)
    .Child(Panel("masked-child").Size(100).Bg("#FF0000")));
maskAlpha.Value=0;Arrange();Draw();Step(100);
Check(bitmap.GetPixel(50,50).Alpha is >=126 and <=129 && bitmap.GetPixel(0,0).Alpha==0,
    "group mask and state opacity share composition");
Step(100);
Check(bitmap.GetPixel(50,50).Alpha==0 && !scene.HasActiveAnimations,"mounted decorative fade-out settles, no automatic removal");
maskAlpha.Value=1;Arrange();Draw();Step(200);
Check(bitmap.GetPixel(50,50)==SKColors.Red,"decorative fade-in after exit correct");

// Entry clipping and zero-demand when wholly outside a group mask.
visual.Value=1;
var hidden = new State<double>(0);
Mount(Panel("masked").Size(100).Mask(GroupMask.Diamond).Overlay().Child(
    Panel("off").Place(0,0).Size(6).Bg("#FF0000").Enter(Entrance.Fade)
        .AnimateOnChange(hidden,MotionProperty.Opacity)));
int reads=clock.ReadCount;
hidden.Value=1; Arrange();
Draw();
Check(!scene.HasActiveAnimations && clock.ReadCount==reads,"clipped entry/state: zero demand and zero timestamp");

// Two projected properties changed together at arrange; draw may arrive late.
// Picking follows the projected rotation, including disappearance at the edge.
var turn=new State<double>(0);
var clicks=0;
scene.Mount(Panel("card").Size(80).Perspective(250).Bg("#FF0000").OnClick(()=>clicks++)
    .AnimateOnChange(turn,MotionProperty.RotateY,ms:200,curve:AnimationCurve.Linear));
Arrange(); Draw();
var card=Node("card");
var initialBounds=card.ProjectedBounds;
turn.Value=70; Arrange(); Draw();
Check(scene.HasActiveAnimations,"projected state retarget active");
Step(100);
Check(card.ProjectedBounds.Width<initialBounds.Width && card.ProjectedBounds.Width>30,"projection updates continuously");
Check(card.TryProject(40,40,out float px,out float py),"projected center");
scene.PressPointer(px,py); scene.ReleasePointer(px,py)?.Invoke();
Check(clicks==1,"visible projected click");
Step(100);
var finalBounds=card.ProjectedBounds;
Check(finalBounds.Width<initialBounds.Width && !scene.HasActiveAnimations,"projected state settled");
scene.PressPointer(2,40);scene.ReleasePointer(2,40)?.Invoke();
Check(clicks==1,"outside projected quad not clickable");
turn.Value=0; Arrange(); Draw(); Step(50);
var interrupted=card.ProjectedBounds;
turn.Value=100; Arrange(); Draw();
Check(card.ProjectedBounds==interrupted,"projected retarget continuity");
Step(200);
Check(!card.IsPlaneVisible && !scene.HasActiveAnimations && !scene.FocusNode(card),"back-facing projected element non-interactive");
scene.PaintMotionEnabled=false;
turn.Value=0; Arrange(); Draw();
Check(card.IsPlaneVisible && card.ProjectedBounds==initialBounds && !scene.HasActiveAnimations,"reduced projected final and hit geometry");
scene.PaintMotionEnabled=true;

var linked=new State<double>(0);
scene.Mount(Panel("coupled").Size(80).Perspective(300).Bg("#FF0000")
    .AnimateOnChange(linked,MotionProperty.RotateY,ms:100,curve:AnimationCurve.Linear)
    .AnimateOnChange(linked,MotionProperty.Opacity,ms:100,curve:AnimationCurve.Linear));
Arrange(); Draw();
linked.Value=1;Arrange();clock.Advance(50);Draw();
Near(Node("coupled").ResolvePaintOpacity(),.5,"mixed projected and paint state share arrange timestamp");
Check(bitmap.GetPixel(40,40).Alpha is >=126 and <=129,"visible mixed state midway raster");
Step(50);Check(!scene.HasActiveAnimations,"coupled endpoint");

// Reused builder templates don't share mounted samples. Windows hosts are not needed.
var independent = new State<double>(0);
var template=Panel("animated").Size(20).Bg("#FF0000")
    .AnimateOnChange(independent,MotionProperty.TranslateX,ms:200,curve:AnimationCurve.Linear);
FluentElement BuildTemplate() => Panel("root").Size(100).Overlay().Child(template);
Mount(BuildTemplate());
var old=Node("animated"); independent.Value=30; Arrange(); Draw(); Step(75);
var secondClock=new FakeClock();
var secondScene=new RenderScene(secondClock);
secondScene.Mount(BuildTemplate());secondScene.Arrange(100,100,renderer);renderer.Draw(canvas,secondScene);
Near(secondScene.Boxes[1].Node.ResolvePaintTransform().TranslationX,30,"second mount initializes independently");
Near(old.ResolvePaintTransform().TranslationX,11.25,"first mount unchanged by second");
scene.ReplaceComposition(secondScene);Arrange();Draw();
Near(Node("animated").ResolvePaintTransform().TranslationX,30,"replacement starts fresh target");
Check(!scene.HasActiveAnimations,"replacement cancels old animation");
secondScene.Unmount();

// Reentrant draw can replace a scene via State listeners; old frame must not
// resurrect the removed state track or corrupt the next frame.
var replace = new State<double>(0);
bool armed=false;
scene.LayoutInvalidated += () =>
{
    if (armed) { armed=false;scene.Mount(Panel("safe").Size(20).Bg("#00FF00"));Arrange(); }
};
Mount(Panel("reentry").Size(100).Overlay().Child(
    Panel("tracked").Size(40).AnimateOnChange(replace,MotionProperty.Scale)
        .Bg("#FF0000"),
    Panel("trigger").Size(20).Draw(d=> { if(armed) replace.Value=1; })));
armed=true;Draw();Draw();
Check(scene.Boxes.Length==1 && Node("safe")!=null && !scene.HasActiveAnimations,"reentrant State-driven replacement stable");
Check(bitmap.GetPixel(10,10)==SKColors.Lime,"replacement frame visible");

// A popup owns only its own samples. Dismissing while both tracks are
// active leaves the underlying animation running and releases popup bindings.
var baseState=new State<double>(0);
var popupState=new State<double>(0);
Mount(Panel("base").Size(50).Bg("#FF0000")
    .AnimateOnChange(baseState,MotionProperty.TranslateX,ms:200,curve:AnimationCurve.Linear));
scene.ShowPopup(Panel("popup").Size(40).Bg("#00FF00")
    .AnimateOnChange(popupState,MotionProperty.TranslateX,ms:300,curve:AnimationCurve.Linear));
Arrange();Draw();
baseState.Value=20;popupState.Value=30;Arrange();Draw();Step(50);
Check(scene.HasActiveAnimations,"both base and popup active");
Check(scene.DismissPopup(),"dismiss active state popup");Arrange();Draw();
Near(Node("base").ResolvePaintTransform().TranslationX,5,"dismiss does not cancel sibling track");
n=notifications;popupState.Value=60;
Check(notifications==n,"dismissed popup State detached after arrangement");
Step(150);
Near(Node("base").ResolvePaintTransform().TranslationX,20,"base track completed");
Check(!scene.HasActiveAnimations,"popup leaves no ghost demand");

// Realize only viewport rows; stopping an animation must not create new rows.
// Eviction drops its subscription and re-entry uses a fresh current State.
var rowStates=Enumerable.Range(0,1000).Select(_=>new State<double>(1)).ToArray();
int realized=0;
Mount(VirtualList("rows",rowStates.Length,20,i=>
    {
        realized++;
        return Panel($"row{i}").Size(90,20).Bg("#FF0000")
            .AnimateOnChange(rowStates[i],MotionProperty.Scale,ms:200,curve:AnimationCurve.Linear);
    }).Size(100,60));
Check(realized<30,"small realized row count");
rowStates[0].Value=1.5;Arrange();Draw();Step(50);
Near(Node("row0").ResolvePaintTransform().ScaleX,1.125,"realized row state animates");
var list=Node("rows");
Check(scene.ScrollTo(list,600),"scroll away from active row");Arrange();Draw();
Check(!scene.HasActiveAnimations,"evicted state row leaves no demand");
n=notifications;rowStates[0].Value=1.8;
Check(notifications==n,"evicted row State unsubscribed");
int oldRealized=realized;
scene.FinishAnimations();
Check(realized==oldRealized,"finish does not invoke virtual factory");
Check(scene.ScrollTo(list,0),"scroll row back");Arrange();Draw();
Near(Node("row0").ResolvePaintTransform().ScaleX,1.8,"re-realization initializes latest value");
Check(!scene.HasActiveAnimations,"evicted animation not resumed");

// Same mounted fixture through full and retained renderer entry points, including
// fast retarget, multiple DPI values, final and reduced frames.
var shared=new State<double>(0);
FluentElement Comparison() => Panel("root").Size(180,140).Bg("#000000").Overlay().Child(
    Panel("a").Size(20).Place(10,20).Bg("#FF0000")
        .AnimateOnChange(shared,MotionProperty.TranslateX,ms:200,curve:AnimationCurve.Linear),
    Panel("b").Size(20).Place(10,60).Bg("#00FF00").Enter(Entrance.Rise,200)
        .AnimateOnChange(shared,MotionProperty.TranslateX,ms:300,curve:AnimationCurve.Linear));
foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
{
    shared.Value=0;
    var pairClock=new FakeClock();
    var retainedScene=new RenderScene(pairClock); var fullScene=new RenderScene(pairClock);
    using var retainedRenderer=new SkiaRenderer();using var fullRenderer=new SkiaRenderer();
    using var retained=SKSurface.Create(new SKImageInfo((int)(180*dpi),(int)(140*dpi),SKColorType.Rgba8888,SKAlphaType.Premul));
    using var full=SKSurface.Create(new SKImageInfo((int)(180*dpi),(int)(140*dpi),SKColorType.Rgba8888,SKAlphaType.Premul));
    retained.Canvas.Scale(dpi);full.Canvas.Scale(dpi);
    retainedScene.Mount(Comparison());fullScene.Mount(Comparison());
    void ArrangePair(){retainedScene.Arrange(180,140,retainedRenderer);fullScene.Arrange(180,140,fullRenderer);}
    ArrangePair();
    foreach(var (advance,change) in new (int,double?)[]
        {(0,null),(25,30),(50,null),(30,10),(80,null),(100,null),(100,null),(1000,null),(0,60),(200,null),(1000,null)})
    {
        if(change is double target) { shared.Value=target;ArrangePair(); }
        pairClock.Advance(advance);
        full.Canvas.Clear(SKColors.Black);fullRenderer.Draw(full.Canvas,fullScene);
        Check(retainedRenderer.TryDrawUpdated(retained.Canvas,retainedScene,default,SKColors.Black,out _),"retained entry supported");
        using var a=retained.PeekPixels();using var b=full.PeekPixels();
        Check(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),$"retained/full exact pixels at {dpi}, t={pairClock.Current}");
        Check(retainedScene.HasActiveAnimations==fullScene.HasActiveAnimations,"equal demand");
    }
    Check(!fullScene.HasActiveAnimations && !retainedScene.HasActiveAnimations,"comparison settled");
    retainedScene.Unmount();fullScene.Unmount();
}

// Warm active and idle allocations with two state tracks and shared frame clock.
var hot=new State<double>(0);
Mount(Panel("root").Size(180,140).Overlay().Child(
    Panel("left").Size(20).Place(10,10).Bg("#FF0000").AnimateOnChange(hot,MotionProperty.TranslateX,ms:60000),
    Panel("right").Size(20).Place(20,60).Bg("#00FF00").AnimateOnChange(hot,MotionProperty.TranslateX,ms:60000)));
hot.Value=30;Arrange();Draw();
for(int i=0;i<48;i++)Step(1);
long bytesBefore=GC.GetAllocatedBytesForCurrentThread();reads=clock.ReadCount;
for(int i=0;i<128;i++)Step(1);
long activeBytes=GC.GetAllocatedBytesForCurrentThread()-bytesBefore;
int activeReads=clock.ReadCount-reads;
Check(activeBytes==0 && activeReads==128 && scene.HasActiveAnimations,$"active {activeBytes} B, {activeReads} clock reads");
Step(60000);
for(int i=0;i<48;i++)Draw();
bytesBefore=GC.GetAllocatedBytesForCurrentThread();reads=clock.ReadCount;
for(int i=0;i<128;i++)Draw();
long idleBytes=GC.GetAllocatedBytesForCurrentThread()-bytesBefore;
int idleReads=clock.ReadCount-reads;
Check(idleBytes==0 && idleReads==0 && !scene.HasActiveAnimations,$"idle {idleBytes} B, {idleReads} clock reads");

Console.WriteLine($"PASS StateMotion {checks} checks; 44 exact retained/full comparisons; active 128 frames {activeBytes} B/{activeReads} timestamps, idle 128 frames {idleBytes} B/{idleReads} timestamps.");
sealed class FakeClock : TimeProvider
{
    public long Current {get;private set;}
    public int ReadCount {get;private set;}
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp(){ReadCount++;return Current;}
    public void Advance(int ms)=>Current+=ms;
}
