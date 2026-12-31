using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Skia.Shape;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckCustomDrawing()
    {
        var scene = new RenderScene();
        var events = new List<ElementPointerEvent>();
        var overlay = FluentElement.Panel("overlay").Overlay();
        int clicks = 0;
        FluentElement.Button("behind").Size(60, 48).Background("#000000").BorderRadius(0).Apply(overlay);
        FluentElement.Design("shape").AsButton().Size(40, 40).Background("#00000000").BorderRadius(0)
            .Cursor(CursorKind.ResizeEW)
            .Draw(context =>
            {
                using var paint = new SKPaint { Color = context.IsPressed ? SKColors.Yellow : SKColors.Lime };
                context.Canvas.DrawCircle(20, 20, 10, paint);
                paint.Color = SKColors.Red;
                context.Canvas.DrawRect(context.Width - 2, 1, 10, 4, paint);
                context.Canvas.Save();
                context.Canvas.Translate(90, 90);
            })
            .HitTest(point => Math.Pow(point.X - 20, 2) + Math.Pow(point.Y - 20, 2) <= 100)
            .OnPointer(events.Add).OnClick(() => clicks++).Apply(overlay);
        overlay.Apply(scene);
        (float X, float Y)[] existingPoints = [(2, 21), (28, 21)];
        FluentElement.Design("after").Size(32, 24).Shapes("#FFFFFF", draw => draw
            .Rectangle(0, 0, 32, 24, "#0000FF")
            .Line(2.25, 3, 29, 3, 1.75)
            .Circle(7, 14, 3.5, "#00FF00")
            .Polygon("#FF0000", (20.25, 8), (28, 20), (14, 20))
            .Polyline("#00FFFF", 1.5, existingPoints)).Apply(scene);
        Shape[] fixedShapes = [Line(2, 4.25, 27, 4.25, 1.75), Circle(20, 14, 4.25)];
        FluentElement.Design("fixed").Size(32, 20).Shapes("#FF00FF", fixedShapes).Apply(scene);
        fixedShapes[0] = Line(2, 8, 27, 8, 2);

        using var renderer = new SkiaRenderer();
        scene.Arrange(200, 140, renderer);
        var shape = FindBox(scene, "shape").Bounds;
        var after = FindBox(scene, "after").Bounds;
        var fixedBox = FindBox(scene, "fixed").Bounds;
        const int scale = 2;
        using var bitmap = new SKBitmap(200 * scale, 140 * scale);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(scale);
        renderer.Draw(canvas, scene);

        Require(Pixel(shape.X + 20, shape.Y + 20) == SKColors.Lime, "Custom drawing uses local DIPs at 200%.");
        Require(Pixel(shape.Right - 1, shape.Y + 2) == SKColors.Red &&
            Pixel(shape.Right + 1, shape.Y + 2) == SKColors.Black, "Custom drawing is clipped to its bounds.");
        Require(Pixel(after.X + 5, after.Y + 5) == SKColors.Blue, "Custom transforms and saves do not leak.");
        Require(Pixel(after.X + 12, after.Y + 3) == SKColors.White &&
            Pixel(after.X + 7, after.Y + 14) == SKColors.Lime && Pixel(after.X + 20, after.Y + 15) == SKColors.Red &&
            Pixel(after.X + 12, after.Y + 21) == SKColors.Cyan,
            "Fluent lines, circles and polygons draw in local coordinates without sharing paint styles.");
        Require(Pixel(fixedBox.X + 12, fixedBox.Y + 4) == SKColors.Magenta &&
            Pixel(fixedBox.X + 20, fixedBox.Y + 14) == SKColors.Magenta,
            "Fixed shapes share one color and keep their original geometry after the source array changes.");

        scene.MovePointer(shape.X + 2, shape.Y + 2);
        Require(scene.Hovered?.Id == "behind" && events.Count == 0 && scene.PointerCursor is null,
            "A miss reaches the underlying element and leaves its default cursor.");
        float x = shape.X + 20;
        float y = shape.Y + 20;
        scene.MovePointer(x, y);
        Require(scene.PointerCursor == CursorKind.ResizeEW, "A cursor follows custom hit geometry.");
        events.Clear();
        scene.LeavePointer();
        Require(scene.PointerCursor is null, "Leaving the scene restores the default cursor.");
        events.Clear();
        Require(scene.PressPointer(x, y), "The visible shape accepts a press.");
        Require(events.Select(input => input.Kind).SequenceEqual(new[]
        {
            ElementPointerEventKind.Entered, ElementPointerEventKind.Pressed
        }), "The shape receives enter and press in order.");
        Require(events[^1].Position == new ElementPointerPosition(20, 20, 40, 40), "Pointer coordinates are local DIPs.");
        renderer.Draw(canvas, scene);
        Require(Pixel(x, y) == SKColors.Yellow, "Custom drawing sees pressed state.");

        float outside = shape.Right + 15;
        Require(scene.MovePointer(outside, y), "A captured drag requests redraw outside the shape.");
        Require(scene.PointerCursor == CursorKind.ResizeEW, "A captured target keeps its cursor outside the shape.");
        Require(events[^1] is { Kind: ElementPointerEventKind.Moved, IsOver: false, Position.X: 55 },
            "The pressed target receives movement outside its bounds.");
        Require(scene.ReleasePointer(outside, y) is null &&
            events[^1] is { Kind: ElementPointerEventKind.Released, IsOver: false } && clicks == 0 &&
            scene.PointerCursor is null,
            "Releasing outside ends capture without activating the button.");

        scene.PressPointer(x, y);
        scene.Arrange(0, 0, renderer);
        Require(events[^1].Kind == ElementPointerEventKind.Canceled && scene.Pressed is null &&
            scene.ReleasePointer(x, y) is null, "Losing the visible target cancels a drag.");

        scene.Arrange(200, 140, renderer);
        scene.PressPointer(x, y);
        scene.CancelPointer();
        Require(events[^1].Kind == ElementPointerEventKind.Canceled, "Capture loss reaches the original handler.");
        scene.PressPointer(x, y);
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1, "A custom shape can still use normal button activation.");
        Console.WriteLine("Custom drawing, clipping, hit geometry, drag and cancellation passed.");
        CheckPointerCursors(renderer);
        CheckPointerGestures(renderer);

        SKColor Pixel(float screenX, float screenY) => bitmap.GetPixel((int)(screenX * scale), (int)(screenY * scale));
    }

    private static void CheckPointerCursors(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        bool enabled = true;
        int clicks = 0;
        FluentElement.Panel("overlay").Overlay().Child(
            FluentElement.Button("link").Size(120, 50).Cursor(CursorKind.Hand).OnClick(() => clicks++),
            FluentElement.Design("cursor-zone").Size(70, 50).Cursor(CursorKind.IBeam).Enabled(() => enabled)
        ).Apply(scene);
        scene.Arrange(200, 130, renderer);
        var bounds = FindBox(scene, "cursor-zone").Bounds;
        float x = bounds.X + 10;
        float y = bounds.Y + 10;
        scene.MovePointer(x, y);
        Require(scene.PointerCursor == CursorKind.IBeam && scene.Hovered?.Id == "link",
            "A cursor-only overlay takes visual precedence while passing pointer input through.");
        scene.PressPointer(x, y);
        Require(scene.PointerCursor == CursorKind.Hand, "The pressed target owns its explicit cursor.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1 && scene.PointerCursor == CursorKind.IBeam,
            "Release restores the hovered cursor and activates the underlying button.");
        enabled = false;
        scene.RefreshEnabled();
        Require(scene.PointerCursor == CursorKind.Hand, "Disabling a cursor target updates a stationary pointer.");
        scene.Arrange(0, 0, renderer);
        Require(scene.PointerCursor is null, "Clipping away a cursor target restores the default.");
        Console.WriteLine("Pointer cursor precedence, passive hit testing and stationary updates passed.");
    }

    private static void CheckPointerGestures(SkiaRenderer renderer)
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        var moves = new List<DragGesture>();
        var ends = new List<DragGesture>();
        var raw = new List<ElementPointerEventKind>();
        int clicks = 0;
        int cancels = 0;
        int left = 0;
        int up = 0;
        bool enabled = true;
        FluentElement.Button("drag").Size(120, 100).Enabled(() => enabled).OnClick(() => clicks++)
            .OnPointer(input => raw.Add(input.Kind))
            .OnDrag(moves.Add, ends.Add, () => cancels++, DragAxis.Horizontal)
            .OnSwipe(SwipeDirection.Left, () => left++, minimumDistance: 24)
            .Apply(scene);
        FluentElement.Design("swipe").Size(120, 100)
            .OnSwipe(SwipeDirection.Up, () => up++).Apply(scene);
        scene.Arrange(160, 210, renderer);
        var (x, y) = Center(FindBox(scene, "drag"));

        scene.PressPointer(x, y);
        scene.MovePointer(x + 3, y);
        scene.MovePointer(x + 8, y + 12);
        scene.ReleasePointer(x + 8, y + 12)?.Invoke();
        Require(clicks == 1 && moves.Count == 0 && ends.Count == 0 &&
            raw.Contains(ElementPointerEventKind.Released),
            "Small or cross-axis movement preserves clicks and raw pointer delivery.");

        scene.PressPointer(x, y);
        clock.Advance(20);
        Require(scene.MovePointer(x - 10, y), "A recognized drag requests a frame.");
        clock.Advance(20);
        scene.MovePointer(x - 30, y + 2);
        clock.Advance(10);
        Require(scene.ReleasePointer(x - 30, y + 2) is null && clicks == 1 && left == 1 &&
            moves.Count == 2 && ends.Single() is { DeltaX: -30, DeltaY: 2, VelocityX: -1000, VelocityY: 100 },
            "Gestures coexist, report recent velocity in DIPs per second, and consume the pointer click.");

        scene.PressPointer(x, y);
        clock.Advance(20);
        scene.MovePointer(x + 20, y);
        clock.Advance(120);
        Require(scene.ReleasePointer(x + 20, y) is null && ends[^1].VelocityX == 0 && left == 1,
            "Holding still before release clears velocity and does not trigger an opposite swipe.");

        scene.PressPointer(x, y);
        scene.MovePointer(x - 10, y);
        Require(scene.ReleasePointer(x, y) is null && left == 1,
            "Returning to the origin after recognition suppresses the click without swiping.");

        scene.PressPointer(x, y);
        scene.MovePointer(x - 80, y);
        Require(scene.ReleasePointer(x - 80, y) is null && left == 2 && ends[^1].DeltaX == -80,
            "Captured gestures complete outside the original bounds.");

        int completed = ends.Count;
        scene.PressPointer(x, y);
        scene.MovePointer(x - 40, y);
        scene.CancelPointer();
        Require(scene.ReleasePointer(x - 40, y) is null && cancels == 1 && ends.Count == completed && left == 2,
            "Capture loss cancels the active drag once without firing the swipe or click.");

        scene.PressPointer(x, y);
        scene.MovePointer(x - 40, y);
        enabled = false;
        scene.RefreshEnabled();
        Require(scene.Pressed is null && cancels == 2 && scene.ReleasePointer(x, y) is null,
            "A target that becomes disabled loses gesture capture.");
        enabled = true;
        scene.RefreshEnabled();
        scene.PressPointer(x, y);
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 2, "A fresh click works after cancellation.");

        var (swipeX, swipeY) = Center(FindBox(scene, "swipe"));
        Require(scene.PressPointer(swipeX, swipeY), "A gesture-only element participates in hit testing.");
        scene.MovePointer(swipeX, swipeY + 35);
        scene.ReleasePointer(swipeX, swipeY + 35);
        scene.PressPointer(swipeX, swipeY);
        scene.ReleasePointer(swipeX, swipeY - 35);
        Require(up == 1, "A swipe needs its registered direction and recognizes release-only motion.");

        var swipeButton = new RenderScene(clock);
        FluentElement.Button("swipe-click").Size(120, 100).OnClick(() => clicks++)
            .OnSwipe(SwipeDirection.Down, () => throw new InvalidOperationException("A short swipe must not dispatch."))
            .Apply(swipeButton);
        swipeButton.Arrange(160, 110, renderer);
        var (buttonX, buttonY) = Center(FindBox(swipeButton, "swipe-click"));
        swipeButton.PressPointer(buttonX, buttonY);
        swipeButton.ReleasePointer(buttonX, buttonY + 12)?.Invoke();
        Require(clicks == 2, "A recognized swipe candidate suppresses clicks before it reaches its completion distance.");
        Console.WriteLine("Drag and swipe thresholds, velocity, capture, cancellation and click suppression passed.");
    }
}
