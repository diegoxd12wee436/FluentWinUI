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
        CheckFlow(renderer);
        CheckAutoGrid(renderer);
        CheckGridCells(renderer);
        CheckPopupLayer(renderer);
        CheckBadge(renderer);
        CheckTooltip(renderer);
        var scene = new RenderScene();
        var grid = FluentElement.Design("grid").Margin(24).Grid(minColumnWidth: 80, gap: 10).Padding(12);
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
        Console.WriteLine("Grid tracks and spans, stack alignment, reflow, hit testing and ancestor clip passed.");
    }

    private static void CheckAutoGrid(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        FluentElement Items(string id) => FluentElement.Panel(id).Child(
            FluentElement.Panel(id + "-a").Height(20),
            FluentElement.Panel(id + "-b").Height(20));
        Items("auto").AutoGrid(160, gap: 8).Apply(scene);
        Items("legacy").Grid(minColumnWidth: 160, gap: 8).Apply(scene);
        Items("adaptive").Grid("80, *", gap: 8)
            .AtWidth(w => w >= 328, layout => layout.AutoGrid()).Apply(scene);

        UiRect Bounds(string id) => FindBox(scene, id).Bounds;
        scene.Arrange(328, 300, renderer);
        foreach (string id in new[] { "auto", "legacy", "adaptive" })
        {
            var a = Bounds(id + "-a");
            var b = Bounds(id + "-b");
            Require(a.Width == 160 && b.Width == 160 && b.X == a.Right + 8 && b.Y == a.Y,
                "Two automatic columns fit at the exact threshold including the gap.");
        }
        scene.Arrange(327, 300, renderer);
        Require(Bounds("auto-a").Width == 327 && Bounds("auto-b").Y == Bounds("auto-a").Bottom + 8 &&
            Bounds("legacy-b").Y == Bounds("legacy-a").Bottom + 8,
            "One DIP below the threshold both numeric grid forms wrap to one column.");
        Require(Bounds("adaptive-a").Width == 80 && Bounds("adaptive-b").Width == 239,
            "The explicit grid template resumes outside the responsive rule.");
        Reject(() => Items("bad").AutoGrid(0), "minColumnWidth");
        Reject(() => Items("bad").AutoGrid(gap: -1), "gap");
    }

    private static void CheckGridCells(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        bool clicked = false;
        FluentElement.Panel("tracks").Grid(columns: "80, Auto, *, 2*", rows: "30, Auto, *, 2*", gap: 10).Child(
            FluentElement.Panel("automatic"),
            FluentElement.Panel("header").Cell(0, 0, columnSpan: 2).Height(50),
            FluentElement.Panel("intrinsic").Cell(1, 1).Size(50, 40),
            FluentElement.Panel("centered").Cell(2, 0).Height(10).VAlign(Align.Center),
            FluentElement.Button("span").Cell(2, 1, rowSpan: 2, columnSpan: 2).OnClick(() => clicked = true),
            FluentElement.Panel("last-star").Cell(3, 3),
            FluentElement.Panel("collapsed").Cell(8, 8).VisibleWhen(_ => false)).Apply(scene);
        scene.ArrangeBackground(320, 220, renderer);

        var header = FindBox(scene, "header").Bounds;
        var automatic = FindBox(scene, "automatic").Bounds;
        var intrinsic = FindBox(scene, "intrinsic").Bounds;
        var span = FindBox(scene, "span").Bounds;
        var last = FindBox(scene, "last-star").Bounds;
        RequireNear(header.Width, 140, "A span includes the gap between its columns");
        RequireNear(header.Height, 30, "Fixed rows cap child height");
        RequireNear(automatic.X, 150, "Explicit children reserve cells before automatic placement");
        RequireNear(intrinsic.Y, 40, "Auto rows follow the fixed row and its gap");
        RequireNear(automatic.Width * 2, last.Width, "Star columns divide remaining width by weight");
        RequireNear(last.Height, 80, "Star rows divide remaining height by weight");
        RequireNear(span.Height, 130, "A row span includes both star rows and the gap between them");
        RequireNear(FindBox(scene, "centered").Bounds.Y, 105, "Explicit alignment uses the allocated row height");
        Require(scene.PressPointer(120, 135), "A spanning button is hit-testable across the internal row gap.");
        scene.ReleasePointer(120, 135)?.Invoke();
        Require(clicked, "The spanning button receives the click.");

        var natural = new RenderScene();
        FluentElement.Panel("auto-height").Width(272).Grid(columns: "Auto, Auto", rows: "Auto, Auto, *, 2*", gap: 8).Child(
            FluentElement.Panel("first-row").Cell(0, 0).Size(30, 20),
            FluentElement.Panel("auto-span").Cell(0, 0, rowSpan: 2, columnSpan: 2).Size(108, 72),
            FluentElement.Panel("natural-star").Cell(2, 0).Height(18),
            FluentElement.Panel("natural-two-stars").Cell(3, 0).Height(60),
            FluentElement.Panel("implicit-row").Cell(4, 1).Height(12)).Apply(natural);
        natural.Arrange(320, 280, renderer);
        var grid = FindBox(natural, "auto-height").Bounds;
        RequireNear(FindBox(natural, "auto-span").Bounds.Width, 108, "Auto columns grow to fit spanning content");
        RequireNear(FindBox(natural, "natural-star").Bounds.Y - grid.Y, 80, "Auto rows grow to fit spanning content");
        RequireNear(FindBox(natural, "implicit-row").Bounds.Y - grid.Y, 186,
            "Unbounded star rows preserve proportions and are followed by implicit Auto rows");

        var responsive = new RenderScene();
        FluentElement.Panel("variants").Grid("*, *", null).Gap(0)
            .When(width => width >= 240, layout => layout.Grid(columns: "120, *", rows: "25, 40"))
            .When(width => width < 150, layout => layout.Grid("*, *", null)).Child(
                FluentElement.Panel("switching").Height(10),
                FluentElement.Panel("second").Height(10),
                FluentElement.Panel("third").Height(10)).Apply(responsive);
        responsive.Arrange(320, 120, renderer);
        var variant = FindBox(responsive, "variants").Bounds;
        RequireNear(FindBox(responsive, "third").Bounds.Y - variant.Y, 25, "Breakpoints can apply row tracks");
        responsive.Arrange(120, 120, renderer);
        variant = FindBox(responsive, "variants").Bounds;
        RequireNear(FindBox(responsive, "third").Bounds.Y - variant.Y, 10, "Column-only grids keep their natural row heights");

        var empty = new RenderScene();
        FluentElement.Panel("empty-grid").Width(112).Grid(columns: "*", rows: "20, 30", gap: 8).Apply(empty);
        empty.Arrange(160, 120, renderer);
        RequireNear(FindBox(empty, "empty-grid").Bounds.Height, 58, "Declared fixed rows exist without children");

        var nested = new RenderScene();
        FluentElement.Panel("outer").Grid("Auto, *", gap: 0).Child(
            FluentElement.Panel("nested").Grid(columns: "Auto, Auto", rows: "Auto", gap: 5).Child(
                FluentElement.Panel("nested-span").Cell(0, 0, columnSpan: 2).Size(100, 25)),
            FluentElement.Panel("nested-neighbor")).Apply(nested);
        nested.Arrange(200, 120, renderer);
        RequireNear(FindBox(nested, "nested-neighbor").Bounds.X - FindBox(nested, "outer").Bounds.X, 100,
            "A parent Auto column measures a nested grid's spanning content");
    }

    private static void CheckPopupLayer(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(240, 200);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        int backgroundClicks = 0;
        int popupChanges = 0;
        scene.PopupChanged += (_, _) => popupChanges++;
        FluentElement.Panel("page").Overlay().Child(
            FluentElement.Panel("clipping-parent").Size(80, 40).Child(FluentElement.Button("anchor").Size(70, 34)),
            FluentElement.Button("behind-popup").Size(180, 70).Margin(0, 42, 0, 0).Background("#00FF00")
                .OnClick(() => backgroundClicks++),
            FluentElement.Panel("page-scroll").Size(48, 120).Margin(190, 0, 0, 0).Scroll(ScrollAxis.Vertical)
                .Child(FluentElement.Panel("overflow").Height(240))).Apply(scene);
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        var anchor = FindBox(scene, "anchor").Node;
        Require(scene.FocusNode(anchor), "The anchor can take focus before opening the popup.");
        scene.ShowPopup(FluentElement.Panel("popup").Width(100).Padding(12, 0).Gap(0).Background("#0000FF").Child(
            FluentElement.Button("popup-first").Height(30),
            FluentElement.Button("popup-last").Height(30)), anchor);
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        var popup = FindBox(scene, "popup");
        var first = FindBox(scene, "popup-first").Node;
        var last = FindBox(scene, "popup-last").Node;
        var behind = FindBox(scene, "behind-popup").Node;
        RequireNear(popup.Bounds.Y, FindBox(scene, "anchor").Bounds.Bottom, "An anchored popup opens below its anchor");
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(90, 65) == SKColors.Blue, "The popup paints above a later sibling outside the anchor parent's clip.");
        Require(scene.Focused == first && scene.MoveFocus(reverse: true) && scene.Focused == last,
            "Initial focus moves into the popup and Shift+Tab wraps inside it.");
        Require(scene.MoveFocus(reverse: false) && scene.Focused == first && !scene.FocusNode(behind) && !scene.Activate(behind),
            "Tab wraps and background controls cannot receive focus or activation while a popup is open.");
        Require(!scene.ScrollBy(215, 70, 40), "An open popup captures input above the background scroller.");

        scene.ShowPopup(FluentElement.Panel("inner-popup").Size(75, 50).Child(FluentElement.Button("inner-button")), first);
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        Require(scene.Focused == FindBox(scene, "inner-button").Node && !scene.FocusNode(first),
            "Only the topmost popup in the stack can receive focus.");
        Require(scene.DismissPopup() && scene.Focused == first, "Dismissing a nested popup restores focus to its opener.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        Require(scene.PressPointer(130, 75), "An outside press closes the popup and is consumed.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        scene.ReleasePointer(130, 75)?.Invoke();
        Require(!scene.IsPopupOpen && scene.Focused == anchor && popupChanges == 4 && backgroundClicks == 0,
            "Outside dismissal restores focus and prevents a click from reaching the control behind the popup.");
        Require(scene.ScrollBy(215, 70, 40), "The underlying scroller can receive input again after dismissal.");

        scene.ShowPopup(FluentElement.Panel("centered-popup").Size(100, 50));
        scene.ArrangeBackground(160, 120, renderer);
        var centered = FindBox(scene, "centered-popup").Bounds;
        RequireNear(centered.X, 30, "Unanchored popups are centered after resizing");
        RequireNear(centered.Y, 35, "Unanchored popups are centered vertically");
        Require(scene.Focused is null && scene.MoveFocus(reverse: false), "A passive popup still prevents Tab from leaving its scope.");
        Console.WriteLine("Popup stacking, paint order, viewport clipping, focus capture and outside dismissal passed.");
    }

    private static void CheckBadge(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(240, 160);
        using var canvas = new SKCanvas(bitmap);
        var plain = Build(null);
        var decorated = Build("3");
        var owner = FindBox(decorated, "badged");
        Require(owner.Bounds == FindBox(plain, "badged").Bounds &&
            FindBox(decorated, "badge-neighbor").Bounds == FindBox(plain, "badge-neighbor").Bounds &&
            decorated.Boxes.Length == plain.Boxes.Length,
            "Badge paint leaves size, sibling positions and the scene's layout entries unchanged.");

        int sampleX = (int)owner.Bounds.Right - 9;
        int sampleY = (int)owner.Bounds.Y + 2;
        renderer.Draw(canvas, plain);
        Require(bitmap.GetPixel(sampleX, sampleY) == SKColors.Red, "An opaque child occupies the owner's upper corner.");
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, decorated);
        var token = decorated.Palette[ThemeColor.AccentButton];
        var accent = new SKColor(token.Red, token.Green, token.Blue);
        Require(bitmap.GetPixel(sampleX, sampleY) == accent, "The badge paints above the opaque descendant.");
        Require(bitmap.GetPixel(sampleX, (int)owner.Bounds.Y - 2) == accent &&
            !decorated.PressPointer(sampleX, owner.Bounds.Y - 2), "The overhang draws without expanding pointer input.");
        Require(decorated.MoveFocus(reverse: false) && decorated.Focused?.Id == "badge-neighbor",
            "A badge on a panel adds no separate focus stop.");

        var faded = Build("3", opacity: .5);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, faded);
        Require(bitmap.GetPixel(sampleX, sampleY).Alpha is >= 126 and <= 129,
            "The badge and child both paint through the owner's group opacity.");

        var clipped = Build("3", clip: true);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, clipped);
        Require(bitmap.GetPixel(sampleX, sampleY) == accent && bitmap.GetPixel(sampleX, (int)owner.Bounds.Y - 2).Alpha == 0,
            "The badge can extend over the owner while honoring an ancestor's clip.");

        var translated = Build("3", translation: 16);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, translated);
        Require(bitmap.GetPixel(sampleX + 16, sampleY) == accent && bitmap.GetPixel(sampleX, sampleY) != accent,
            "The badge follows the owner's paint translation without changing layout.");
        Console.WriteLine("Badge layout, layering, opacity, clipping, transform and pointer behavior passed.");

        RenderScene Build(string? badge, double opacity = 1, bool clip = false, double translation = 0)
        {
            var scene = new RenderScene();
            var panel = FluentElement.Panel("badged").Size(100, 36).Badge(badge).Opacity(opacity).Translate(translation, 0)
                .Child(FluentElement.Panel("cover").Size(100, 36).Background("#FF0000"));
            if (clip)
                FluentElement.Panel("clip-box").Margin(24).Size(128, 64).Child(panel).Apply(scene);
            else
                panel.Margin(24).Apply(scene);
            FluentElement.Button("badge-neighbor").Size(100, 30).Apply(scene);
            scene.Arrange(bitmap.Width, bitmap.Height, renderer);
            return scene;
        }
    }

    private static void CheckTooltip(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(360, 170);
        using var canvas = new SKCanvas(bitmap);
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        int clicks = 0;
        FluentElement.Panel("root").Overlay().Child(
            FluentElement.Panel("scroller").Size(280, 150).VStack(0).Scroll(ScrollAxis.Vertical).Child(
                FluentElement.Panel("clip").Size(80, 32).Child(FluentElement.Button("anchor").Size(80, 32)
                    .Tooltip("Ayuda visible fuera del contenedor")),
                FluentElement.Button("under-tooltip").Height(40).Background("#FF0000").OnClick(() => clicks++),
                FluentElement.Panel("overflow").Height(240)),
            FluentElement.Panel("passive-anchor").Size(48, 24).Margin(290, 0, 0, 0).Tooltip("Solo ayuda")).Apply(scene);
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        var anchor = FindBox(scene, "anchor").Node;

        scene.MovePointer(20, 10);
        clock.Advance(400);
        scene.MovePointer(22, 12);
        clock.Advance(99);
        Require(scene.TooltipDelayRemaining == TimeSpan.FromMilliseconds(1) && !scene.AdvanceTooltip(),
            "Pointer movement within the same anchor keeps the original 500 ms tooltip deadline.");
        clock.Advance(1);
        Require(scene.AdvanceTooltip() && scene.IsTooltipOpen && scene.Focused is null && !scene.IsPopupOpen,
            "A tooltip opens at its deadline without taking focus or becoming modal.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        var tooltip = FindBox(scene, "tooltip").Bounds;
        RequireNear(tooltip.Y, 38, "The tooltip opens a short distance below its anchor");
        renderer.Draw(canvas, scene);
        var surface = scene.Palette[ThemeColor.SurfaceRaised];
        Require(bitmap.GetPixel(100, 43) == new SKColor(surface.Red, surface.Green, surface.Blue),
            "Tooltip paint escapes the anchor clip and covers the next row.");
        Require(scene.PressPointer(100, 43) && !scene.IsTooltipOpen, "A press on the tooltip dismisses it and reaches the button below.");
        scene.ReleasePointer(100, 43)?.Invoke();
        Require(clicks == 1, "The tooltip does not intercept clicks.");

        scene.MovePointer(295, 9, supportsTooltips: false);
        Require(scene.TooltipDelayRemaining is null, "Contact-only pointers do not schedule hover help.");
        scene.MovePointer(295, 9);
        clock.Advance(250);
        scene.LeavePointer();
        clock.Advance(250);
        Require(!scene.AdvanceTooltip() && scene.TooltipDelayRemaining is null, "Leaving a passive anchor cancels its pending tooltip.");
        scene.MovePointer(295, 9);
        clock.Advance(500);
        Require(scene.AdvanceTooltip(), "A noninteractive element can provide hover help.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        Require(FindBox(scene, "tooltip").Bounds.Right <= bitmap.Width, "Help near the right edge is kept inside the viewport.");

        scene.LeavePointer();
        Require(scene.FocusNode(anchor), "The anchor can receive keyboard focus.");
        scene.RequestFocusedTooltip();
        clock.Advance(500);
        Require(scene.AdvanceTooltip() && scene.Focused == anchor, "Contextual help also opens from keyboard focus.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        Require(scene.ScrollBy(100, 43, 30) && !scene.IsTooltipOpen,
            "Scrolling through an open tooltip moves the underlying viewport and dismisses the help.");
        scene.ArrangeBackground(bitmap.Width, bitmap.Height, renderer);
        Require(!scene.Boxes.ToArray().Any(box => box.Node.Id == "tooltip"), "Dismissed help is removed from the top layer.");
        Console.WriteLine("Tooltip delay, focus, render placement, passive input and dismissal passed.");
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
            FluentElement.Panel("frame").Margin(24).Size(132, 76).HStack(gap: 16)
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
        RequireNear(FindBox(emptyTrack, "filled-track").Bounds.Width, 242, "An explicit fixed track survives without a child");

        var opacity = new RenderScene();
        FluentElement.Panel("fade").Overlay().Size(50, 50).Background("#FFFFFF").Opacity(.5)
            .Child(FluentElement.Panel("opaque-child").Size(25, 25).Background("#FFFFFF")).Apply(opacity);
        opacity.Arrange(110, 110, renderer);
        using var bitmap = new SKBitmap(110, 110);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        renderer.Draw(canvas, opacity);
        byte overlap = bitmap.GetPixel(6, 6).Red;
        byte parentOnly = bitmap.GetPixel(38, 38).Red;
        Require(overlap is >= 126 and <= 129 && parentOnly == overlap, "Opacity composites overlapping children once as a group");

        var carousel = new RenderScene();
        FluentElement.Panel("readable-strip").CenteredStrip(() => 0, offset: null, itemWidthRatio: .5,
            gap: 8, minimumItemWidth: 180).Child(FluentElement.Panel("view").Height(32)).Apply(carousel);
        carousel.Arrange(280, 120, renderer);
        RequireNear(FindBox(carousel, "view").Bounds.Width, 180, "The selected card keeps its minimum width in a compact strip");
        carousel.Arrange(180, 120, renderer);
        RequireNear(FindBox(carousel, "view").Bounds.Width, 180, "The selected card fits when the strip is narrower than its minimum");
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
