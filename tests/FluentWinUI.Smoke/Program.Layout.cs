using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckLayout()
    {
        CheckChildComposition();
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        var grid = FluentElement.Design("grid").Grid(minColumnWidth: 80, gap: 10).Padding(12);
        string? clicked = null;
        foreach (string id in new[] { "first", "second", "third", "fourth" })
            FluentElement.Design(id).AsButton().Height(36).OnClick(() => clicked = id).Apply(grid);
        grid.Apply(scene);

        scene.Arrange(360, 240, renderer);
        var gridBounds = FindBox(scene, "grid").Bounds;
        var first = FindBox(scene, "first");
        var second = FindBox(scene, "second");
        var third = FindBox(scene, "third");
        var fourth = FindBox(scene, "fourth");
        RequireNear(first.Bounds.X - gridBounds.X, 12, "The first column starts after left padding");
        RequireNear(first.Bounds.Y - gridBounds.Y, 12, "The first row starts after top padding");
        RequireNear(second.Bounds.Y, first.Bounds.Y, "The first two columns share their top edge");
        RequireNear(third.Bounds.Y, first.Bounds.Y, "The third column fits in the first row");
        RequireNear(second.Bounds.X - first.Bounds.Right, 10, "The column gap matches the configured gap");
        RequireNear(third.Bounds.Width, first.Bounds.Width, "Available width is divided into equal columns");
        RequireNear(fourth.Bounds.Y - first.Bounds.Bottom, 10, "The fourth item starts after a row gap");

        var (oldX, oldY) = Center(third);
        Require(scene.PressPointer(oldX, oldY), "A wide grid cell is hit-testable.");
        scene.Arrange(220, 240, renderer);
        Require(scene.ReleasePointer(oldX, oldY) is null, "A pressed cell cannot activate from its previous position after reflow.");
        var narrowFirst = FindBox(scene, "first");
        var narrowSecond = FindBox(scene, "second");
        var narrowThird = FindBox(scene, "third");
        RequireNear(narrowThird.Bounds.X, narrowFirst.Bounds.X, "Narrow layout fits a single column");
        RequireNear(narrowThird.Bounds.Y - narrowSecond.Bounds.Bottom, 10, "Narrow layout keeps the row gap");
        var (x, y) = Center(narrowThird);
        Require(scene.PressPointer(x, y), "The relocated cell remains hit-testable.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicked == "third", "Hit testing and click dispatch use rearranged grid cells.");

        var row = FluentElement.Design("row").HStack(gap: 10).Padding(12);
        FluentElement.Design("fixed").Size(80, 32).Apply(row);
        FluentElement.Design("auto").Height(40).Apply(row);
        row.Apply(scene);
        scene.Arrange(360, 250, renderer);
        var rowBox = FindBox(scene, "row");
        var fixedBox = FindBox(scene, "fixed");
        var autoBox = FindBox(scene, "auto");
        RequireNear(fixedBox.Bounds.Width, 80, "Horizontal stacks honor an explicit child width");
        RequireNear(autoBox.Bounds.Y, fixedBox.Bounds.Y, "Horizontal siblings share a top edge");
        RequireNear(autoBox.Bounds.X - fixedBox.Bounds.Right, 10, "Horizontal stacks honor gap");
        RequireNear(rowBox.Bounds.Right - autoBox.Bounds.Right, 12, "An automatic sibling fills the remaining padded width");

        CheckAncestorClip(renderer);
        CheckCenteredStrip(renderer);
        Console.WriteLine("Grid, stack alignment, reflow, hit testing and ancestor clip passed.");
    }

    private static void CheckCenteredStrip(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        int selection = 1;
        double offset = 0;
        ElementPointerEvent pointer = default;
        FluentElement.Panel("strip").CenteredStrip(() => selection, () => offset, itemWidthRatio: .52).Height(64).Padding(8)
            .Child(
                FluentElement.Button("previous").Height(48).OnClick(() => selection = 0),
                FluentElement.Button("featured").Height(48).OnPointer(input => pointer = input),
                FluentElement.Button("next").Height(48)).Apply(scene);

        scene.Arrange(360, 160, renderer);
        var strip = FindBox(scene, "strip").Bounds;
        var left = FindBox(scene, "previous");
        var center = FindBox(scene, "featured");
        var right = FindBox(scene, "next");
        RequireNear(Center(center).X, strip.X + strip.Width / 2, "Selected card is centered");
        Require(left.ClipBounds is { } clip && left.Bounds.X < clip.X && right.Bounds.Right > clip.Right,
            "Both neighbors extend beyond the clipped track.");
        var (x, centerY) = Center(center);
        Require(scene.PressPointer(x, centerY), "The featured card captures the pointer.");
        offset = 24;
        scene.Arrange(360, 160, renderer);
        RequireNear(Center(FindBox(scene, "featured")).X, x + 24, "The strip follows the drag offset");
        scene.MovePointer(x + 24, centerY);
        RequireNear(pointer.SceneX, x + 24, "Scene coordinates remain stable as the card moves");
        RequireNear(pointer.Position.X, center.Bounds.Width / 2, "Local coordinates track the card's new position");
        scene.CancelPointer();
        offset = 0;
        scene.Arrange(360, 160, renderer);
        var y = Center(left).Y;
        Require(!scene.PressPointer(strip.X + 4, y), "Clipped artwork cannot receive clicks outside the track.");
        Require(scene.PressPointer(strip.X + 12, y), "The visible portion of a neighbor takes clicks.");
        scene.ReleasePointer(strip.X + 12, y)?.Invoke();
        Require(selection == 0, "The neighboring button changes the selection.");

        scene.Arrange(270, 160, renderer);
        strip = FindBox(scene, "strip").Bounds;
        RequireNear(Center(FindBox(scene, "previous")).X, strip.X + strip.Width / 2, "A new selection stays centered after resizing");
        Require(FindBox(scene, "next").Bounds.X < strip.X, "The preceding neighbor wraps around.");
    }

    private static void CheckChildComposition()
    {
        var scene = new RenderScene();
        int clicks = 0;
        var row = FluentElement.Panel("row").HStack(8).Child(
            FluentElement.Button("first").Text("Primero").OnClick(() => clicks++),
            FluentElement.Panel("section").Child(FluentElement.Design("label").Text("Segundo")));

        try
        {
            row.Child(FluentElement.Design("partial"), FluentElement.Design("first"));
            throw new Exception("Child accepted a duplicate sibling ID.");
        }
        catch (InvalidOperationException)
        {
            // A failed batch must leave the existing children in place.
        }

        row.Apply(scene);
        scene.Arrange(360, 160);
        var boxes = scene.Boxes;
        Require(boxes.Length == 4 && boxes[0].Node.Id == "row" && boxes[1].Node.Id == "first" &&
            boxes[2].Node.Id == "section" && boxes[3].Node.Id == "label", "Child preserves order and mounts nested controls.");
        Require(boxes[1].Bounds.Right < boxes[2].Bounds.X, "Child respects the parent layout.");
        var (x, y) = Center(boxes[1]);
        Require(scene.PressPointer(x, y), "A button mounted using Child takes input.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1, "Child preserves the button callback.");
    }

    private static void CheckAncestorClip(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        var parent = FluentElement.Design("clip-parent").Size(120, 36);
        FluentElement.Design("oversize").Size(120, 76).Background("#F00000").OnClick(() => { }).Apply(parent);
        parent.Apply(scene);
        scene.Arrange(300, 160, renderer);
        var inside = FindBox(scene, "clip-parent").Bounds;
        int x = (int)inside.X + 12;
        int y = (int)inside.Bottom;
        using var bitmap = new SKBitmap(300, 160);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(x, y - 4).Red > 200, "The portion of a child inside a parent is drawn.");
        Require(bitmap.GetPixel(x, y + 4).Alpha == 0, "An overflow child is clipped to its parent when drawn.");
        Require(!scene.PressPointer(x, y + 4), "A clipped child cannot receive a pointer from outside the parent.");
        Require(scene.PressPointer(x, y - 4), "The visible part of a clipped child still receives pointers.");
    }
}
