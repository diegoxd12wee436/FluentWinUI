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
        FluentElement.Design("shape").AsButton().Size(40, 40).Background("#00000000")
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
        Require(scene.Hovered?.Id == "behind" && events.Count == 0, "A miss reaches the underlying element.");
        float x = shape.X + 20;
        float y = shape.Y + 20;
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
        Require(events[^1] is { Kind: ElementPointerEventKind.Moved, IsOver: false, Position.X: 55 },
            "The pressed target receives movement outside its bounds.");
        Require(scene.ReleasePointer(outside, y) is null &&
            events[^1] is { Kind: ElementPointerEventKind.Released, IsOver: false } && clicks == 0,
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

        SKColor Pixel(float screenX, float screenY) => bitmap.GetPixel((int)(screenX * scale), (int)(screenY * scale));
    }
}
