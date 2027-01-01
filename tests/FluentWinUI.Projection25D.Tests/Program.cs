using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

// A tilted, unclipped group can put a counter-rotated child beyond the
// group's vanishing line. Compare the real raster to the public pointer API.
int samples = 0, misses = 0, falseHits = 0, seenAcrossHorizon = 0;
using var renderer = new SkiaRenderer();
foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
foreach (int sign in new[] { -1, 1 })
foreach (int depth in new[] { 0, 35, 70 })
foreach (bool clipped in new[] { false, true })
{
    int clicks = 0;
    var scene = new RenderScene();
    var parent = Panel("tilted").Overlay().Margin(top:120)
        .Rotate(y: sign * 60).Perspective(100);
    if (clipped) parent.BorderRadius(24);
    parent.Child(Panel("badge").Size(120,100).HAlign(Align.Center).Depth(depth).Rotate(y: -sign * 60)
        .Background("#FF0000").OnClick(() => clicks++)).Apply(scene);
    // A natural-height group in a stack, not the sole full-window root
    // (the latter intentionally clips its children to the client).
    Panel("next-row").Size(1).Apply(scene);
    const int width = 480, height = 320;
    scene.Arrange(width,height,renderer);
    using var bitmap = new SKBitmap((int)(width*dpi),(int)(height*dpi));
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent);
    canvas.Scale(dpi);
    renderer.Draw(canvas,scene);
    var owner = scene.Boxes[0].Node;
    for (int py = 10; py < bitmap.Height - 3; py += 17)
    for (int px = 10; px < bitmap.Width - 3; px += 17)
    {
        // Skip antialiased boundaries. Only compare samples at least two
        // device pixels inside a single solid color.
        var color = bitmap.GetPixel(px,py);
        if (color != SKColors.Red && color.Alpha != 0) continue;
        if (color != bitmap.GetPixel(px-2,py) || color != bitmap.GetPixel(px+2,py) ||
            color != bitmap.GetPixel(px,py-2) || color != bitmap.GetPixel(px,py+2)) continue;
        float x=(px+.5f)/dpi, y=(py+.5f)/dpi;
        int before = clicks;
        scene.PressPointer(x,y);
        scene.ReleasePointer(x,y)?.Invoke();
        samples++;
        if (color == SKColors.Red && clicks == before) misses++;
        if (color.Alpha == 0 && clicks != before) falseHits++;
        if (!clipped && color == SKColors.Red && !owner.TryUnproject(x,y,out _,out _)) seenAcrossHorizon++;
    }
}
Console.WriteLine($"Raster/pointer: {samples} samples; {seenAcrossHorizon} red samples across ancestor horizon; {misses} missed; {falseHits} unexpected.");

// A rectangular button's screen AABB contains empty corners after a 2-axis
// tilt. A single opaque, coplanar cover can cover the whole button while
// missing those corners. Partial or translucent covers must not hide it.
int cases = 0, wrongExposure = 0, wrongRaster = 0;
foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
foreach (int sign in new[] { -1, 1 })
foreach (var scenario in new[] { "covered", "partial", "transparent", "round-cutout" })
{
    int clicks = 0;
    var scene = new RenderScene();
    var cover = Panel("cover").Size(scenario == "partial" ? 76 : 116, 76).Center().Background("#00FF00");
    if (scenario == "transparent") cover.Opacity(.5);
    if (scenario == "round-cutout") cover.BorderRadius(38);
    scene.Mount(Panel("stage").Size(220,160).Margin(left:100,top:60).Overlay()
        .Rotate(x: 44, y: sign * 50).Perspective(360).Child(
            Panel("target").Size(100,64).Center().Background("#FF0000").OnClick(() => clicks++), cover));
    scene.Arrange(460,340,renderer);
    using var bitmap = new SKBitmap((int)(460*dpi),(int)(340*dpi));
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent);
    canvas.Scale(dpi);
    renderer.Draw(canvas,scene);
    var node = scene.Boxes[1].Node;
    int ink = 0;
    foreach (var p in bitmap.Pixels)
        if (p.Alpha > 127 && p.Red > 80) ink++;
    bool expect = scenario != "covered";
    bool exposed = scene.TryGetButtonBox(node,out _);
    bool focusable = scene.FocusNode(node);
    bool activated = scene.Activate(node);
    if ((ink > 0) != expect) wrongRaster++;
    if (exposed != expect || focusable != expect || activated != expect || (clicks == 1) != expect)
        wrongExposure++;
    cases++;
}
Console.WriteLine($"Occlusion/focus: {cases} cases; {wrongExposure} exposure mismatches; {wrongRaster} raster mismatches.");
// Independent seeded oracle: vary parent angle/camera, coverage, offset,
// stretching and corner radius. Never hide an actionable surface that still
// paints a visible patch of red (ignore <= 4 edge-antialiasing pixels).
var random = new Random(25117);
int hidden = 0, partial = 0, falseHidden = 0;
using (var image = new SKBitmap(340,250))
using (var paint = new SKCanvas(image))
{
    for (int i = 0; i < 96; i++)
    {
        var scene = new RenderScene();
        var cover = Panel("cover").Size(random.Next(65,155),random.Next(45,100))
            .Place(left:random.Next(36,68),top:random.Next(30,56)).Background("#00FF00");
        if ((i & 3) == 0) cover.BorderRadius(24);
        if ((i & 7) == 1) cover.Opacity(.6);
        scene.Mount(Panel("stage").Margin(left:60,top:45).Size(204,150).Overlay()
            .Rotate(x:random.Next(-65,66), y:random.Next(-65,66)).Perspective(random.Next(150,501))
            .Child(Panel("target").Size(96,60).Place(left:55,top:45)
                .Background("#FF0000").OnClick(() => { }), cover));
        scene.Arrange(image.Width,image.Height,renderer);
        paint.Clear(SKColors.Transparent);
        renderer.Draw(paint,scene);
        int ink = 0;
        foreach (var p in image.Pixels)
            if (p.Alpha > 127 && p.Red > 45) ink++;
        bool exposed = scene.TryGetButtonBox(scene.Boxes[1].Node,out _);
        if (!exposed) hidden++;
        if (ink > 4) partial++;
        if (!exposed && ink > 4) falseHidden++;
    }
}
Console.WriteLine($"Seed 25117: 96 coverage cases; {hidden} certified hidden; {partial} visibly partial/translucent; {falseHidden} false hides.");

// Opaque base plate versus transparent volume faces: projected picking is
// wider than the physical background of a rotatable cube.
int cubeVisible = 0, cubeHidden = 0, cubeOpaque = 0, cubeWrongOpaque = 0, cubePointer = 0, cubePartial = 0;
foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
foreach (int angle in new[] { -35, 35, -60, 60 })
{
    // Independent raster oracle: one target per scene, moving around the
    // nominal cube rectangle's side, including transparent and opaque parts.
    foreach (int x in Enumerable.Range(0,24).Select(i => 81+i*6).Concat(new[]{40,260,98,198}))
    {
        int activations = 0;
        var scene = new RenderScene();
        var target = Panel("target").Size(6,6).Place(left:x,top:147)
            .Background("#FF0000").OnClick(() => activations++);
        var cube = FluentWinUI.Core.UI.Cube(100,
            Panel(),Panel(),Panel(),Panel(),Panel(),Panel())
            .DragRotate().Rotate(y:angle).Perspective(300)
            .Background("#00FF00").Place(left:100,top:100);
        scene.Mount(Panel("stage").Size(320,300).Overlay().Child(target,cube));
        scene.Arrange(320,300,renderer);
        using var image = new SKBitmap((int)(320*dpi),(int)(300*dpi));
        using var cv = new SKCanvas(image);
        cv.Clear(SKColors.Transparent); cv.Scale(dpi); renderer.Draw(cv,scene);
        var pixel = image.GetPixel((int)((x+3)*dpi),(int)(150*dpi));
        var node=scene.Boxes[1].Node;
        bool partialCube = false;
        if (x is 98 or 198)
        {
            int visiblePixels = 0;
            for(int py=(int)Math.Ceiling(147*dpi);py<(int)Math.Floor(153*dpi);py++)
            for(int px=(int)Math.Ceiling(x*dpi);px<(int)Math.Floor((x+6)*dpi);px++)
            {
                var c=image.GetPixel(px,py);
                if(c.Alpha==255 && c.Red>=240 && c.Green<=10) visiblePixels++;
            }
            partialCube=visiblePixels>4;
            if(partialCube) cubePartial++;
        }
        if (partialCube || (pixel.Red >= 240 && pixel.Green <= 10))
        {
            cubeVisible++;
            // A transparent but explicitly interactive cube face may take
            // pointer gestures; the visible target must remain keyboard/UIA accessible.
            if (!scene.TryGetButtonBox(node,out _) || !scene.FocusNode(node) || !scene.Activate(node) || activations!=1)
                cubeHidden++;
            if (x is 40 or 260)
            {
                scene.PressPointer(x+3,150);
                scene.ReleasePointer(x+3,150)?.Invoke();
                if (activations==2) cubePointer++;
            }
        }
        else if (x >= 103 && x+6 <= 197 && pixel.Green >= 240 && pixel.Red <= 10)
        {
            // The target is strictly within the opaque base rectangle with
            // enough clearance (no AA boundary ambiguity).
            cubeOpaque++;
            if (scene.TryGetButtonBox(node,out _) || scene.FocusNode(node) || scene.Activate(node) || activations!=0)
                cubeWrongOpaque++;
        }
    }
}
Console.WriteLine($"Cube base plate: {cubeVisible} visible, {cubeHidden} falsely suppressed; {cubeOpaque} fully opaque covers, {cubeWrongOpaque} falsely exposed; {cubePointer} clicks outside silhouette; {cubePartial} partially covered targets.");

// Near-plane raster/picking consistency when a rectangular or rounded
// ancestor clip and the independently rotated child cross the horizon.
int nearSamples = 0, nearMisses = 0, nearFalse = 0;
foreach (float dpi in new[] { 1f, 1.5f })
foreach (int angle in new[] { -65, 65 })
foreach (int distance in new[] { 35, 65, 95 })
foreach (int depth in new[] { 0, 30, 65 })
foreach (bool rounded in new[] { false,true })
{
    int clicks = 0;
    var scene = new RenderScene();
    var parent = Panel("near-parent").Size(160,120).Place(left:80,top:60)
        .Rotate(x:20,y:angle).Perspective(distance);
    if(rounded) parent.BorderRadius(35);
    parent.Child(Panel("near-target").Size(160,120).Rotate(x:-20,y:-angle)
        .Depth(depth).Background("#FF0000").OnClick(() => clicks++));
    scene.Mount(Panel("stage").Size(320,240).Overlay().Child(parent));
    scene.Arrange(320,240,renderer);
    using var image = new SKBitmap((int)(320*dpi),(int)(240*dpi));
    using var cv = new SKCanvas(image); cv.Clear(SKColors.Transparent);cv.Scale(dpi);renderer.Draw(cv,scene);
    for(int py=7;py<image.Height-3;py+=19)
    for(int px=7;px<image.Width-3;px+=19)
    {
        var c=image.GetPixel(px,py);
        if(c!=SKColors.Red && c.Alpha!=0) continue;
        if(c!=image.GetPixel(px-2,py)||c!=image.GetPixel(px+2,py)||
           c!=image.GetPixel(px,py-2)||c!=image.GetPixel(px,py+2)) continue;
        var x=(px+.5f)/dpi;var y=(py+.5f)/dpi;int count=clicks;
        scene.PressPointer(x,y);scene.ReleasePointer(x,y)?.Invoke();nearSamples++;
        if(c==SKColors.Red && clicks==count) nearMisses++;
        if(c.Alpha==0 && clicks!=count) nearFalse++;
    }
}
Console.WriteLine($"Near plane: {nearSamples} samples; {nearMisses} missed, {nearFalse} false.");
return nearSamples > 0 && nearMisses == 0 && nearFalse == 0 && cubeVisible > 0 && cubeHidden == 0 && cubeOpaque > 0 && cubeWrongOpaque == 0 && cubePointer == 32 && cubePartial == 32 && seenAcrossHorizon > 0 && misses == 0 && falseHits == 0 && wrongExposure == 0 &&
    wrongRaster == 0 && hidden > 0 && partial > 0 && falseHidden == 0 ? 0 : 1;
