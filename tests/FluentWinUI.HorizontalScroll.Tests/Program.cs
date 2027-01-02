using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

const ScrollAxis X = ScrollAxis.Horizontal;
int checks = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
LayoutBox Box(RenderScene scene, string id)
{
    foreach (var box in scene.Boxes) if (box.Node.Id == id) return box;
    throw new Exception("missing " + id);
}

var pos = new ScrollPosition();
var scene = new RenderScene();
int leftClicks = 0, rightClicks = 0;
scene.Mount(HStack("rail", 10,
    Panel("first").Size(120,30).Background("#DD2211").OnClick(() => leftClicks++),
    Panel("last").Size(240,30).Background("#1166CC").OnClick(() => rightClicks++))
    .Size(190,60).Scroll(X,pos));
using var renderer = new SkiaRenderer();
scene.Arrange(240,90,renderer);
var owner = Box(scene,"rail").Node;
var top = scene.ScrollViewports[0];
Check(top.Axis == X && top.MaximumOffset == 180 && pos.Progress == 0, "width-based extent");
Check(!scene.ScrollBy(30,15,20) && !scene.ScrollBy(30,15,double.NaN,X), "axis + invalid input");
Check(scene.ScrollBy(30,15,90,X) && pos.Progress == .5 && pos.Offset == 90, "halfway by wheel");
scene.Arrange(240,90,renderer);
Check(!scene.CanScrollAt(top,30,15), "stale viewport rejected");
var viewport = scene.ScrollViewports[0];
Check(viewport.TrackBounds == new UiRect(2,48,186,12), "track at bottom");
Check(viewport.ThumbBounds.X > 2 && viewport.ThumbBounds.Right < 188 && viewport.ThumbBounds.Height == 12, "thumb moves on X");
Check(Box(scene,"first").Bounds.X == -90 && Box(scene,"last").Bounds == new UiRect(40,0,240,30), "translated, not squeezed");

foreach (float scale in new[]{1f,1.25f,1.5f,2f})
{
    using var image = new SKBitmap((int)(240*scale),(int)(90*scale));
    using var canvas = new SKCanvas(image);
    canvas.Clear(SKColors.Transparent); canvas.Scale(scale); renderer.Draw(canvas,scene);
    SKColor Read(float x,float y) => image.GetPixel((int)(x*scale),(int)(y*scale));
    Check(Read(10,10) == new SKColor(0xdd,0x22,0x11) && Read(80,10) == new SKColor(0x11,0x66,0xcc), "pixel centers " + scale);
    Check(Read(35,10).Alpha == 0 && Read(200,10).Alpha == 0 && Read(80,65).Alpha == 0, "clip edges " + scale);
    Check(Read(90,54).Alpha > 0 && Read(5,54).Alpha == 0, "horizontal thumb pixels " + scale);
}
void Click(float x) { scene.PressPointer(x,10); scene.ReleasePointer(x,10)?.Invoke(); }
Click(10); Click(80); Click(35); Click(210);
Check(leftClicks == 1 && rightClicks == 1,"hit matches painted viewport");
Check(scene.FocusNode(owner) && scene.ScrollFocusedPage(true) && pos.Offset == 180 && pos.Progress == 1, "page right by width");
scene.Arrange(240,90);
Check(!scene.ScrollFrom(owner,200,out _) && !scene.ScrollTo(owner,double.NaN), "no-op at right");
Check(scene.ScrollFocusedPage(false) && pos.Offset == 0, "page left uses width not height");

var linked = new ScrollPosition();
var live = new RenderScene();
live.Mount(VStack("root",0,
    Text(() => linked.Progress == 0 ? "Inicio" : "Explorando",id:"label"),
    HStack("shelf",0,Panel("photo").Size(450,50)).Height(60).Scroll(X,linked),
    Panel("marker").Size(10).Translate(() => (linked.Progress*70,0))));
int invalidations = 0;
live.LayoutInvalidated += () => invalidations++;
live.Arrange(200,160);
Check(!live.NeedsBindingPoll && !live.HasActiveAnimations, "binding observes progress, no timer");
var shelf = Box(live,"shelf").Node;
Check(live.ScrollTo(shelf,125) && invalidations == 1 && linked.Progress == .5, "one changed notification");
live.Arrange(200,160);
Check(Box(live,"marker").Node.ResolvePaintTransform().TranslationX == 35 && Box(live,"label").Node.Text == "Explorando", "scroll-linked paint + text");
Check(!live.ScrollTo(shelf,125) && invalidations == 1, "no no-op invalidation");
live.Arrange(325,160);
Check(linked.MaximumOffset == 125 && linked.Progress == 1 && invalidations == 2, "width resize publishes normalized progress");
live.Arrange(500,160);
Check(linked.Offset == 0 && linked.Progress == 0 && invalidations == 3, "zero extent clamps & publishes");
live.Arrange(500,160);
Check(Box(live,"label").Node.Text == "Inicio" && !live.RefreshBindings(), "settled and idle after shrink");
live.SetActionsAttached(false); live.Arrange(200,160);
int detached = invalidations;
Check(live.ScrollTo(shelf,30) && invalidations == detached, "detached listener removed");
live.SetActionsAttached(true); live.Arrange(200,160);

var separate = new RenderScene();
separate.Mount(Panel("badge").Size(20).Translate(() => (linked.Progress*16,0d)).Bind(linked).Bind(linked));
separate.Arrange(80,80); int signals = 0; separate.LayoutInvalidated += () => signals++;
Check(live.ScrollTo(shelf,125) && signals == 1 && !separate.NeedsBindingPoll &&
    Box(separate,"badge").Node.ResolvePaintTransform().TranslationX == 8,
    "explicit paint-only subscription observes once with no shared visual tree or polling");
separate.SetActionsAttached(false);
Check(live.ScrollTo(shelf,0) && signals == 1, "detached paint-only subscriber releases the position");

var innerPos = new ScrollPosition(); var outerPos = new ScrollPosition();
var nested = new RenderScene();
nested.Mount(VStack("outer",0,
    HStack("inner",0,Panel("slice").Size(400,60)).Size(120,60).Scroll(X,innerPos),
    Panel("tall").Height(400)).Size(150,180).Scroll(outerPos));
nested.Arrange(150,180);
var inner = nested.ScrollViewports[1].Node;
Check(nested.ScrollBy(10,10,50,X) && innerPos.Offset == 50 && outerPos.Offset == 0,"inner takes horizontal");
nested.Arrange(150,180);
Check(nested.ScrollBy(10,10,20) && outerPos.Offset == 20 && innerPos.Offset == 50,"inner passes vertical wheel to outer");
nested.Arrange(150,180);
Check(nested.ScrollTo(inner,double.PositiveInfinity) && innerPos.Offset == 280,"positive infinity clamps");
nested.Arrange(150,180);
Check(!nested.ScrollFrom(inner,10,out _) && outerPos.Offset == 20,"horizontal scalar doesn't move vertical ancestor");

var same = new RenderScene();
var p1 = new ScrollPosition(); var p2 = new ScrollPosition();
same.Mount(HStack("outer-x",0,HStack("inner-x",0,Panel().Size(300,50)).Size(100,55).Scroll(X,p2),
    Panel().Size(270,55)).Size(170,58).Scroll(X,p1));
same.Arrange(170,58);
Check(same.ScrollBy(10,10,400,X) && p2.Offset == 200 && p1.Offset == 0,"nested same axis inner first");
same.Arrange(170,58);
Check(same.ScrollBy(10,10,18,X) && p1.Offset == 18,"nested same axis chain at edge");

var ordinary = new RenderScene();
ordinary.Mount(Panel("overlay").Size(110,70).Overlay().Scroll(X).Child(Panel("wide").Size(220,30)));
ordinary.Arrange(110,70);
Check(ordinary.ScrollViewports[0].MaximumOffset == 110,"overlay intrinsic width");
var grid = new RenderScene();
grid.Mount(Panel("grid").Size(110,80).Grid("80,100,120",0).Scroll(X)
    .Child(Panel().Height(40),Panel().Height(40),Panel().Height(40)));
grid.Arrange(110,80);
Check(grid.ScrollViewports[0].MaximumOffset == 190,"fixed grid extent");
var centered = new RenderScene();
centered.Mount(HStack("centering", 0, Panel("tile").Size(280,20).VAlign(Align.Center))
    .Size(100,80).Scroll(X));
centered.Arrange(100,80);
Check(Box(centered,"tile").Bounds.Y == 30 && centered.ScrollViewports[0].MaximumOffset == 180,
    "finite viewport height centers a child without clipping intrinsic width");
var lower = new RenderScene();
lower.Mount(Panel("overlay").Overlay().Width(100).MinHeight(80).Scroll(X)
    .Child(Panel("ribbon").Size(230,20).VAlign(Align.End)));
lower.Arrange(100,100);
Check(Box(lower,"ribbon").Bounds.Y == 60 && lower.ScrollViewports[0].MaximumOffset == 130,
    "auto viewport with minimum height uses final cross-axis alignment");
var collapsed = new RenderScene();
collapsed.Mount(HStack("rail",10,Panel().Width(300).Visible(false),Panel().Size(30,20)).Size(90,30).Scroll(X));
collapsed.Arrange(90,30);
Check(collapsed.ScrollViewports[0].MaximumOffset == 0,"no invisible width or gaps");
var recomposed = new RenderScene(); recomposed.Mount(Panel("rail").Size(190,60).Scroll().Child(Panel().Height(280)));
scene.ScrollTo(owner,120); scene.ReplaceComposition(recomposed); scene.Arrange(240,90);
Check(scene.ScrollViewports[0].Axis == ScrollAxis.Vertical && scene.ScrollViewports[0].Offset == 0,
    "don't copy perpendicular axis offset across replace");

int created = 0;
var rows = new RenderScene();
rows.Mount(HStack("deck",4,
    VirtualList("infinite",100_000,25,i=>{created++; return Panel("row"+i).Height(25);}).Size(160,100),
    Panel("other").Size(220,100)).Size(200,100).Scroll(X));
rows.Arrange(200,100);
Check(created < 12 && rows.ScrollViewports[1].Axis == ScrollAxis.Vertical && rows.ScrollViewports[1].MaximumOffset > 2_400_000,
    "unchanged vertical virtualization inside horizontal rail");
Check(rows.ScrollBy(20,20,50,X) && rows.ScrollBy(20,20,25),
    "ordinary and virtual axes each respond");
rows.Arrange(200,100);
Check(created < 16 && rows.ScrollViewports[0].Offset == 50 && rows.ScrollViewports[1].Offset == 25,"bounded realized rows");

// The event route may replace its source owner. The old press or pending scroll must not affect the replacement.
var re = new RenderScene(); var rp = new ScrollPosition(); bool armed = true;
re.Mount(VStack("root",0,Text(() => rp.Progress == 0 ? "a":"b"),HStack("strip",0,Panel().Size(300,30)).Size(100,30).Scroll(X,rp)));
re.Arrange(160,100);
var old=Box(re,"strip").Node;
re.LayoutInvalidated += () => {
    if (!armed) return;
    armed=false;
    var next = new RenderScene(); next.Mount(Panel("replacement").Size(80,30));
    re.ReplaceComposition(next); re.Arrange(160,100);
};
Check(re.ScrollTo(old,80) && Box(re,"replacement").Node.Id=="replacement" && !re.ScrollTo(old,20), "post-scroll reentrant replacement stays authoritative");

// Scroll inputs/geometry are hot and idle. No strings, row factories or dynamic allocations in this control.
var hot = new RenderScene(); var hp = new ScrollPosition();
hot.Mount(HStack("hot",0,Panel().Size(100,20),Panel().Size(120,20),Panel().Size(95,20))
    .Size(100,30).Scroll(X,hp));
hot.Arrange(100,30); var hn=hot.ScrollViewports[0].Node;
void Sweep(){for(int i=0;i<512;i++){ hot.ScrollTo(hn,i%2==0?40:160); hot.Arrange(100,30); }}
Sweep(); Sweep();
long start = GC.GetAllocatedBytesForCurrentThread(); Sweep();
long bytes = GC.GetAllocatedBytesForCurrentThread()-start;
Check(bytes==0 && !hot.NeedsBindingPoll && !hot.HasActiveAnimations, "warm rail idle/scroll allocation: "+bytes);
Console.WriteLine($"Horizontal scroll: {checks} checks passed; 4 raster scales; 512 warm scroll+arrange calls = {bytes} B.");
