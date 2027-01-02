using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckVirtualLists()
    {
        CheckTemplateScroll();
        CheckCoveredScrollbar();
        CheckVirtualListWindow();
        CheckVirtualListClipping();
        CheckVirtualListSubtreeAboveViewport();
        CheckVirtualListEdges();
        CheckVirtualRowMargins();
        CheckVirtualRowRecompositionMetadata(tooltip: true, cursor: false);
        CheckVirtualRowRecompositionMetadata(tooltip: false, cursor: true);
        CheckVirtualRowRecompositionMetadata(tooltip: true, cursor: true);
        CheckVirtualRowMeasureReuse();
        Console.WriteLine("Virtual lists retain only a viewport window; hit, raster clipping, and scroll limits passed.");
    }

    private static void CheckVirtualRowMargins()
    {
        // Height is the painted content box; margins are outside it. Every row still
        // advances by the list stride, whether it is fully visible, clipped or recycled.
        for (int seed = 0; seed < 160; seed++)
        {
            var r = new Random(seed);
            int stride = seed == 0 ? 48 : r.Next(12, 91);
            int top = seed == 0 ? 5 : r.Next(0, 18);
            int bottom = seed == 0 ? 5 : r.Next(0, 18);
            int requested = seed == 0 ? 20 : r.Next(1, 120);
            int minimum = seed % 4 == 1 ? r.Next(1, 24) : 0;
            int? maximum = seed % 4 == 2 ? r.Next(24, 61) : null;
            float expected = Math.Min(Math.Max(0, stride - top - bottom),
                Math.Clamp(requested, minimum, maximum ?? int.MaxValue));
            int width = r.Next(120, 800);
            int height = r.Next(1, 5 * stride);
            var scene = new RenderScene();
            FluentElement.VirtualList("rows", 100_000, stride, i =>
            {
                var row = FluentElement.Panel($"row-{i}").Height(requested).Margin(0, top, 0, bottom);
                if (minimum != 0) row.MinHeight(minimum);
                if (maximum.HasValue) row.MaxHeight(maximum.Value);
                return row;
            }).Apply(scene);
            scene.Arrange(width, height);
            var owner = scene.ScrollViewports[0].Node;
            foreach (double offset in new[] { 0d, r.Next(1, 99_000) * (double)stride + .5, double.PositiveInfinity, 0d })
            {
                scene.ScrollTo(owner, offset);
                scene.Arrange(width, height);
                var viewport = scene.ScrollViewports[0];
                int first = (int)Math.Floor(viewport.Offset / stride);
                var bounds = FindBox(scene, $"row-{first}").Bounds;
                RequireNear(bounds.Height, expected, $"Virtual row seed {seed}: one margin subtraction");
                RequireNear(bounds.Y, (float)(first * (double)stride - viewport.Offset + top),
                    $"Virtual row seed {seed}: scroll keeps its logical slot");
                Require(scene.Boxes.Length <= 5 + (int)Math.Ceiling(height / (double)stride),
                    $"Virtual row seed {seed}: realization stays viewport-sized");
            }
        }
        // The recovered strip is real painted and clickable content, not just a larger box.
        using var renderer = new SkiaRenderer();
        var targets = new RenderScene();
        int clicked = -1;
        FluentElement.VirtualList("targets", 10, 48, i => FluentElement.Design($"target-{i}")
            .Height(20).Margin(0, 5).Background("#EE2244").OnClick(() => clicked = i)).Apply(targets);
        targets.Arrange(160, 96, renderer);
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            using var pixels = new SKBitmap((int)(160 * scale), (int)(96 * scale));
            using var canvas = new SKCanvas(pixels);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(scale);
            renderer.Draw(canvas, targets);
            var inside = pixels.GetPixel((int)(50 * scale), (int)(22 * scale));
            var margin = pixels.GetPixel((int)(50 * scale), (int)(28 * scale));
            Require(inside.Red > 200 && inside.Alpha == 255 && margin.Alpha == 0,
                $"Recovered row pixels, transparent outer margin at {scale}x");
        }
        Require(targets.PressPointer(50, 22), "Recovered painted strip is interactive.");
        targets.ReleasePointer(50, 22)?.Invoke();
        Require(clicked == 0, "The first row receives the click in its recovered strip.");
        clicked = -1;
        targets.PressPointer(50, 28); // the scroll viewport itself may legally capture this press
        targets.ReleasePointer(50, 28)?.Invoke();
        Require(clicked == -1, "Outer row margin does not activate its row.");
        Console.WriteLine("Virtual fixed-row margins: 160 seeds / 640 initial, fractional, last and recycled placements passed.");
    }

    private sealed class RowMeasurer(SkiaRenderer renderer) : ITextMeasurer
    {
        public long? MeasurementVersion => 0;
        public int Calls;
        public TextMeasurement MeasureText(string text, TextStyle style)
        {
            Calls++;
            return renderer.MeasureText(text, style);
        }
    }

    private static void CheckTemplateScroll()
    {
        using var renderer = new SkiaRenderer();
        using var reference = new SkiaRenderer();
        var counter = new RowMeasurer(renderer);
        using var actual = SKSurface.Create(new SKImageInfo(720, 540));
        using var expected = SKSurface.Create(new SKImageInfo(720, 540));
        var fast = new RenderScene();
        var full = new RenderScene();
        int clicked = -1;
        static string Label(int index) => $"Item {index:D6}";
        static FluentElement Row(string id, int parity) => FluentElement.Button(id)
            .Background(parity % 2 == 0 ? "#FFFFFF" : "#F2F2F2").TextColor("#202020")
            .Font("Segoe UI", 15).TextAlign(TextAlignment.Left);
        var even = Row("row", 0);
        FluentElement.VirtualTextList("list", 100_000, 38, Label, even, Row("row", 1),
            i => clicked = i, cachePixels: true).Height(212).Apply(fast);
        even.Background("#FF0000");
        FluentElement.VirtualList("list", 100_000, 38, i => Row($"row-{i}", i).Text(Label(i)))
            .Height(212).Apply(full);
        fast.Arrange(360, 270, counter);
        full.Arrange(360, 270, reference);
        var owner = fast.ScrollViewports[0].Node;
        Require(fast.FocusNode(owner) && full.FocusNode(full.ScrollViewports[0].Node),
            "Compare a focused list with its outline under the rows.");
        int reused = 0;
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            foreach (double offset in new[] { 0d, 38, 76, 114, 76, 38.5, 38000, 0 })
            {
                fast.ScrollTo(owner, offset);
                full.ScrollTo(full.ScrollViewports[0].Node, offset);
                counter.Calls = 0;
                fast.Arrange(360, 270, counter);
                full.Arrange(360, 270, reference);
                if (offset == 38)
                    Require(counter.Calls == 1, "Only the incoming label is measured.");
                if (offset == 76 && scale == 1.25f)
                    Require(fast.Focused == owner, "The viewport retains keyboard focus during scroll.");
                Require(fast.Boxes.Length == full.Boxes.Length, "Template and factory windows match.");
                for (int i = 1; i < fast.Boxes.Length; i++)
                {
                    var a = fast.Boxes[i];
                    var b = full.Boxes[i];
                    Require(a.Bounds == b.Bounds && a.ClipBounds == b.ClipBounds &&
                        a.ContentBounds == b.ContentBounds && a.LastDescendantIndex == b.LastDescendantIndex &&
                        a.Node.Text == b.Node.Text && a.Node.Id == b.Node.Id, "Retained row layout matches the factory.");
                }
                Draw(actual, renderer, fast, scale);
                Draw(expected, reference, full, scale);
                reused += renderer.ReusedRows;
                if (offset == 114 && scale == 1.25f)
                    Require(renderer.ReusedRows > 0, "Reuse a matching device pixel phase under the focus outline.");
                using var p = actual.PeekPixels();
                using var q = expected.PeekPixels();
                Require(p.GetPixelSpan().SequenceEqual(q.GetPixelSpan()),
                    $"Retained rows match full pixels at {scale}x and {offset} DIPs.");
            }
        }
        Require(reused > 0, "Raster reuses visible row pixels.");
        var first = fast.Boxes[1].Node;
        Require(fast.FocusNode(first), "Template rows accept keyboard focus.");
        fast.ScrollTo(owner, 38000);
        fast.Arrange(360, 270, counter);
        Require(fast.Focused is null, "Evicted row drops focus.");
        fast.Activate(FindBox(fast, "row-1000").Node);
        Require(clicked == 1000, "The bound action receives the correct index after a jump.");
        counter.Calls = 0;
        fast.Arrange(330, 270, counter);
        Require(counter.Calls == fast.Boxes.Length - 1, "Width changes invalidate all retained row measures.");
        Console.WriteLine($"Template scroll: 1 new measure per single step, {reused} raster row hits across DPI tests.");

        static void Draw(SKSurface surface, SkiaRenderer target, RenderScene scene, float scale)
        {
            surface.Canvas.ResetMatrix();
            surface.Canvas.Scale(scale);
            surface.Canvas.Clear(SKColors.Transparent);
            target.Draw(surface.Canvas, scene);
        }
    }

    private static void CheckCoveredScrollbar()
    {
        var scene = new RenderScene();
        var overlay = FluentElement.Panel("overlay").Overlay().Size(180, 100);
        FluentElement.VirtualList("underlay", 100, 25, i => FluentElement.Panel($"row-{i}"))
            .Height(100).Apply(overlay);
        FluentElement.Panel("cover").Size(180, 100).Background("#FF0000").Apply(overlay);
        overlay.Apply(scene);
        scene.Arrange(250, 170);
        var thumb = scene.ScrollViewports[0].ThumbBounds;
        int x = (int)(thumb.X + thumb.Width / 2);
        int y = (int)(thumb.Y + thumb.Height / 2);
        Require(!scene.ScrollBy(x, y, 25), "An opaque overlay intercepts wheel input over a covered scrollbar.");
        using var bitmap = new SKBitmap(250, 170);
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new SkiaRenderer();
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(x, y) == SKColors.Red, "A later overlay paints over the scrollbar.");
    }

    private static void CheckVirtualListWindow()
    {
        const int itemCount = 1_000_000;
        const float rowHeight = 40;
        const float viewportHeight = 120;
        int created = 0;
        int activated = -1;
        var clock = new TestClock();
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene(clock);
        FluentElement.VirtualList("million", itemCount, rowHeight, index =>
        {
            created++;
            return FluentElement.Button(VirtualRowId(index)).Text($"Record number {index:N0}")
                .FontSize(11 + index % 100)
                .Animate(AnimationCurve.Linear, 100)
                .OnClick(() => activated = index);
        }).Size(240, viewportHeight).Apply(scene);
        Require(created == 0, "Mounting a virtual list does not enumerate its source.");

        scene.Arrange(320, 220, renderer);
        Require(scene.ScrollViewports.Length == 1, "A visible list exposes one scroll viewport.");
        var viewport = scene.ScrollViewports[0];
        Require(created is >= 3 and <= 5 && scene.Boxes.Length <= 6,
            "Only the visible rows and a small overscan are initially created.");
        RequireNear(viewport.Bounds.Height, viewportHeight, "The configured viewport height is retained");
        Require(viewport.Offset == 0 && viewport.MaximumOffset == itemCount * (double)rowHeight - viewportHeight,
            "The scroll range uses the logical item count instead of the number of realized rows.");
        var retained = FindBox(scene, VirtualRowId(1)).Node;
        int firstCount = created;
        scene.Arrange(320, 220, renderer);
        Require(created == firstCount && ReferenceEquals(retained, FindBox(scene, VirtualRowId(1)).Node),
            "Unchanged layout does not recreate realized rows.");

        float x = viewport.Bounds.X + 8;
        float y = viewport.Bounds.Y + 10;
        Require(!scene.ScrollBy(x, viewport.Bounds.Y - 1, rowHeight), "Wheel input above the viewport does not scroll the list.");
        Require(!scene.ScrollBy(x, y, 0), "Zero scroll leaves the scene unchanged.");
        Require(scene.ScrollBy(x, y, rowHeight), "A one-row wheel delta moves a visible list.");
        scene.Arrange(320, 220, renderer);
        Require(scene.ScrollViewports[0].Offset == rowHeight && created <= firstCount + 2 &&
            ReferenceEquals(retained, FindBox(scene, VirtualRowId(1)).Node),
            "A one-row move only realizes newly needed rows and retains the overlapping row identity.");
        RequireNear(FindBox(scene, VirtualRowId(1)).Bounds.Y, viewport.Bounds.Y, "The next row starts at the top");
        Require(scene.PressPointer(x, y) && scene.Pressed == retained, "Pointer capture follows the row at the scrolled position.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(activated == 1, "The row at the current scroll offset receives activation.");

        scene.PressPointer(x, y);
        clock.Advance(40);
        scene.AdvanceAnimations();
        Require(scene.HasActiveAnimations, "A realized row can own a transition.");
        int beforeJump = created;
        Require(scene.ScrollBy(x, y, 1e30), "A large jump clamps to the end.");
        scene.Arrange(320, 220, renderer);
        Require(scene.ScrollViewports[0].Offset == viewport.MaximumOffset && created - beforeJump <= 5,
            "Jumping to the last window does not walk the intervening rows.");
        var last = FindBox(scene, VirtualRowId(itemCount - 1));
        RequireNear(last.Bounds.Bottom, viewport.Bounds.Bottom, "The last row lines up with the viewport at the clamp");
        var oldState = scene.GetVisualState(retained);
        Require(scene.Pressed is null && oldState.Hover == 0 && oldState.Press == 0,
            "Evicting a row clears capture and releases its stale animated state.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(activated == 1, "Releasing an evicted press cannot activate its replacement.");
        Require(!scene.ScrollBy(x, y, 10), "Scrolling farther at the bottom does not invalidate.");
        Require(scene.ScrollTo(viewport.Node, viewport.MaximumOffset - .5), "Absolute scrolling can move a fractional DIP near the end.");
        scene.Arrange(320, 220, renderer);
        RequireNear(FindBox(scene, VirtualRowId(itemCount - 1)).Bounds.Bottom - viewport.Bounds.Bottom, .5f,
            "Large offsets preserve subpixel placement");

        using var bitmap = new SKBitmap(320, 220);
        using var canvas = new SKCanvas(bitmap);
        // Stress unique labels while retaining only one small window of layout boxes.
        int beforeStress = created;
        for (int i = 0; i < 640; i++)
        {
            Require(scene.ScrollBy(x, y, i == 0 ? -1e30 : rowHeight), "Each stress step changes the viewport.");
            scene.Arrange(320, 220, renderer);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            Require(scene.Boxes.Length <= 6, "Realized layout box count stays viewport-sized as labels change.");
            Require(renderer.CachedTextRunCount <= 512 && renderer.CachedFontCount <= 64,
                "Variable labels and font sizes cannot grow renderer caches beyond their limits.");
        }
        Require(created - beforeStress <= 650, "Continuous scrolling creates newly visible rows once.");

        Require(scene.ScrollBy(x, y, -1e30), "A large negative delta returns to the top.");
        scene.Arrange(320, 220, renderer);
        Require(scene.ScrollViewports[0].Offset == 0 && !scene.ScrollBy(x, y, -1),
            "Scrolling farther at the top does not invalidate.");
        long warmBytes = MeasureWarmAllocations(renderer, canvas, scene);
        Require(warmBytes <= 1024, "An unchanged virtual viewport exceeded the warm managed allocation budget.");
        Console.WriteLine($"Virtual list warm draw: {warmBytes} managed bytes / 256 draws (best of three).");
    }

    private static void CheckVirtualListClipping()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(220, 160);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        FluentElement.VirtualList("stripe-list", 50, 42, index =>
            FluentElement.Design(VirtualRowId(index))
                .Background(index % 2 == 0 ? "#F02020" : "#20E020")
                .OnClick(() => { })).Margin(24).Size(130, 100).Apply(scene);
        scene.Arrange(220, 160, renderer);
        var bounds = scene.ScrollViewports[0].Bounds;
        int x = (int)bounds.X + 6;
        int y = (int)bounds.Y;
        Require(scene.ScrollBy(x, y + 2, 17), "A fractional-row scroll changes the viewport.");
        scene.Arrange(220, 160, renderer);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);

        Require(bitmap.GetPixel(x, y - 1).Alpha == 0 && bitmap.GetPixel(x, (int)bounds.Bottom + 1).Alpha == 0,
            "Overscan pixels remain clipped at both ends of the list.");
        Require(bitmap.GetPixel(x, y + 2).Red > 200 && bitmap.GetPixel(x, y + 28).Green > 200,
            "A partially visible row and its successor are drawn at the correct offsets.");
        Require(!scene.PressPointer(x, y - 1) && !scene.PressPointer(x, bounds.Bottom + 1),
            "Overscan rows cannot be clicked outside the viewport.");
        Require(scene.PressPointer(x, y + 2), "The visible fragment of a partially clipped row can be clicked.");
    }

    private static void CheckVirtualListEdges()
    {
        var scene = new RenderScene();
        int factoryCalls = 0;
        FluentElement.VirtualList("empty", 0, 42, _ =>
        {
            factoryCalls++;
            return FluentElement.Design("unexpected");
        }).Height(95).Apply(scene);
        FluentElement.VirtualList("short", 1, 42, index =>
            FluentElement.Design(VirtualRowId(index)).Background("#F02020")).Height(95).Apply(scene);
        scene.Arrange(220, 300);
        Require(factoryCalls == 0, "Empty lists do not call their factory.");
        var shortList = FindBox(scene, "short").Bounds;
        Require(!scene.ScrollBy(shortList.X + 2, shortList.Y + 2, 40),
            "Content shorter than its viewport does not scroll.");

        int highIndex = 0;
        var huge = new RenderScene();
        FluentElement.VirtualList("int-limit", int.MaxValue, 43, index =>
        {
            highIndex = Math.Max(highIndex, index);
            return FluentElement.Panel(VirtualRowId(index));
        }).Height(129).Apply(huge);
        huge.Arrange(220, 230);
        var viewport = huge.ScrollViewports[0];
        Require(huge.ScrollTo(viewport.Node, double.PositiveInfinity), "Absolute scroll to infinity clamps to the end.");
        huge.Arrange(220, 230);
        Require(highIndex == int.MaxValue - 1 && huge.Boxes.Length <= 6,
            "The full integer item range is safe and stays viewport-sized.");
        RequireNear(FindBox(huge, VirtualRowId(highIndex)).Bounds.Bottom, viewport.Bounds.Bottom,
            "Large extents keep the last row aligned");
    }

    private static void CheckVirtualListSubtreeAboveViewport()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(240, 220);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        FluentElement.VirtualList("padded-rows", 50, 100, index =>
        {
            var row = FluentElement.Panel(VirtualRowId(index)).Padding(6, 12);
            FluentElement.Panel($"marker-{index}").Size(48, 78).Background("#F02020").Apply(row);
            return row;
        }).Margin(24).Size(170, 150).Apply(scene);
        scene.Arrange(240, 220, renderer);
        var viewport = scene.ScrollViewports[0].Bounds;
        Require(scene.ScrollBy(viewport.X + 10, viewport.Y + 2, 70), "A tall row can be scrolled above Y zero.");
        scene.Arrange(240, 220, renderer);
        var marker = FindBox(scene, "marker-0").Bounds;
        RequireNear(marker.Y, viewport.Y - 70 + 12, "Child padding follows the negative row origin");
        renderer.Draw(canvas, scene);
        int x = (int)marker.X + 4;
        int y = (int)viewport.Y;
        Require(bitmap.GetPixel(x, y - 2).Alpha == 0 &&
            bitmap.GetPixel(x, y + 4).Red > 200 &&
            bitmap.GetPixel(x, (int)marker.Bottom + 3).Alpha == 0,
            "The partially visible nested marker is translated and clipped together with its row.");
    }

    private static string VirtualRowId(int index) => $"virtual-row-{index}";

    private static void CheckVirtualRowRecompositionMetadata(bool tooltip, bool cursor)
    {
        static void Build(RenderScene scene, bool tooltip, bool cursor)
        {
            var row = UI.Text("", "row");
            if (tooltip) row.Tooltip("Contextual help");
            if (cursor) row.Cursor(CursorKind.Crosshair);
            scene.Mount(FluentElement.VirtualTextList("list", 1, 40, static _ => "same label", row));
        }

        var clock = new TestClock();
        var warmed = new RenderScene(clock);
        Build(warmed, false, false);
        warmed.Arrange(200, 60);
        warmed.Arrange(200, 60); // exercise the retained, plain row layout
        var replacement = new RenderScene();
        Build(replacement, tooltip, cursor);
        warmed.ReplaceComposition(replacement);

        var coldClock = new TestClock();
        var cold = new RenderScene(coldClock);
        Build(cold, tooltip, cursor);
        var mismatches = new List<int>();
        foreach (int width in new[] { 200, 201, 200 })
        {
            cold.Arrange(width, 60);
            warmed.Arrange(width, 60);
            Require(FindBox(warmed, "row-0").Bounds == FindBox(cold, "row-0").Bounds,
                "Metadata-only recomposition must preserve row geometry.");
            cold.MovePointer(20, 20);
            warmed.MovePointer(20, 20);
            Require(cold.PointerCursor == (cursor ? CursorKind.Crosshair : null) &&
                cold.TooltipDelayRemaining.HasValue == tooltip, "Cold row pointer metadata fixture.");
            bool matches = warmed.PointerCursor == cold.PointerCursor &&
                warmed.TooltipDelayRemaining.HasValue == cold.TooltipDelayRemaining.HasValue;
            clock.Advance(500); coldClock.Advance(500);
            Require(cold.AdvanceTooltip() == tooltip, "Cold virtual-row tooltip opens at its deadline.");
            if (warmed.AdvanceTooltip() != tooltip || !matches) mismatches.Add(width);
            cold.LeavePointer(); warmed.LeavePointer();
        }
        Require(mismatches.Count == 0,
            $"Warm recomposition pointer metadata differs from cold at [{string.Join(", ", mismatches)}] DIP (tooltip={tooltip}, cursor={cursor}).");
    }

    private static void CheckVirtualRowMeasureReuse()
    {
        var scene = new RenderScene();
        var measurer = new StableRowMeasurer();
        static FluentElement Build() => FluentElement.VirtualTextList("list", 1, 40,
            static _ => "same label", UI.Text("", "row"));
        scene.Mount(Build());
        scene.Arrange(200, 60, measurer);
        Require(measurer.Calls > 0, "Plain row is initially measured.");
        var replacement = new RenderScene(); replacement.Mount(Build());
        scene.ReplaceComposition(replacement);
        measurer.Calls = 0;
        scene.Arrange(200, 60, measurer);
        Require(measurer.Calls == 0, "Compatible plain-row recomposition retains its measurement.");
        scene.Arrange(201, 60, measurer);
        Require(measurer.Calls > 0, "A width change still remeasures a retained plain row.");
        Console.WriteLine("Virtual-row recomposition: cold/warm pointer metadata and valid measurement reuse passed.");
    }

    private sealed class StableRowMeasurer : ITextMeasurer
    {
        public int Calls;
        public long? MeasurementVersion => 0;
        public TextMeasurement MeasureText(string text, TextStyle style)
        {
            Calls++;
            return new(60, 16);
        }
    }
}
