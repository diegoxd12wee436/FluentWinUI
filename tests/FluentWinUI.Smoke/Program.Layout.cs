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
        CheckAdaptiveLayout(renderer);
        CheckLayoutConstraints(renderer);
        CheckResponsiveLayout(renderer);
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
        CheckPaintTransforms(renderer);
        Console.WriteLine("Grid, stack alignment, reflow, hit testing and ancestor clip passed.");
    }

    private static void CheckPaintTransforms(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(240, 168);
        using var canvas = new SKCanvas(bitmap);
        var plain = ArrangeSquare(0);
        var rotated = ArrangeSquare(45);
        var square = FindBox(rotated, "square");
        var neighbor = FindBox(rotated, "neighbor");
        Require(square.Bounds == FindBox(plain, "square").Bounds &&
            neighbor.Bounds == FindBox(plain, "neighbor").Bounds,
            "A paint rotation preserves the measured square and its neighbor.");
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, plain);
        int x = (int)square.Bounds.X;
        int y = (int)square.Bounds.Y;
        Require(bitmap.GetPixel(x + 2, y + 2) == SKColors.Red, "The unrotated square fills its corner.");

        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, rotated);
        Require(bitmap.GetPixel(x + 2, y + 2).Alpha == 0 && bitmap.GetPixel(x + 44, y + 20) == SKColors.Red,
            "The square rotates 45 degrees around its center.");
        Require(bitmap.GetPixel(x - 2, y + 20).Alpha == 0,
            "The rotated drawing respects the untransformed ancestor clip.");
        Require(bitmap.GetPixel((int)neighbor.Bounds.X + 3, y + 3) == SKColors.Blue,
            "The canvas transform is restored before drawing a sibling.");
        Require(!rotated.PressPointer(x + 44, y + 20) && rotated.PressPointer(x + 2, y + 2),
            "Hit testing continues to use the original bounds.");

        var combined = new RenderScene();
        FluentElement.Design("bar").Size(20, 10).Background("#FF0000")
            .Pivot(0, 0).Scale(2, 1).Rotate(90).Translate(25, 0).Apply(combined);
        combined.Arrange(bitmap.Width, bitmap.Height, renderer);
        var bar = FindBox(combined, "bar").Bounds;
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, combined);
        x = (int)bar.X;
        y = (int)bar.Y;
        Require(bitmap.GetPixel(x + 20, y + 34) == SKColors.Red &&
            bitmap.GetPixel(x + 14, y + 25).Alpha == 0 &&
            bitmap.GetPixel(x + 20, y + 42).Alpha == 0,
            "Scale and quarter turn use the selected pivot before translation.");
        long allocated = MeasureWarmAllocations(renderer, canvas, combined);
        Console.WriteLine($"Transformed drawing: {allocated} managed bytes / 256 draws (best of three).");
        Require(allocated <= 1024, "Warm drawing of transformed elements exceeded the managed allocation budget.");
        Console.WriteLine("Paint transforms, fixed hit bounds and parent clipping passed.");

        RenderScene ArrangeSquare(double degrees)
        {
            var scene = new RenderScene();
            FluentElement.Panel("frame").Size(132, 76).HStack(gap: 16)
                .Child(
                    FluentElement.Design("square").Size(40, 40).Background("#FF0000")
                        .Rotate(degrees).OnClick(() => { }),
                    FluentElement.Design("neighbor").Size(40, 40).Background("#0000FF"))
                .Apply(scene);
            scene.Arrange(bitmap.Width, bitmap.Height, renderer);
            return scene;
        }
    }

    private static void CheckAdaptiveLayout(SkiaRenderer renderer)
    {
        try
        {
            FluentElement.Panel("invalid").Grid("40, , *");
            throw new InvalidOperationException("A grid with an empty column was accepted.");
        }
        catch (ArgumentException) { }

        var scene = new RenderScene();
        var visibility = ElementVisibility.Hidden;
        FluentElement.Panel("tracks").Grid("60, Auto, *, 2*", gap: 8).Child(
            FluentElement.Panel("fixed").Height(20).Margin(4, 3),
            FluentElement.Panel("auto").Size(50, 20).Margin(5, 0),
            FluentElement.Panel("one").Height(20),
            FluentElement.Panel("two").Height(20)).Apply(scene);
        FluentElement.Panel("vertical-spacer").Height(100).VStack(5).Child(
            FluentElement.Panel("top").Height(20), FluentElement.Spacer("spring"),
            FluentElement.Panel("bottom").Height(20)).Apply(scene);
        FluentElement.Panel("horizontal-spacer").Width(200).HStack(5).Child(
            FluentElement.Panel("lead").Size(35, 20), FluentElement.Spacer("horizontal-spring"),
            FluentElement.Panel("trail").Size(40, 20)).Apply(scene);
        FluentElement.Panel("group").VStack(4).Child(
            FluentElement.Panel("switch").Visibility(() => visibility).Child(
                FluentElement.Button("concealed").Size(60, 20)),
            FluentElement.Button("survivor").Size(60, 20)).Apply(scene);

        scene.Arrange(360, 360, renderer);
        var tracks = FindBox(scene, "tracks").Bounds;
        var fixedBox = FindBox(scene, "fixed").Bounds;
        RequireNear(fixedBox.X, tracks.X + 4, "Margin offsets the element inside its track");
        RequireNear(fixedBox.Width, 52, "The fixed track includes both horizontal margins");
        RequireNear(FindBox(scene, "one").Bounds.X, tracks.X + 136, "Auto uses the child's intrinsic width and margins");
        RequireNear(FindBox(scene, "two").Bounds.Width, 2 * FindBox(scene, "one").Bounds.Width, "Star columns split space by weight");
        RequireNear(FindBox(scene, "bottom").Bounds.Bottom, FindBox(scene, "vertical-spacer").Bounds.Bottom,
            "A vertical spacer fills a fixed-height stack");
        RequireNear(FindBox(scene, "trail").Bounds.Right, FindBox(scene, "horizontal-spacer").Bounds.Right,
            "A horizontal spacer pushes the last child to the far edge");
        var hidden = FindBox(scene, "concealed");
        var (x, y) = Center(hidden);
        Require(hidden.IsHidden && !scene.PressPointer(x, y) && !scene.FocusNode(hidden.Node),
            "Hidden ancestors suppress painting, hit testing and focus for descendants");
        float previousY = FindBox(scene, "survivor").Bounds.Y;
        visibility = ElementVisibility.Collapsed;
        scene.Arrange(296, 360, renderer);
        RequireNear(FindBox(scene, "survivor").Bounds.Y, previousY - 24, "Collapsed releases the subtree's space and gap");
        RequireNear(FindBox(scene, "fixed").Bounds.Width, 52, "Fixed widths survive resizing");

        var emptyTrack = new RenderScene();
        FluentElement.Panel("empty-track").Grid("*, 50", gap: 8)
            .Child(FluentElement.Panel("filled-track").Height(10)).Apply(emptyTrack);
        emptyTrack.Arrange(300, 100, renderer);
        RequireNear(FindBox(emptyTrack, "filled-track").Bounds.Width, 194, "An explicit fixed track survives without a child");

        var opacity = new RenderScene();
        FluentElement.Panel("fade").Overlay().Size(50, 50).Background("#FFFFFF").Opacity(.5)
            .Child(FluentElement.Panel("opaque-child").Size(25, 25).Background("#FFFFFF")).Apply(opacity);
        opacity.Arrange(110, 110, renderer);
        using var bitmap = new SKBitmap(110, 110);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        renderer.Draw(canvas, opacity);
        byte overlap = bitmap.GetPixel(30, 30).Red;
        byte parentOnly = bitmap.GetPixel(62, 62).Red;
        Require(overlap is >= 126 and <= 129 && parentOnly == overlap, "Opacity composites overlapping children once as a group");

        var carousel = new RenderScene();
        FluentElement.Panel("readable-strip").CenteredStrip(() => 0, offset: null, itemWidthRatio: .5,
            gap: 8, minimumItemWidth: 180).Child(FluentElement.Panel("view").Height(32)).Apply(carousel);
        carousel.Arrange(280, 120, renderer);
        RequireNear(FindBox(carousel, "view").Bounds.Width, 180, "The selected card keeps its minimum width in a compact strip");
        carousel.Arrange(180, 120, renderer);
        RequireNear(FindBox(carousel, "view").Bounds.Width, 132, "The selected card fits when the strip is narrower than its minimum");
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
