using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckScrollContent()
    {
        using var renderer = new SkiaRenderer();
        var position = new ScrollPosition();
        int createdRows = 0;
        var scene = BuildPage();
        scene.Arrange(380, 280, renderer);
        var outer = scene.ScrollViewports[0];
        var inner = scene.ScrollViewports[1];
        var header = FindBox(scene, "scroll-header");
        var footer = FindBox(scene, "scroll-footer");
        Require(outer.Node.Id == "scroll-page" && outer.MaximumOffset == 182 && outer.Bounds.Height == 150 &&
            inner.Node.Id == "scroll-list" && inner.MaximumOffset > 0 && createdRows < 10,
            "An ordinary viewport measures its content without materializing every nested row.");
        Require(!scene.IsFocusable(footer), "Offscreen buttons do not receive focus.");

        float x = inner.Bounds.X + 10;
        float y = inner.Bounds.Y + 10;
        Require(scene.ScrollBy(x, y, 48), "The nested list receives the wheel first.");
        scene.Arrange(380, 280, renderer);
        Require(position.Offset == 0 && scene.ScrollViewports[1].Offset == 48, "The list scrolls independently.");
        Require(scene.ScrollTo(inner.Node, double.PositiveInfinity), "The nested viewport can scroll to its end.");
        scene.Arrange(380, 280, renderer);
        Require(scene.ScrollBy(x, y, 40) && position.Offset == 40, "The wheel chains to the outer viewport at the nested limit.");
        scene.Arrange(380, 280, renderer);
        Require(ReferenceEquals(header.Node, FindBox(scene, "scroll-header").Node) &&
            FindBox(scene, "scroll-header").Bounds.Y == header.Bounds.Y - 40,
            "Scrolling moves retained ordinary nodes and preserves their identity.");
        Require(!scene.PressPointer(x, outer.Bounds.Y - 1), "Overflow content cannot capture a pointer outside the viewport.");

        Require(scene.FocusNode(outer.Node) && scene.ScrollFocusedPage(true), "The general viewport supports PageDown.");
        scene.Arrange(380, 280, renderer);
        Require(position.Offset == outer.MaximumOffset && scene.Focused == outer.Node &&
            scene.IsFocusable(FindBox(scene, "scroll-footer")), "PageDown clamps at the end and keeps the viewport focused.");
        Require(scene.ScrollFocusedPage(false), "The same viewport supports PageUp.");
        scene.Arrange(380, 280, renderer);
        Require(position.Offset == 32, "PageUp scrolls by the height of the viewport.");
        Require(scene.ScrollFocusedPage(false), "The next PageUp reaches the beginning.");
        scene.Arrange(380, 280, renderer);
        Require(position.Offset == 0, "PageUp clamps at the beginning.");

        Require(scene.ScrollFrom(outer.Node, 63, out var gestureTarget) && gestureTarget == outer.Node,
            "A captured gesture can move the ordinary viewport.");
        scene.Arrange(380, 280, renderer);
        using var bitmap = new SKBitmap(380, 280);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        var current = scene.ScrollViewports[0];
        var thumb = current.ThumbBounds;
        Require(bitmap.GetPixel((int)(thumb.X + thumb.Width / 2), (int)(thumb.Y + thumb.Height / 2)).Alpha > 0 &&
            bitmap.GetPixel((int)thumb.X, (int)current.Bounds.Bottom + 2).Alpha == 0,
            "The scrollbar is painted above content, inside its viewport.");

        var rebuilt = BuildPage();
        rebuilt.Arrange(380, 280, renderer);
        Require(rebuilt.ScrollViewports[0].Offset == 63 && rebuilt.ScrollViewports[0].Node != outer.Node,
            "A shared ScrollPosition persists across independently composed trees.");

        var auto = new RenderScene();
        FluentElement.Panel("auto-scroll").Padding(5).Scroll(ScrollAxis.Vertical)
            .Child(FluentElement.Panel("long-content").Height(420)).Apply(auto);
        auto.Arrange(380, 160, renderer);
        var automatic = auto.ScrollViewports[0];
        Require(automatic.Bounds.Height == 150 && automatic.MaximumOffset == 270,
            "An automatic viewport uses the remaining height after padding.");
        auto.ScrollTo(automatic.Node, double.PositiveInfinity);
        auto.Arrange(380, 300, renderer);
        Require(auto.ScrollViewports[0] is { Offset: 130, MaximumOffset: 130 },
            "Increasing the viewport height clamps an old offset to the new end.");

        RenderScene BuildPage()
        {
            var result = new RenderScene();
            FluentElement.Panel("scroll-page").Size(260, 150).VStack(10).Scroll(ScrollAxis.Vertical, position)
                .Child(
                    FluentElement.Button("scroll-header").Height(60).Background("#112233"),
                    FluentElement.VirtualList("scroll-list", 1000, 24, i =>
                    {
                        createdRows++;
                        return FluentElement.Button($"nested-{i}").Height(24);
                    }).Height(80),
                    FluentElement.Button("scroll-footer").Height(172).Background("#223311"))
                .Apply(result);
            return result;
        }
        // The actual touch route receives screen coordinates, not wheel deltas.
        var rail = new ScrollPosition();
        var page = new ScrollPosition();
        var crossed = new RenderScene();
        FluentElement.Panel("page").VStack(0).Size(200,200).Scroll(page).Child(
            FluentElement.Panel("rail").HStack(0).Size(150,70).Scroll(ScrollAxis.Horizontal,rail)
                .Child(FluentElement.Panel("cover").Size(450,60)),
            FluentElement.Panel("below").Height(450)).Apply(crossed);
        crossed.Arrange(200,200,renderer);
        var railOwner = crossed.ScrollViewports[1].Node;
        Require(crossed.ScrollDragFrom(railOwner,95,45,50,44,out var dragged) && dragged == railOwner &&
            rail.Offset == 45 && page.Offset == 0,"Horizontal touch uses X, even inside a vertical page.");
        crossed.Arrange(200,200,renderer);
        Require(crossed.ScrollDragFrom(railOwner,50,44,49,18,out dragged) && dragged == crossed.ScrollViewports[0].Node &&
            rail.Offset == 45 && page.Offset == 26,"A mostly vertical drag routes to the outer page.");
        crossed.Arrange(200,200,renderer);
        Require(crossed.ScrollDragFrom(railOwner,74,34,70,10,out dragged,ScrollAxis.Horizontal) &&
            dragged == railOwner && rail.Offset == 49 && page.Offset == 26,
            "A gesture already locked to X ignores perpendicular jitter.");
        Console.WriteLine("Ordinary scroll, nested virtualization, keyboard paging, crossed-axis touch and retained position passed.");
    }
}
