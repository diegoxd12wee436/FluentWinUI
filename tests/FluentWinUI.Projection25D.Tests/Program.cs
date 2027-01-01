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
return seenAcrossHorizon > 0 && misses == 0 && falseHits == 0 && wrongExposure == 0 &&
    wrongRaster == 0 && hidden > 0 && partial > 0 && falseHidden == 0 ? 0 : 1;
