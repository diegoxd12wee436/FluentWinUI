using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckVirtualLists()
    {
        CheckCoveredScrollbar();
        CheckVirtualListWindow();
        CheckVirtualListClipping();
        CheckVirtualListSubtreeAboveViewport();
        CheckVirtualListEdges();
        Console.WriteLine("Virtual lists retain only a viewport window; hit, raster clipping, and scroll limits passed.");
    }

    private static void CheckCoveredScrollbar()
    {
        var scene = new RenderScene();
        var overlay = FluentElement.Panel("overlay").Overlay().Size(180, 100);
        FluentElement.VirtualList("underlay", 100, 25, _ => FluentElement.Panel("row"))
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
                .OnClick(() => { })).Size(130, 100).Apply(scene);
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
        }).Size(170, 150).Apply(scene);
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
}
