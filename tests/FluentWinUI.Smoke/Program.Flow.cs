using FluentWinUI.Core;
using FluentWinUI.Skia;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckFlow(SkiaRenderer renderer)
    {
        CheckStackGrowth(renderer);
        var scene = new RenderScene();
        FluentElement.Panel("flow").Margin(24).Flow(10).Padding(10).Child(
            FluentElement.Button("fixed").Size(52, 30).Margin(5, 2, 3, 4).FlowGrow(),
            FluentElement.Design("one").MinWidth(40).MaxWidth(70).Height(20).Margin(2, 1, 3, 2)
                .VAlign(Align.End).FlowGrow(),
            FluentElement.Design("collapsed").Size(300, 30).Visibility(ElementVisibility.Collapsed),
            FluentElement.Design("two").MinWidth(45).Height(45).MaxHeight(25).Grow(2),
            FluentElement.Design("hidden").Size(20, 15).Visibility(ElementVisibility.Hidden),
            FluentElement.Button("oversize").Size(400, 24),
            FluentElement.Button("last").Size(30, 21)).Apply(scene);

        scene.Arrange(318, 280, renderer);
        var first = FindBox(scene, "fixed");
        var one = FindBox(scene, "one");
        var two = FindBox(scene, "two");
        var hidden = FindBox(scene, "hidden");
        var oversize = FindBox(scene, "oversize");
        Require(first.Bounds == new UiRect(39, 36, 52, 30) && one.Bounds.Y == 48 && two.Bounds.Height == 25,
            "Flow respects padding, margins, fixed sizes, vertical alignment and maximum height.");
        RequireNear(one.Bounds.Width, 40 + 50f / 3, "The 1-weight share adds to the preferred width.");
        RequireNear(two.Bounds.Width, 45 + 100f / 3, "The 2-weight share adds to the preferred width.");
        Require(one.Bounds.X == first.Bounds.Right + 3 + 10 + 2 &&
            Math.Abs(two.Bounds.X - (one.Bounds.Right + 3 + 10)) < .005f,
            "Horizontal gaps are measured between outer margins.");
        Require(!HasBox(scene, "collapsed") && hidden.IsHidden && hidden.Bounds.Right == 284 &&
            oversize.Bounds == new UiRect(34, 80, 250, 24),
            "Collapsed children release their slot, hidden children keep it, and an oversized child wraps and fits.");
        Require(scene.FocusNode(first.Node), "The first flow button can receive focus.");

        scene.Arrange(378, 280, renderer);
        Require(FindBox(scene, "one").Bounds.Width == 70 && FindBox(scene, "two").Bounds.Width == 125,
            "A child that reaches its maximum returns the unused share to the other growable child.");

        scene.Arrange(213, 280, renderer);
        two = FindBox(scene, "two");
        Require(two.Bounds.X == 34 && two.Bounds.Y == 80 && FindBox(scene, "hidden").Bounds.Y == 80 &&
            FindBox(scene, "oversize").Bounds == new UiRect(34, 115, 145, 24),
            "A narrower viewport wraps children in order using the tallest occupied slot in each row.");
        Require(scene.Focused == first.Node && scene.MoveFocus(reverse: false) && scene.Focused == oversize.Node &&
            scene.MoveFocus(reverse: false) && scene.Focused == FindBox(scene, "last").Node,
            "Reflow preserves node identity, focus, and keyboard reading order.");

        var scroller = new RenderScene();
        FluentElement.Panel("scroll-flow").Margin(24).Height(30).Scroll(ScrollAxis.Vertical)
            .VStack().When(width => width >= 80, layout => layout.Flow(5)).Child(
                FluentElement.Design("scroll-first").Size(40, 20),
                FluentElement.Design("scroll-second").Size(40, 20).VisibleWhen(width => width >= 80)).Apply(scroller);
        scroller.Arrange(148, 100, renderer);
        Require(FindBox(scroller, "scroll-second").Bounds == new UiRect(69, 24, 40, 20) &&
            scroller.ScrollViewports[0].MaximumOffset == 0,
            "Scroll measurement and arrangement use the same responsive flow and parent content width.");
        scroller.Arrange(128, 100, renderer);
        Require(FindBox(scroller, "scroll-second").Bounds == new UiRect(24, 49, 40, 20) &&
            scroller.ScrollViewports[0].MaximumOffset == 15,
            "A line break contributes to the scroll extent.");

        MeasureFlowAllocation(renderer);
        Console.WriteLine("Flow wrapping, proportional growth, reading order and scroll extent passed.");
    }

    private static void CheckStackGrowth(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        FluentElement.Panel("row").Margin(24).HStack(5).Padding(5).Child(
            FluentElement.Panel("fixed").Size(30, 24).Grow(9),
            FluentElement.Panel("flow-only").MinWidth(20).Height(24).FlowGrow(9),
            FluentElement.Panel("small").Width(min: 30, max: 90).Margin(x: 5).Height(24).Grow(),
            FluentElement.TextBox("large", "Name").MinWidth(20).Grow(2).Placeholder("Ana"),
            FluentElement.Panel("absent").Grow(50).Visibility(ElementVisibility.Collapsed)).Apply(scene);
        scene.Arrange(348, 500, renderer);
        UiRect Bounds(string id) => FindBox(scene, id).Bounds;
        Require(Bounds("fixed").Width == 30 && Bounds("flow-only").Width == 20 && !HasBox(scene, "absent"),
            "Fixed widths, flow-only weights and collapsed nodes do not take a stack share.");
        Require(Bounds("small").Width == 85 && Bounds("large").Width == 130,
            "HStack splits the 165 DIPs left after margins, minimums, padding and gaps in a 1:2 ratio.");
        scene.Arrange(448, 500, renderer);
        Require(Bounds("small").Width == 90 && Bounds("large").Width == 225,
            "The second grower takes the remaining width after the first reaches its limit.");

        FluentElement.Panel("column").VStack(6).Height(245).Padding(10).Child(
            FluentElement.Panel("fixed-height").Height(30).Grow(9),
            FluentElement.Panel("content").Padding(5).Margin(y: 3).MaxHeight(60).Grow()
                .Child(FluentElement.Panel("inner").Height(20)),
            FluentElement.Spacer("space"),
            FluentElement.Panel("hidden").Grow(80).Visibility(ElementVisibility.Collapsed),
            FluentElement.Panel("bottom").MinHeight(12).Grow(2)).Apply(scene);
        FluentElement.Panel("natural").VStack(0).Child(
            FluentElement.Panel("natural-child").MinHeight(25).Grow()).Apply(scene);
        FluentElement.Panel("fallback").Width(160).HStack(0).Child(
            FluentElement.Panel("reset").Height(20).Grow(3).Grow(0),
            FluentElement.Panel("ordinary").Height(20)).Apply(scene);
        scene.Arrange(448, 600, renderer);
        Require(Bounds("fixed-height").Height == 30 && Bounds("content").Height == 60 &&
            Bounds("space").Height == 33 && Bounds("bottom").Height == 78 &&
            Bounds("bottom").Bottom == Bounds("column").Bottom - 10,
            "VStack reserves natural content, then redistributes capped growth between a spacer and a grower.");
        Require(Bounds("natural").Height == 25 && Bounds("natural-child").Height == 25,
            "An auto-height stack has no surplus to distribute.");
        Require(Bounds("reset").Width == 80 && Bounds("ordinary").Width == 80,
            "Clearing the only weight restores the ordinary equal-width stack.");
        Reject(() => FluentElement.Panel("bad").Grow(-1), "weight");
        Reject(() => FluentElement.Panel("bad").Grow(double.NaN), "weight");
    }

    private static void MeasureFlowAllocation(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        var flow = FluentElement.Panel("measured-flow").Flow(6);
        for (int i = 0; i < 96; i++)
        {
            var child = FluentElement.Design($"flow-{i}").MinWidth(56 + i % 3).Height(23).FlowGrow(1 + i % 3);
            if (i % 4 == 0)
                child.VisibleWhen(static width => width >= 440);
            child.Apply(flow);
        }
        flow.Apply(scene);
        for (int i = 0; i < 256; i++)
            scene.Arrange(420 + i % 97, 500, renderer);

        const int layouts = 256;
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < layouts; i++)
            scene.Arrange(500, 500, renderer);
        long stable = GC.GetAllocatedBytesForCurrentThread() - start;
        start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < layouts; i++)
            scene.Arrange(380 + i, 500, renderer);
        long resized = GC.GetAllocatedBytesForCurrentThread() - start;
        Require(stable <= 1024 && resized <= 1024, "Warm flow layout exceeded its managed allocation budget.");
        Console.WriteLine($"Flow allocations for {layouts} layouts of 96 children: stable {stable} bytes; resizing {resized} bytes.");
    }
}
