using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

int checks = 0;
int failures = 0;
var examples = new List<string>();
void Check(bool works, string detail)
{
    checks++;
    if (works) return;
    failures++;
    if (examples.Count < 12) examples.Add(detail);
}

LayoutBox Box(RenderScene scene, string id) =>
    scene.Boxes.ToArray().First(b => b.Node.Id == id);
static VirtualScrollViewport View(RenderScene scene) =>
    scene.ScrollViewports.ToArray().Single(v => v.Node.Id == "list");
static bool Near(double x, double y) => Math.Abs(x - y) < .001;

RenderScene Build(bool virtualized, int count, int stride, int listHeight, int prefix, int pad, Action<int>? clicked = null)
{
    FluentElement Row(int i) => FluentElement.Design($"row-{i}")
        .Height(stride).Bg(i == count - 1 ? "#EF2244" : "#AABBDD")
        .OnClick(() => clicked?.Invoke(i));
    var list = virtualized
        ? FluentElement.VirtualList("list", count, stride, Row).Height(listHeight)
        : FluentElement.Panel("list").Height(listHeight).VStack(0).Scroll()
            .Child(Enumerable.Range(0, count).Select(Row).ToArray());
    var scene = new RenderScene();
    // Normal responsive page (root fills client); fixed-height child scroll may
    // extend past the window or parent's padding when the window is resized.
    scene.Mount(FluentElement.Panel("page").VStack(0).Padding(pad).Child(
        FluentElement.Panel("prefix").Height(prefix), list));
    return scene;
}

for (int seed = 0; seed < 192; seed++)
{
    var r = new Random(seed);
    int stride = seed == 0 ? 40 : r.Next(12, 67);
    int count = seed == 0 ? 10 : r.Next(2, 81);
    int logical = seed == 0 ? 200 : r.Next(100, 401);
    int prefix = seed == 0 ? 0 : r.Next(0, 50);
    int pad = seed == 0 ? 0 : r.Next(0, 15);
    int width = r.Next(120, 880);
    int initialHeight = prefix + 2 * pad + (seed == 0 ? 100 : r.Next(18, logical));
    double extent = count * (double)stride;
    var ordinary = Build(false, count, stride, logical, prefix, pad);
    var virtualized = Build(true, count, stride, logical, prefix, pad);
    double previousEnd = 0;
    foreach (int height in new[] { initialHeight, prefix + logical + 2 * pad + 20, initialHeight, initialHeight + 9 })
    {
        ordinary.Arrange(width, height);
        virtualized.Arrange(width, height);
        var a = View(ordinary);
        var b = View(virtualized);
        double visibleEnd = Math.Min(logical, height - prefix - 2 * pad);
        double expected = Math.Max(0, extent - visibleEnd);
        Check(Near(a.Offset, Math.Min(previousEnd, expected)), $"seed {seed}: ordinary preserves/clamps old offset");
        Check(Near(b.Offset, Math.Min(previousEnd, expected)), $"seed {seed}: virtual preserves/clamps old offset");
        Check(Near(a.MaximumOffset, expected), $"seed {seed}: ordinary max {a.MaximumOffset} vs expected {expected}");
        Check(Near(b.MaximumOffset, expected), $"seed {seed}: virtual max {b.MaximumOffset} vs expected {expected}");
        Check(a.Bounds == b.Bounds, $"seed {seed}: viewports differ {a.Bounds}/{b.Bounds}");
        ordinary.ScrollTo(a.Node, double.PositiveInfinity);
        virtualized.ScrollTo(b.Node, double.PositiveInfinity);
        ordinary.Arrange(width, height);
        virtualized.Arrange(width, height);
        a = View(ordinary); b = View(virtualized);
        var lastA = Box(ordinary, $"row-{count - 1}").Bounds;
        var lastB = Box(virtualized, $"row-{count - 1}").Bounds;
        double expectedEnd = a.Bounds.Y + Math.Min(extent, visibleEnd);
        Check(Near(a.Offset, expected), $"seed {seed}: ordinary offset {a.Offset}/{expected}");
        Check(Near(lastA.Bottom, expectedEnd), $"seed {seed}: last ordinary edge {lastA.Bottom}/{expectedEnd}");
        Check(Near(lastB.Bottom, expectedEnd), $"seed {seed}: last virtual edge {lastB.Bottom}/{expectedEnd}");
        Check(Near(a.Offset, b.Offset), $"seed {seed}: ordinary/virtual end offset disagrees");
        previousEnd = expected;
    }
}

// A scroller clipped at the top only must not invent extra offset. If
// both edges are clipped, only the bottom changes its reachable end.
foreach (bool virtualized in new[] { false, true })
{
    FluentElement Child(int i) => FluentElement.Panel($"nested-row-{i}").Height(30);
    var nested = virtualized
        ? FluentElement.VirtualList("list", 16, 30, Child).Height(125)
        : FluentElement.Panel("list").Height(125).VStack(0).Scroll()
            .Child(Enumerable.Range(0,16).Select(Child).ToArray());
    var scene = new RenderScene();
    scene.Mount(FluentElement.Panel("outer").Size(160,100).VStack(0).Scroll().Child(
        FluentElement.Panel("before").Height(80), nested, FluentElement.Panel("after").Height(150)));
    scene.Arrange(160,100);
    var outer = Box(scene,"outer").Node;
    foreach (int offset in new[] { 40, 100, 155, 200, 40 })
    {
        scene.ScrollTo(outer, offset);
        scene.Arrange(160,100);
        var inner = View(scene);
        var owner = Box(scene,"list").Bounds;
        double expected = 480 - (inner.Bounds.Bottom - owner.Y);
        Check(Near(inner.MaximumOffset, expected), $"Nested={virtualized}, outer={offset}: {inner.MaximumOffset}/{expected}");
        scene.ScrollTo(inner.Node,double.PositiveInfinity);
        scene.Arrange(160,100);
        Check(Near(Box(scene,"nested-row-15").Bounds.Bottom,View(scene).Bounds.Bottom),
            $"Nested={virtualized}, outer={offset}: last row doesn't meet visible edge");
    }
}

// Stress beginner-friendly responsive declarations independent of scroll.
for(int seed=0;seed<128;seed++)
{
    var rnd=new Random(91703+seed);
    int width=rnd.Next(180,800), pad=rnd.Next(0,20), gap=rnd.Next(0,9);
    var grid = new RenderScene();
    grid.Mount(FluentElement.Panel("grid").Grid("*, 2*, *",gap:gap,rows:"Auto, Auto").Padding(pad).Child(
        FluentElement.Panel("span").Height(28).Cell(0,0,columnSpan:2),
        FluentElement.Panel("right").Height(40).Cell(0,2),
        FluentElement.Panel("next").Height(25).Cell(1,0,columnSpan:3)));
    grid.Arrange(width,200);
    double inner=width-2*pad, unit=(inner-2*gap)/4;
    var span=Box(grid,"span").Bounds; var right=Box(grid,"right").Bounds; var next=Box(grid,"next").Bounds;
    Check(Near(span.X,pad)&&Near(span.Width,3*unit+gap),$"Grid span seed={seed}: {span}");
    Check(Near(right.X,pad+3*unit+2*gap)&&Near(right.Right,width-pad),$"Grid right seed={seed}: {right}");
    Check(Near(next.Width,inner)&&Near(next.Y,pad+40+gap),$"Grid next seed={seed}: {next}");

    var flow=new RenderScene();
    int childWidth=rnd.Next(24,70), rowHeight=rnd.Next(12,30);
    var children=Enumerable.Range(0,9).Select(i=>FluentElement.Panel($"flow-{i}").Size(childWidth,rowHeight)).ToArray();
    flow.Mount(FluentElement.Panel("flow").Flow(gap).Padding(pad).Child(children));
    flow.Arrange(width,420);
    int columns=Math.Max(1,(int)Math.Floor((inner+gap)/(childWidth+gap)));
    for(int i=0;i<children.Length;i++)
    {
        var bounds=Box(flow,$"flow-{i}").Bounds;
        Check(Near(bounds.X,pad+i%columns*(childWidth+gap))&&
            Near(bounds.Y,pad+i/columns*(rowHeight+gap)),$"Flow seed={seed} item={i}: {bounds}");
    }

    var responsive=new RenderScene();
    responsive.Mount(FluentElement.Panel("responsive").HStack(7).StackBelow(180).Child(
        FluentElement.Panel("a").Size(40,24), FluentElement.Panel("b").Size(50,32)));
    foreach(int viewportWidth in new[]{320,179,180,280,120})
    {
        responsive.Arrange(viewportWidth,200);
        var b=Box(responsive,"b").Bounds;
        Check(Near(b.X,viewportWidth<180?0:47)&&Near(b.Y,viewportWidth<180?31:0),
            $"Responsive seed={seed} at {viewportWidth}: {b}");
    }
}

// Pixel and hit acceptance on the small, clipped final row (same DIP coordinates
// regardless of the native monitor scale). Use a separate surface for each DPI.
{
    int clicked = -1;
    var scene = Build(false, 10, 40, 200, 0, 0, i => clicked = i);
    using var renderer = new SkiaRenderer();
    scene.Arrange(240, 100, renderer);
    scene.ScrollTo(View(scene).Node, double.PositiveInfinity);
    scene.Arrange(240, 100, renderer);
    foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
    {
        using var bitmap = new SKBitmap((int)(240 * scale), (int)(100 * scale));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear();
        canvas.Scale(scale);
        renderer.Draw(canvas, scene);
        var ink = bitmap.GetPixel((int)(20 * scale), (int)(94 * scale));
        Check(ink.Red > 210 && ink.Green < 80 && ink.Alpha == 255,
            $"Last row pixel not exposed at {scale:0.00}x: {ink}");
    }
    scene.PressPointer(20, 94);
    scene.ReleasePointer(20, 94)?.Invoke();
    Check(clicked == 9, $"Visible final row should receive click, got {clicked}");
}
// Auto-height overlays must align within their actual constrained content
// rectangle, not a provisional intrinsic height which will be clamped later.
for (int seed = 0; seed < 128; seed++)
{
    var random = new Random(76891 + seed);
    int pad = random.Next(0, 14), margin = random.Next(2, 12);
    int childHeight = random.Next(12, 28), limit = random.Next(115, 260);
    bool label = seed % 2 == 0;
    foreach (string sizing in new[] { "minimum", "maximum", "minimum-not-binding", "maximum-not-binding" })
    {
        var scene = new RenderScene();
        var overlay = FluentElement.Panel("card").Width(300).Overlay().Padding(pad);
        if (label) overlay.Text("Header");
        bool minimum = sizing.StartsWith("minimum", StringComparison.Ordinal);
        overlay = minimum ? overlay.MinHeight(limit) : overlay.MaxHeight(limit);
        if (sizing is "maximum" or "minimum-not-binding")
            overlay.Child(FluentElement.Panel("natural-height").Height(limit + 64));
        overlay.Child(
            FluentElement.Panel("anchor").Size(36, childHeight).Place(right: 0, bottom: margin),
            FluentElement.Panel("center").Size(31, childHeight).VAlign(Align.Center),
            FluentElement.Panel("stretch").Width(24).Place(top: 3, bottom: margin),
            FluentElement.Panel("end").Size(31, childHeight).VAlign(Align.End).Margin(0, 2, 0, margin));
        scene.Mount(FluentElement.Panel("page").VStack(0).Child(
            overlay, FluentElement.Panel("after").Height(20)));
        foreach (int width in new[] { 340, 185 })
        {
            scene.Arrange(width, 480);
            var card = Box(scene, "card");
            float top = card.ContentBounds.Bottom;
            float bottom = card.Bounds.Bottom - pad;
            float innerHeight = Math.Max(0, bottom - top);
            var anchor = Box(scene, "anchor").Bounds;
            var center = Box(scene, "center").Bounds;
            var stretch = Box(scene, "stretch").Bounds;
            var end = Box(scene, "end").Bounds;
            Check(sizing switch
            {
                "minimum" or "maximum" => Near(card.Bounds.Height, limit),
                "minimum-not-binding" => card.Bounds.Height > limit,
                _ => card.Bounds.Height < limit
            }, $"Overlay {sizing} seed {seed}: parent height {card.Bounds.Height}/{limit}");
            Check(Near(anchor.Bottom, bottom - margin) && Near(anchor.Height, childHeight),
                $"Overlay {sizing} seed {seed}: bottom anchor ended {anchor.Bottom}/{bottom - margin}");
            Check(Near(center.Y, top + (innerHeight - childHeight) / 2f),
                $"Overlay {sizing} seed {seed}: center misplaced {center.Y}");
            Check(Near(stretch.Y, top + 3) && Near(stretch.Height, innerHeight - 3 - margin),
                $"Overlay {sizing} seed {seed}: stretch height {stretch.Height}/{innerHeight - 3 - margin}");
            Check(Near(end.Bottom, bottom - margin),
                $"Overlay {sizing} seed {seed}: End margin not preserved");
            Check(Near(Box(scene, "after").Bounds.Y, card.Bounds.Bottom),
                $"Overlay {sizing} seed {seed}: next sibling not positioned after constrained parent");
        }
    }
}

// Raster and activation: a bottom-anchored button's full rectangle is visible
// at the capped edge; no fixed root padding and no painted overflow.
{
    int clicked = 0;
    var scene = new RenderScene();
    scene.Mount(FluentElement.Panel("page").VStack(0).Child(
        FluentElement.Panel("card").Width(160).MaxHeight(80).Overlay().Child(
            FluentElement.Panel("tall").Height(150),
            FluentElement.Design("button").Size(60, 20).Place(left: 12, bottom: 10)
                .Bg("#EF2244").OnClick(() => clicked++))));
    using var renderer = new SkiaRenderer();
    scene.Arrange(240, 160, renderer);
    foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
    {
        using var bitmap = new SKBitmap((int)(240 * scale), (int)(160 * scale));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear();
        canvas.Scale(scale);
        renderer.Draw(canvas, scene);
        var ink = bitmap.GetPixel((int)(24 * scale), (int)(60 * scale));
        var outside = bitmap.GetPixel((int)(24 * scale), (int)(120 * scale));
        Check(ink.Red > 210 && ink.Green < 80 && ink.Alpha == 255 && outside.Alpha == 0,
            $"Auto capped overlay at {scale:0.00}x: anchor pixel {ink}; outside {outside}");
    }
    scene.PressPointer(24, 60);
    scene.ReleasePointer(24, 60)?.Invoke();
    Check(clicked == 1, "Bottom-anchored visible target should activate");
}

// Local projection uses the same final constrained slot. The layout change
// must leave perspective and inverse hit geometry intact.
foreach (bool cap in new[] { false, true })
{
    int clicks = 0;
    var scene = new RenderScene();
    var card = FluentElement.Panel("projected-card").Width(180).Overlay().Padding(10)
        .Rotate(x: 12, y: 18).Perspective(500);
    if (cap) card.MaxHeight(120).Child(FluentElement.Panel("tall-project").Height(180));
    else card.MinHeight(120);
    card.Child(
        FluentElement.Panel("projected-stretch").Width(20).Place(top: 5, bottom: 7),
        FluentElement.Design("projected-target").Size(40, 22).Place(left: 70, bottom: 8)
            .Bg("#EF2244").OnClick(() => clicks++));
    scene.Mount(FluentElement.Panel("page").VStack(0).Child(card));
    scene.Arrange(320, 240);
    var bounds = Box(scene, "projected-card").Bounds;
    var target = Box(scene, "projected-target");
    var stretch = Box(scene, "projected-stretch").Bounds;
    Check(Near(bounds.Height, 120) && Near(target.Bounds.Bottom, bounds.Bottom - 18),
        $"Projected {(cap ? "max" : "min")}: local anchor end {target.Bounds.Bottom}");
    Check(Near(stretch.Y, bounds.Y + 15) && Near(stretch.Height, 88),
        $"Projected {(cap ? "max" : "min")}: local stretch {stretch}");
    float x = target.Bounds.X + target.Bounds.Width / 2, y = target.Bounds.Y + target.Bounds.Height / 2;
    if (target.Node.TryProject(x, y, out float u, out float v) &&
        target.Node.TryUnproject(u, v, out float localX, out float localY))
    {
        Check(Math.Abs(localX - x) < .01f && Math.Abs(localY - y) < .01f && target.Node.HasProjection,
            "Projected inverse geometry remains valid after auto-height placement");
        scene.PressPointer(u, v);
        scene.ReleasePointer(u, v)?.Invoke();
        Check(clicks == 1, "Projected, constrained anchored target activates");
    }
    else
    {
        Check(false, "Projected target was not projectable");
        Check(false, "Projected target could not be activated");
    }
}

// No new warmed managed allocations should come from constraining the slot.
{
    var scene = new RenderScene();
    scene.Mount(FluentElement.Panel("page").VStack(0).Child(
        FluentElement.Panel("warm").Width(160).MinHeight(180).Overlay().Child(
            FluentElement.Panel("warm-child").Size(40, 20).Place(bottom: 8),
            FluentElement.Panel("warm-stretch").Place(left: 6, right: 6, top: 5, bottom: 6))));
    for (int i = 0; i < 256; i++) scene.Arrange(280, 240);
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < 1024; i++) scene.Arrange(280, 240);
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Check(allocated == 0, $"Auto-height overlay allocated {allocated} managed bytes in warm layout");
    Console.WriteLine($"Auto-height overlay hot layout: {allocated} B / 1024 arrangements.");
}

// HStack uses a single native row. Its auto min/max constrains the
// vertical alignment cell just like Overlay, without changing widths or Flow.
foreach (bool cap in new[] { false, true })
{
    var scene = new RenderScene();
    var row = FluentElement.Panel("row").HStack(0);
    if (cap) row.MaxHeight(70).Child(FluentElement.Panel("tall").Size(40, 180));
    else row.MinHeight(140);
    row.Child(FluentElement.Panel("end").Size(40, 20).VAlign(Align.End),
        FluentElement.Panel("center").Size(40, 30).VAlign(Align.Center));
    scene.Mount(FluentElement.Panel("root").VStack(0).Child(row));
    scene.Arrange(240, 320);
    var bounds = Box(scene, "row").Bounds;
    var end = Box(scene, "end").Bounds;
    var center = Box(scene, "center").Bounds;
    Check(Near(end.Bottom, bounds.Bottom) && Near(center.Y, bounds.Y + (bounds.Height - center.Height) / 2),
        $"Auto {(cap ? "max" : "min")} HStack: parent {bounds.Height}, End {end.Bottom}, Center {center.Y}");
}

// In an auto MaxHeight row, End alignment must move painted content
// and its logical hit region together after the constraint is imposed.
{
    int clicked = 0;
    var scene = new RenderScene();
    scene.Mount(FluentElement.Panel("page").VStack(0).Child(
        FluentElement.Panel("row").HStack(0).MaxHeight(70).Child(
            FluentElement.Panel("tall").Size(40, 180),
            FluentElement.Design("target").Size(60, 20).VAlign(Align.End)
                .Bg("#EF2244").OnClick(() => clicked++))));
    using var renderer = new SkiaRenderer();
    scene.Arrange(240, 120, renderer);
    foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
    {
        using var bitmap = new SKBitmap((int)(240 * scale), (int)(120 * scale));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear();
        canvas.Scale(scale);
        renderer.Draw(canvas, scene);
        var ink = bitmap.GetPixel((int)(60 * scale), (int)(60 * scale));
        var outside = bitmap.GetPixel((int)(60 * scale), (int)(95 * scale));
        Check(ink.Red > 210 && ink.Green < 80 && ink.Alpha == 255 && outside.Alpha == 0,
            $"Auto capped HStack at {scale:0.00}x: {ink}; outside {outside}");
    }
    scene.PressPointer(60, 60);
    scene.ReleasePointer(60, 60)?.Invoke();
    Check(clicked == 1, "Auto-height HStack End target should activate");
}

// Auto MaxHeight constrains both flat and projected descendants. A child
// deliberately taller than its container must never paint or activate below
// the content clip, whether the parent uses HStack or Overlay.
foreach (bool overlay in new[] { false, true })
foreach (bool projected in new[] { false, true })
foreach (bool fixedHeight in new[] { false, true })
{
    int clicks = 0;
    var scene = new RenderScene();
    var parent = FluentElement.Panel("clip-parent").Width(140).Padding(8);
    if (overlay) parent.Overlay(); else parent.HStack(0);
    if (fixedHeight) parent.Height(70); else parent.MaxHeight(70);
    if (projected) parent.Rotate(x: 12, y: 18).Perspective(500);
    parent.Child(FluentElement.Design("tall-action").Size(60, 180)
        .Bg("#EF2244").OnClick(() => clicks++));
    scene.Mount(FluentElement.Panel("clip-root").VStack(0).Padding(30).Child(parent));
    using var renderer = new SkiaRenderer();
    scene.Arrange(340, 260, renderer);
    var owner = Box(scene, "clip-parent");
    var child = Box(scene, "tall-action");
    float localX = child.Bounds.X + child.Bounds.Width / 2;
    float inside = owner.Bounds.Y + 26;
    float outside = owner.Bounds.Bottom - 8 + 20;
    string mode = $"{(overlay ? "Overlay" : "HStack")}/{(fixedHeight ? "fixed" : "max")}/{(projected ? "projected" : "flat")}";
    Check(Near(owner.Bounds.Height, 70) && child.Bounds.Contains(localX, inside) && child.Bounds.Contains(localX, outside),
        $"{mode}: fixture must extend past the owner's bottom content edge");
    bool pi = child.Node.TryProject(localX, inside, out float ix, out float iy);
    bool po = child.Node.TryProject(localX, outside, out float ox, out float oy);
    Check(pi && po, $"{mode}: test points project");
    if (!pi || !po) continue;
    foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
    {
        using var bitmap = new SKBitmap((int)(340 * scale), (int)(260 * scale));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear();
        canvas.Scale(scale);
        renderer.Draw(canvas, scene);
        var visible = bitmap.GetPixel((int)(ix * scale), (int)(iy * scale));
        var clipped = bitmap.GetPixel((int)(ox * scale), (int)(oy * scale));
        Check(visible.Red > 210 && visible.Green < 80 && visible.Alpha == 255,
            $"{mode}/{scale}: visible child not painted {visible}");
        Check(clipped.Alpha == 0, $"{mode}/{scale}: overflow painted {clipped}");
    }
    bool hitInside = scene.PressPointer(ix, iy);
    scene.ReleasePointer(ix, iy)?.Invoke();
    Check(hitInside && clicks == 1, $"{mode}: inside target not activated");
    bool hitOutside = scene.PressPointer(ox, oy);
    scene.ReleasePointer(ox, oy)?.Invoke();
    Check(!hitOutside && clicks == 1, $"{mode}: overflow target activated (press={hitOutside}, clicks={clicks})");
    // Compare local points one DIP either side of the exact content edge.
    // Flat half-open rectangles also reject the boundary itself.
    float edge = owner.Bounds.Bottom - 8;
    foreach (float offset in projected ? new[] { -1f, 1f } : new[] { -1f, 0f, 1f })
    {
        bool ok = child.Node.TryProject(localX, edge + offset, out float x, out float y);
        int beforeClick = clicks;
        bool hit = ok && scene.PressPointer(x, y);
        if (ok) scene.ReleasePointer(x, y)?.Invoke();
        Check(ok && hit == (offset < 0) && clicks == beforeClick + (offset < 0 ? 1 : 0),
            $"{mode}: boundary {offset}: hit={hit}, clicks={clicks-beforeClick}");
    }
}

// The audit's original 240×320 scene: an aligned button beside a taller
// action must not activate at (50,120) below the 80-DIP owner, even tilted.
foreach (bool overlay in new[] { false, true })
foreach (bool tilted in new[] { false, true })
{
    int clicks = 0;
    var scene = new RenderScene();
    var parent = FluentElement.Panel("audit-owner").Width(160).MaxHeight(80);
    if (overlay) parent.Overlay(); else parent.HStack(0);
    if (tilted) parent.Rotate(y: 10);
    parent.Child(FluentElement.Design("audit-end").Size(40,20).VAlign(Align.End),
        FluentElement.Design("audit-tall").Size(60,180).OnClick(() => clicks++));
    scene.Mount(FluentElement.Panel("audit-root").VStack(0).Child(parent));
    scene.Arrange(240,320);
    bool hit = scene.PressPointer(50,120);
    scene.ReleasePointer(50,120)?.Invoke();
    Check(!hit && clicks == 0, $"Audit below clip: overlay={overlay}, tilted={tilted}, pressed={hit}, clicks={clicks}");
}

// Both card faces contribute to intrinsic height. The front's End/Center
// alignment must use the final common content height before a face is placed.
foreach (bool overlay in new[] { false, true })
foreach (bool tilted in new[] { false, true })
foreach (bool capped in new[] { false, true })
foreach (int rearHeight in new[] { 10, 30, 180 })
{
    var scene = new RenderScene();
    var card = FluentElement.Panel("two-face").Width(160).Padding(8);
    if (overlay) card.Overlay(); else card.HStack(0);
    if (capped) card.MaxHeight(80);
    if (tilted) card.Rotate(y: 10).Perspective(500);
    card.Child(
        FluentElement.Design("front-end").Size(40, 20).VAlign(Align.End).Bg("#EF2244"),
        FluentElement.Design("front-center").Size(40, 30).VAlign(Align.Center).Bg("#AA2244"))
        .Back(FluentElement.Panel("rear-height").Height(rearHeight)).FlipOnClick();
    scene.Mount(FluentElement.Panel("face-root").VStack(0).Child(card));
    scene.Arrange(300, 280);
    float expected = Math.Min(capped ? 80 : float.MaxValue, 16 + Math.Max(30, rearHeight));
    string mode = $"{(overlay ? "Overlay" : "HStack")}/{tilted}/{capped}/back-{rearHeight}";
    void CheckFaces()
    {
        var owner = Box(scene, "two-face").Bounds;
        var end = Box(scene, "front-end").Bounds;
        var center = Box(scene, "front-center").Bounds;
        Check(Near(owner.Height, expected), $"{mode}: common height {owner.Height} != {expected}");
        Check(Near(end.Bottom, owner.Bottom - 8), $"{mode}: End {end.Bottom}, expected {owner.Bottom - 8}");
        Check(Near(center.Y + center.Height / 2, owner.Y + owner.Height / 2),
            $"{mode}: Center {center.Y + center.Height / 2}, expected {owner.Y + owner.Height / 2}");
    }
    CheckFaces();
    scene.PaintMotionEnabled = false; // complete a flip without wall-clock timing
    Check(scene.Activate(Box(scene, "two-face").Node), $"{mode}: flip can activate");
    scene.Arrange(300, 280);
    Check(!Box(scene, "front-end").Node.IsPlaneVisible && Box(scene, "rear-height").Node.IsPlaneVisible,
        $"{mode}: actual rear face visible after flip");
    CheckFaces();
}

// An auto two-faced aligned card may measure its reverse; this needs no
// managed heap allocation after the layout and plane caches are warm.
{
    var scene = new RenderScene();
    scene.Mount(FluentElement.Panel("warm-faces").Width(160).MaxHeight(80).Overlay()
        .Child(FluentElement.Panel("warm-face-end").Size(40,20).VAlign(Align.End))
        .Back(FluentElement.Panel("warm-rear").Height(180)));
    for (int i = 0; i < 64; i++) scene.Arrange(300, 280);
    long start = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < 1024; i++) scene.Arrange(300, 280);
    long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
    Check(bytes == 0, $"Warm common face height allocated {bytes} B/1024");
    Console.WriteLine($"Common face height warm layout: {bytes} B / 1024 arrangements.");
}

// Structural requests made by a user callback during layout are deferred
// together, including the intended Arrange. Drain in FIFO order, not inside
// the live layout/virtual row enumeration, and keep ordinary layout semantics.
{
    var scene = new RenderScene();
    var trace = new List<string>();
    bool requested = false;
    scene.Mount(FluentElement.Panel("first").Visibility(() =>
    {
        if (!requested)
        {
            requested = true;
            scene.Mount(FluentElement.Panel("intermediate").Visibility(() =>
            {
                trace.Add("intermediate");
                return ElementVisibility.Visible;
            }).Height(20));
            FluentElement.Panel("append").Height(10).Apply(scene);
            scene.Arrange(160, 100);
            scene.Mount(FluentElement.Panel("destination").Visibility(() =>
            {
                trace.Add("destination");
                return ElementVisibility.Visible;
            }).Height(20));
            scene.ArrangeBackground(220, 180, null);
            Check(trace.Count == 0, "Deferred requests must not sample a new tree inside the old layout");
        }
        return ElementVisibility.Visible;
    }));
    scene.Arrange(300, 240);
    Check(trace.SequenceEqual(new[] { "intermediate", "destination" }),
        $"Deferred requests must arrange in FIFO order: [{string.Join(',', trace)}]");
    Check(scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "destination" &&
        Near(scene.Boxes[0].Bounds.Width, 220) && Near(scene.Boxes[0].Bounds.Height, 180),
        "Last nested ArrangeBackground must retain its exact parameters and final composition");
}

// Recomposition can also emit FocusChanged. A nested Mount and Arrange
// must execute after the current composition transaction, not before it.
{
    var scene = new RenderScene();
    scene.Mount(FluentElement.Button("focused").Size(80, 40).OnClick(() => { }));
    scene.Arrange(250, 180);
    Check(scene.FocusNode(Box(scene, "focused").Node), "Reentry fixture has focus");
    int lost = 0;
    scene.FocusChanged += () =>
    {
        if (scene.Focused is not null || ++lost != 1) return;
        scene.Mount(FluentElement.Panel("final").Height(60));
        scene.Arrange(240, 160);
    };
    scene.Mount(FluentElement.Panel("superseded").Height(50));
    Check(lost == 1 && scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "final" &&
        Near(scene.Boxes[0].Bounds.Width, 240), "Mount+Arrange from focus loss during recomposition survives FIFO");
}

// If a callback throws, do not execute its deferred structural requests
// later. Reset the transaction guard so the caller can recover.
{
    var scene = new RenderScene();
    bool fail = true;
    scene.Mount(FluentElement.Panel("recoverable").Visibility(() =>
    {
        if (fail)
        {
            scene.Mount(FluentElement.Panel("discarded"));
            scene.Arrange(180, 120);
            throw new InvalidOperationException("fixture layout failure");
        }
        return ElementVisibility.Visible;
    }));
    bool threw = false;
    try { scene.Arrange(200, 140); }
    catch (InvalidOperationException error) when (error.Message == "fixture layout failure") { threw = true; }
    fail = false;
    scene.Arrange(200, 140);
    Check(threw && scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "recoverable",
        "A failed layout discards queued mutations and releases the guard");
    scene.Mount(FluentElement.Panel("after-failure"));
    scene.Arrange(180, 140);
    Check(scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "after-failure",
        "A successful independent layout follows an earlier failure");
}

// An exception from a deferred operation is also a transaction failure.
// Operations behind it must not leak into the next external Arrange.
{
    var scene = new RenderScene();
    bool requested = false, fail = true;
    scene.Mount(FluentElement.Panel("starter").Visibility(() =>
    {
        if (!requested)
        {
            requested = true;
            scene.Mount(FluentElement.Panel("deferred-failure").Visibility(() =>
            {
                if (fail) throw new InvalidOperationException("deferred layout failure");
                return ElementVisibility.Visible;
            }));
            scene.Arrange(200, 140);
            scene.Mount(FluentElement.Panel("stale-tail"));
            scene.Arrange(220, 160);
        }
        return ElementVisibility.Visible;
    }));
    bool threw = false;
    try { scene.Arrange(240, 180); }
    catch (InvalidOperationException error) when (error.Message == "deferred layout failure") { threw = true; }
    fail = false;
    scene.Arrange(200, 140);
    Check(threw && scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "deferred-failure" &&
        Near(scene.Boxes[0].Bounds.Width, 200),
        "An exception inside deferred Arrange must discard its queued tail and allow recovery");
}

// The guard counts successive waves of reentrant requests, not a large
// finite batch. Add remains additive and preserves insertion order.
{
    var scene = new RenderScene();
    bool requested = false;
    scene.Mount(FluentElement.Panel("batch-root").Height(1).Visibility(() =>
    {
        if (!requested)
        {
            requested = true;
            for (int i = 0; i < 300; i++)
                FluentElement.Panel($"batch-{i}").Height(1).Apply(scene);
            scene.Arrange(200, 400);
        }
        return ElementVisibility.Visible;
    }));
    scene.Arrange(200, 400);
    Check(scene.Boxes.Length == 301 && scene.Boxes[0].Node.Id == "batch-root" &&
        scene.Boxes[^1].Node.Id == "batch-299",
        "More than 256 finite additions are valid and drain in FIFO order");
}

// A self-requeuing callback is a programming error. It must terminate
// rather than overflow the stack or leave a forever-draining UI queue.
{
    var scene = new RenderScene();
    int visits = 0;
    scene.Mount(FluentElement.Panel("loop").Visibility(() =>
    {
        visits++;
        scene.Arrange(160, 120);
        return ElementVisibility.Visible;
    }));
    bool rejected = false;
    try { scene.Arrange(160, 120); }
    catch (InvalidOperationException error) when (error.Message.Contains("without settling", StringComparison.Ordinal))
    { rejected = true; }
    Check(rejected && visits > 1 && visits < 300,
        $"Self-requeuing layout must fail fast rather than recurse forever; visits {visits}");
    scene.Mount(FluentElement.Panel("after-loop"));
    scene.Arrange(200, 150);
    Check(scene.Boxes.Length == 1 && scene.Boxes[0].Node.Id == "after-loop",
        "Cycle rejection clears queue and releases all guards");
}

// Busy flags and closure creation are cold paths. Ordinary virtualization
// and layout should still allocate zero bytes after the renderer-free
// fixed-height template cache is warm.
{
    var scene = new RenderScene();
    scene.Mount(FluentElement.VirtualList("warm-list", 100_000, 32,
        i => FluentElement.Panel($"warm-row-{i}").Height(32)).Height(128));
    for (int i = 0; i < 64; i++) scene.Arrange(220, 160);
    long start = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < 1024; i++) scene.Arrange(220, 160);
    long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
    Check(bytes == 0, $"Layout transaction guard allocated {bytes} B/1024");
    Console.WriteLine($"Virtual layout transaction warm: {bytes} B / 1024 arrangements.");
}

if (failures != 0)
{
    Console.WriteLine(string.Join(Environment.NewLine, examples));
    Console.WriteLine($"FAIL {failures}/{checks} layout assertions");
    return 1;
}
Console.WriteLine($"PASS {checks} layout assertions; 192 seeds, 768 viewport states; nested top/bottom clipping; 128 Grid/Flow/responsive seeds; 4 raster scales and final-row activation; 128 auto-height Overlay seeds, 1024 constrained viewport states, and anchored raster/activation (flat and projected); auto min/max HStack Center/End, raster and activation; virtual layout transaction FIFO, failure/cycle recovery, and warm allocation.");
return 0;
