using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void TestPlaneFrames()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(480,400);
        using var canvas = new SKCanvas(bitmap);
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        int clicks = 0;
        Panel("owner").Margin(left:24,top:24).Size(200,150).Rotate(y: 40).Perspective(270)
            .Child(Panel("inner").Size(200,150).Background("#FF0000").OnClick(() => { clicks++; })).Apply(scene);
        Panel("sibling").Margin(left:24).Size(60,40).Background("#0000FF").Apply(scene);
        scene.Arrange(480,400,renderer);
        canvas.Clear();
        renderer.Draw(canvas,scene);
        var child = scene.Boxes[1].Node;
        Require(child.TryProject(29,32,out float px,out float py) && py < 24 &&
            bitmap.GetPixel((int)px,(int)py).Red == 255 && bitmap.GetPixel(34,198).Blue == 255 &&
            canvas.SaveCount == 1, "projected child, sibling and canvas");
        Console.WriteLine("PASS 9C");
        scene.PressPointer(px,py);
        scene.ReleasePointer(px,py)?.Invoke();
        scene.PressPointer(220,30);
        scene.ReleasePointer(220,30)?.Invoke();
        Require(clicks == 1, "outside original rectangle and empty corner");
        Console.WriteLine("PASS 9D");

        scene.Mount(Panel("flip").Size(200,100).Child(Panel("front").Size(200,100).Background("#FF0000"))
            .Back(Panel("back").Background("#0000FF")).FlipOnClick());
        scene.Arrange(480,400,renderer);
        long version = scene.LayoutVersion;
        scene.PressPointer(100,70);
        scene.ReleasePointer(100,70)?.Invoke();
        clock.Advance(160);
        scene.AdvanceAnimations();
        Require(!scene.Boxes[0].Node.IsPlaneVisible, "edge-on flip");
        clock.Advance(170);
        renderer.Draw(canvas,scene);
        Require(scene.LayoutVersion == version && !scene.Boxes[1].Node.IsPlaneVisible && scene.Boxes[2].Node.IsPlaneVisible &&
            bitmap.GetPixel(100,70).Blue == 255, "backface and no relayout");
        scene.PaintMotionEnabled = false;
        scene.PressPointer(100,70);
        scene.ReleasePointer(100,70)?.Invoke();
        Require(scene.Boxes[1].Node.IsPlaneVisible && !scene.HasActiveAnimations, "reduced motion");
        scene.PaintMotionEnabled = true;

        scene.Mount(Panel("profile").Size(260,180).RotateOnHover(x: 12,y: -18).Child(
            Panel("actions").Delay(400).Stagger(200).Child(
                Panel("a").Size(60,40).Depth(50),Panel("b").Size(60,40).Depth(50),
                Panel("c").Size(60,40).Depth(50))));
        scene.Arrange(480,400,renderer);
        scene.MovePointer(110,100);
        clock.Advance(500);
        scene.AdvanceAnimations();
        Require(scene.Boxes[2].Node.Geometry!.Depth > 0 && scene.Boxes[3].Node.Geometry!.Depth == 0, "delay 400");
        clock.Advance(200);
        scene.AdvanceAnimations();
        Require(scene.Boxes[3].Node.Geometry!.Depth > 0 && scene.Boxes[4].Node.Geometry!.Depth == 0, "stagger 600");
        clock.Advance(200);
        scene.AdvanceAnimations();
        Require(scene.Boxes[4].Node.Geometry!.Depth > 0, "stagger 800");
        scene.LeavePointer();
        clock.Advance(400);
        scene.AdvanceAnimations();
        Require(scene.Boxes[2].Node.Geometry!.Depth == 0 && !scene.HasActiveAnimations, "return to rest");
        scene.Mount(Panel("mix").Size(200,100).Child(UI.Text("Front")).Back(UI.Text("Back"))
            .RotateOnHover(x: 0,y: 12).FlipOnClick());
        scene.Arrange(480,400,renderer);
        scene.MovePointer(100,70);
        clock.Advance(330);
        scene.AdvanceAnimations();
        Require(scene.Boxes[1].Node.IsPlaneVisible, "hover must not flip on click");
        scene.PressPointer(100,70);
        scene.ReleasePointer(100,70)?.Invoke();
        clock.Advance(330);
        scene.AdvanceAnimations();
        scene.LeavePointer();
        clock.Advance(330);
        scene.AdvanceAnimations();
        Require(scene.Boxes[2].Node.IsPlaneVisible, "click persists after hover");
        scene.Mount(Panel("deck").Size(200,100).Overlay().Child(
            Panel("low").Size(200,100).RotateOnHover(),
            Panel("high").Size(200,100).Background("#124578").RotateOnHover().Delay(400).Depth(50)));
        scene.Arrange(480,400,renderer);
        for (int i = 0; i < 75; i++)
        {
            scene.MovePointer(80+i,75);
            clock.Advance(16);
            scene.AdvanceAnimations();
        }
        Require(scene.Boxes[1].Node.Geometry!.Amount == 0 && scene.Boxes[2].Node.Geometry!.Depth == 50, "top hover without delay starvation");
        scene.Mount(Panel("still").Size(200,100).Child(UI.Text("Front")).Back(UI.Text("Back").Float()).FlipOnClick());
        scene.Arrange(480,400,renderer);
        Require(!scene.HasActiveAnimations && !scene.Boxes[2].Node.TryUnproject(40,40,out _,out _), "hidden back must sleep");
        Console.WriteLine("PASS 9E");
        TestProjectedInput();
        TestPlaneDamage();
    }

    private static void TestProjectedInput()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        DragGesture movement = default;
        scene.Mount(Panel("drag").Size(200,120).Rotate(18,42).OnDrag(d => movement = d));
        scene.Arrange(400,300);
        var node = scene.Boxes[0].Node;
        node.TryProject(52,72,out var x,out var y);
        scene.PressPointer(x,y);
        node.TryProject(102,87,out var endX,out var endY);
        scene.MovePointer(endX,endY);
        scene.ReleasePointer(endX,endY);
        Require(Math.Abs(movement.DeltaX-50) < .01 && Math.Abs(movement.DeltaY-15) < .01, "projected drag");
        scene.Mount(Panel("flip").Size(200,100).Child(UI.Text("A")).Back(UI.Text("B")).FlipOnHover());
        scene.Arrange(400,300);
        var owner = scene.Boxes[0].Node;
        Require(scene.FocusNode(owner) && scene.ActivateFocused(FluentKey.Space), "keyboard flip");
        clock.Advance(160);
        scene.AdvanceAnimations();
        clock.Advance(160);
        scene.AdvanceAnimations();
        Require(scene.Focused == owner && scene.Boxes[2].Node.IsPlaneVisible, "focus after edge");
        scene.PressPointer(90,82,false);
        scene.ReleasePointer(90,82)?.Invoke();
        clock.Advance(320);
        scene.AdvanceAnimations();
        Require(scene.Boxes[1].Node.IsPlaneVisible, "touch flip");
        scene.Mount(TextRows("list",Enumerable.Range(0,1000).Select(i => i.ToString()).ToArray(),24)
            .Size(220,120).Rotate(15,22));
        scene.Arrange(400,300);
        var list = scene.Boxes[0].Node;
        list.TryProject(90,82,out x,out y);
        Require(scene.ScrollBy(x,y,120), "projected scroll");
        scene.Arrange(400,300);
        Require(scene.ScrollViewports[0].Offset == 120 && scene.Boxes.Length < 20, "projected virtual list");
        scene.Unmount();
        Require(!scene.HasActiveAnimations, "unmount stops projections");
    }

    private static void TestPlaneDamage()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        using var partial = new SkiaRenderer();
        using var full = new SkiaRenderer();
        using var a = SKSurface.Create(new SKImageInfo(560,400));
        using var b = SKSurface.Create(new SKImageInfo(560,400));
        Panel("scene").Size(220,130).Background("#325476").BorderRadius(14)
            .Rotate(y: Motion.Loop(0,360,2)).Child(Panel("child").Size(60,50).Background("#FF9900")).Apply(scene);
        foreach (float scale in new[] { 1f,1.25f,1.5f,2f })
        {
            scene.Arrange(560/scale,400/scale,full);
            a.Canvas.SetMatrix(SKMatrix.CreateScale(scale,scale));
            b.Canvas.SetMatrix(SKMatrix.CreateScale(scale,scale));
            for (int frame = 0; frame < 40; frame++)
            {
                Require(partial.TryDrawUpdated(a.Canvas,scene,default,SKColors.White,out _), "projected incremental path");
                b.Canvas.Clear(SKColors.White);
                full.Draw(b.Canvas,scene);
                using var pixels = a.PeekPixels();
                using var expected = b.PeekPixels();
                Require(pixels.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()), $"projection damage {scale} frame {frame}");
                clock.Advance(50);
            }
        }
        Console.WriteLine("PASS 9F 160 incremental/full comparisons");
    }

    private static void TestVolume()
    {
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(480,360);
        using var canvas = new SKCanvas(image);
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        int hit = 0;
        scene.Mount(Panel("deck").Size(220,140).Overlay().Rotate(y: 15).Child(
            Panel("near").Size(200,120).Depth(70).Background("#00FF00").OnClick(() => hit = 1),
            Panel("far").Size(200,120).Depth(10).Background("#FF0000").OnClick(() => hit = 2)));
        scene.Arrange(480,360,renderer);
        renderer.Draw(canvas,scene);
        scene.PressPointer(120,80);
        scene.ReleasePointer(120,80)?.Invoke();
        Require(hit == 1 && image.GetPixel(120,80) == SKColors.Lime, "near face wins paint and click");
        foreach (int size in new[] { 80,160 })
        {
            scene.Mount(UI.Cube(size).Rotate(x: 20).Rotate(y: Motion.Loop(0,360,4)));
            scene.Arrange(480,360,renderer);
            for (int i = 0; i < 16; ++i)
            {
                canvas.Clear();
                renderer.Draw(canvas,scene);
                int count = 0;
                foreach (var box in scene.Boxes[1..]) if (box.Node.IsPlaneVisible) count++;
                Require(count is >= 1 and <= 3 && image.GetPixel(size/2,size/2).Alpha > 0, "cube silhouette");
                clock.Advance(250);
            }
        }
        Console.WriteLine("PASS 10D");
    }

    private static void CheckCubeDrag()
    {
        var scene = new RenderScene();
        var recipe = Fluent.Cube(120).Rotate(x:25,y:35).DragRotate().Margin(80).AutomationName("Crystal");
        scene.Mount(recipe);
        scene.Arrange(380,320);
        var root = scene.Boxes[0].Node;
        var pose = root.Geometry!;
        var initial = pose.World;
        Require(root.AutomationName == "Crystal" && scene.MoveFocus(false) && scene.VisibleFocus == root,
            "cube accessible name and Tab");
        Require(scene.HandleKey(FluentKey.Right) && pose.TurnY == 15 && scene.HandleKey(FluentKey.Up)
            && pose.TurnX == 15 && scene.HandleKey(FluentKey.Home) && pose.World == initial, "cube arrow keys and reset");
        Require(scene.ActivateFocused(FluentKey.Enter) && pose.TurnY == 15 && scene.HandleKey(FluentKey.Home),
            "cube default activation");

        // Compare the pointer against actual antialiased raster output, including the
        // projected silhouette outside the original square and holes inside that square.
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(380,320);
        using var canvas = new SKCanvas(bitmap);
        scene.ClearFocus();
        canvas.Clear();
        renderer.Draw(canvas, scene);
        (int X, int Y)? outside = null, empty = null;
        for (int y = 10; y < 280; y += 2)
        for (int x = 10; x < 280; x += 2)
        {
            bool inside = scene.Boxes[0].Bounds.Contains(x, y);
            if (!inside && bitmap.GetPixel(x,y).Alpha == 255 && outside is null) outside = (x,y);
            if (inside && bitmap.GetPixel(x,y).Alpha == 0 && empty is null) empty = (x,y);
        }
        Require(outside.HasValue && empty.HasValue, "cube silhouette has protrusion and empty corner");
        var hole = empty!.Value;
        Require(!scene.PressPointer(hole.X + .5f, hole.Y + .5f), "empty cube corner is not interactive");
        var point = outside!.Value;
        float px = point.X + .5f, py = point.Y + .5f;
        long version = scene.LayoutVersion;
        Require(scene.PressPointer(px,py) && scene.Pressed == root && scene.VisibleFocus is null &&
            scene.RoutesTouchToGesture(px+9,py), "projected cube press, pointer modality and touch");
        scene.MovePointer(px+4,py+2);
        Require(pose.World == initial, "drag threshold");
        scene.MovePointer(px+180,py+30);
        Require(pose.TurnY == 90 && pose.TurnX == -15 && pose.World != initial && scene.LayoutVersion == version,
            "screen displacement rotates cube across faces without layout");
        Require(scene.CancelPointer() && pose.World == initial && scene.Pressed is null, "lost capture rolls back");
        Require(scene.PressPointer(140,140), "center press");
        scene.MovePointer(170,170);
        Require(scene.ReleasePointer(500,180) is null && pose.TurnY == 180 && pose.TurnX == -20,
            "captured release outside consumes click");
        scene.Arrange(400,350);
        Require(root.Geometry == pose && pose.TurnY == 180, "resize preserves orientation");
        scene.Mount(recipe);
        scene.Arrange(380,320);
        Require(scene.Boxes[0].Node.Geometry!.World == initial, "reusing recipe isolates drag state");

        int clicks = 0;
        scene.Mount(Fluent.Cube(120, Fluent.Button("Open", () => { clicks++; }).Size(120,120),
            Panel(), Panel(), Panel(), Panel(), Panel()).DragRotate().Margin(80));
        scene.Arrange(380,320,renderer);
        Require(scene.PressPointer(140,140) && scene.Pressed != scene.Boxes[0].Node, "face controls own the pointer");
        scene.ReleasePointer(140,140)?.Invoke();
        Require(clicks == 1, "cube face button fires exactly once");
        scene.Mount(Fluent.Cube(120).Perspective(1).DragRotate());
        scene.Arrange(380,320);
        Require(!scene.PressPointer(60,60) && !scene.MoveFocus(false), "no interaction with culled faces");

        bool rejected = false;
        try { Panel().DragRotate(); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected, "DragRotate requires Cube");
        Console.WriteLine("PASS cube drag, picking, cancellation, keyboard and face controls");
    }

    private static void CheckPlanes()
    {
        var r = new UiRect(10, 20, 320, 180);
        var camera = Camera.For(r, ElementTransform.Identity, 0);
        Require(camera.Project(PlaneSpace.Identity).Bounds(r) == r, "identity");
        foreach (int angle in new[] { -180,-91,-90,-89,-45,0,45,89,90,91,180 })
        {
            var h = camera.Project(PlaneSpace.Pose(0,angle,170,110,0));
            Require(h.TryInvert(out var inverse) == (Math.Abs(angle) != 90), "edge-on singularity");
            if (Math.Abs(angle) == 90) continue;
            Require((h.Determinant > 0) == (Math.Abs(angle) < 90), "winding");
            foreach (float x in new[] { 10f,170f,330f })
                Require(h.Map(x,20,out var u,out var v) && inverse.Map(u,v,out var a,out var b,true)
                    && Math.Abs(a-x) <= .01 && Math.Abs(b-20) <= .01, "projection round-trip");
        }
        var hinge = camera.Project(PlaneSpace.Pose(35,65,10,20,0));
        Require(hinge.Map(10,20,out var hx,out var hy) && hx == 10 && hy == 20, "offset pivot");
        var near = new Camera(170,110,20).Project(PlaneSpace.Pose(0,60,170,110,0));
        Require(!near.Map(10,20,out _,out _) && near.Bounds(r) is { Width: > 0 and < 1e9f }, "near clipping");
        Require(!camera.Project(PlaneSpace.Pose(double.NaN,0,0,0,0)).TryInvert(out _) &&
            hinge.Bounds(new(0,0,float.MaxValue,0)) == default, "invalid / empty planes");
        Console.WriteLine("PASS 9A");
        var element = Card("profile").Rotate(45).Rotate(x: 20).Rotate(y: 30).Rotate(12, -18)
            .Rotate(x: Motion.Loop(0, 360, 2)).Rotate(y: 0).Perspective(600);
        Func<double,FluentElement> old = element.Rotate;
        old(45).Child(Toggle("typed").Rotate(y: 22).DayNight());
        FluentToggle typed = Toggle("t").Rotate(1.5).Rotate(() => 42).Rotate(Motion.Loop(0, 90, 2))
            .Rotate(12,-18).Rotate(x: 0).Depth(15).Float().Delay(100).Stagger(50);
        var scene = new RenderScene();
        scene.Mount(element);
        scene.Arrange(400,300);
        Require(scene.Boxes[0].Node is { Transform.Rotation: 45, Plane: { MotionX: not null, Y: 0, Distance: 600 } }
            && scene.Boxes[1].Node.Plane?.Y == 22, "typed capture");
        var parent = Panel("captured").Child(typed);
        typed.Rotate(y: 0);
        parent.Apply(scene);
        scene.Arrange(400,300);
        Require(scene.Boxes[^1].Node.Plane is { X: 0, Y: -18 }, "immutable child pose");
        Console.WriteLine("PASS 9B");
        TestPlaneFrames();
        DrawingGoals();
        TestVolume();
        CheckCubeDrag();
        TestPortableGoals();
    }
}
