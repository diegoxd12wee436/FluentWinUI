using FluentWinUI.Core;
using FluentWinUI.Skia;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckLayoutConstraints(SkiaRenderer renderer)
    {
        CheckSizeOverloads(renderer);
        CheckSpacingOverloads(renderer);
        var centered = new RenderScene();
        FluentElement.Panel("frame").Width(min: 200, max: 640).HAlign(Align.Center)
            .Padding(10).Child(FluentElement.Button("action").Size(80, 36).HAlign(Align.End)).Apply(centered);
        CheckCentered(1200, 640);
        CheckCentered(400, 352);
        CheckCentered(180, 132);

        var sizes = new RenderScene();
        FluentElement.Panel("min").Size(12, 14).MinWidth(65).MinHeight(25).Apply(sizes);
        FluentElement.Panel("max").Width(160).MaxWidth(90).MaxHeight(50).Padding(5).Child(
            FluentElement.Button("tall").Size(160, 85)).Apply(sizes);
        sizes.Arrange(300, 240, renderer);
        var minimum = FindBox(sizes, "min").Bounds;
        var maximum = FindBox(sizes, "max").Bounds;
        Require(minimum.Width == 65 && minimum.Height == 25 && maximum.Width == 90 && maximum.Height == 50,
            "Minimums grow explicit dimensions and maximums cap both fixed and natural dimensions.");
        var tall = FindBox(sizes, "tall");
        Require(tall.ClipBounds is { } clip && clip.Bottom == maximum.Bottom - 5 &&
            !sizes.PressPointer(tall.Bounds.X + 8, maximum.Bottom + 6),
            "Children of an auto-height maximum are clipped and cannot capture input beyond the parent.");

        var rows = new RenderScene();
        FluentElement.Panel("grid").Grid("100, 100, 100, *", gap: 0).Child(
            FluentElement.Panel("tall-cell").Height(66),
            FluentElement.Button("end-cell").Size(30, 24).Margin(4, 2, 8, 6).HAlign(Align.Center).VAlign(Align.End),
            FluentElement.Panel("center-cell").Size(40, 20).HAlign(Align.End).VAlign(Align.Center),
            FluentElement.TextBox("stretch-cell", "Field").MaxHeight(40).VAlign(Align.Stretch),
            FluentElement.Panel("next").Height(20)).Apply(rows);
        rows.Arrange(468, 240, renderer);
        var grid = FindBox(rows, "grid").Bounds;
        var end = FindBox(rows, "end-cell").Bounds;
        var center = FindBox(rows, "center-cell").Bounds;
        var stretch = FindBox(rows, "stretch-cell");
        RequireNear(end.X, grid.X + 100 + 4 + 29, "Horizontal alignment distributes the remaining cell space after margins");
        RequireNear(end.Bottom, grid.Y + 60, "End alignment reserves the bottom margin");
        RequireNear(center.X, grid.X + 260, "The fixed-width child aligns with the end of its cell");
        RequireNear(center.Y, grid.Y + 23, "Center alignment uses the tallest sibling's cell height");
        Require(stretch.Bounds.Height == 40 && stretch.ContentBounds.Height == 40 && stretch.Bounds.Y == grid.Y,
            "Stretch honors the native editor's maximum and preserves its content bounds.");
        RequireNear(FindBox(rows, "next").Bounds.Y, grid.Y + 66, "Aligning children keeps the measured row height");

        var stacks = new RenderScene();
        FluentElement.Panel("row").Width(360).Height(94).HStack(10).Child(
            FluentElement.Panel("capped").MinWidth(50).MaxWidth(60).Height(20).VAlign(Align.End),
            FluentElement.Panel("flexible").MinHeight(28).VAlign(Align.Center),
            FluentElement.Panel("fixed").Size(40, 20)).Apply(stacks);
        FluentElement.Panel("column").Height(180).VStack(5).Child(
            FluentElement.Panel("top").Height(20),
            FluentElement.Spacer("first-spring").Height(min: 20, max: 30),
            FluentElement.Spacer("second-spring").MinHeight(10),
            FluentElement.Panel("bottom").Height(20)).Apply(stacks);
        FluentElement.Panel("overlay").Size(140, 100).Overlay().Child(
            FluentElement.Panel("overlay-child").Size(40, 30).Margin(6, 4).HAlign(Align.End).VAlign(Align.Center)).Apply(stacks);
        stacks.Arrange(440, 450, renderer);
        var row = FindBox(stacks, "row").Bounds;
        var capped = FindBox(stacks, "capped").Bounds;
        var flexible = FindBox(stacks, "flexible").Bounds;
        Require(capped.Width == 60 && flexible.Width == 240 && capped.Bottom == row.Bottom,
            "A capped HStack slot releases extra width and aligns to the bottom of its fixed-height stack.");
        RequireNear(flexible.Y, row.Y + 33, "An auto-height child keeps its minimum height while centering");
        Require(FindBox(stacks, "first-spring").Bounds.Height == 30 && FindBox(stacks, "second-spring").Bounds.Height == 95,
            "Capped vertical spacers reserve their minimum and leave extra space for other spacers.");
        var overlay = FindBox(stacks, "overlay").Bounds;
        var child = FindBox(stacks, "overlay-child").Bounds;
        Require(child.Right + 6 == overlay.Right && child.Y == overlay.Y + 35, "Overlay alignment uses the fixed content slot.");

        var autoTrack = new RenderScene();
        FluentElement.Panel("auto-grid").Grid("Auto, *", gap: 0).Child(
            FluentElement.Panel("auto-child").Width(175).MaxWidth(90).Height(20),
            FluentElement.Panel("star-child").Height(20)).Apply(autoTrack);
        autoTrack.Arrange(350, 110, renderer);
        RequireNear(FindBox(autoTrack, "star-child").Bounds.X, 114, "Auto measures the constrained preferred width");

        var list = new RenderScene();
        FluentElement.VirtualList("list", 100, 44, index =>
            index == 1 ? FluentElement.Button("minimum-row").Height(12).MinHeight(25).Margin(0, 3)
                : FluentElement.Button($"aligned-{index}").Height(28).MaxHeight(20).VAlign(Align.End))
            .Size(130, 70).Apply(list);
        list.Arrange(240, 180, renderer);
        var viewport = list.ScrollViewports[0];
        var item = FindBox(list, "aligned-0");
        Require(item.Bounds.Height == 20 && item.Bounds.Y == viewport.Bounds.Y + 24 &&
            viewport.MaximumOffset == 100 * 44 - 70, "Aligned virtual items retain their logical row stride.");
        var minimumRow = FindBox(list, "minimum-row").Bounds;
        Require(minimumRow.Height == 25 && minimumRow.Y == viewport.Bounds.Y + 47,
            "A virtual row's size limit applies before adding its margins.");
        Console.WriteLine("Layout bounds, horizontal and vertical alignment, and flexible slot redistribution passed.");

        void CheckCentered(int availableWidth, int expectedWidth)
        {
            centered.Arrange(availableWidth, 160, renderer);
            var box = FindBox(centered, "frame").Bounds;
            var action = FindBox(centered, "action").Bounds;
            RequireNear(box.Width, expectedWidth, "The centered panel uses all available width up to its maximum");
            RequireNear(box.X + box.Width / 2, availableWidth / 2f, "The box remains centered upon resizing");
            RequireNear(action.Right, box.Right - 10, "The action stays aligned within the new bounds");
        }
    }

    private static void CheckSizeOverloads(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        FluentElement.Panel("square").Size(32).Apply(scene);
        FluentElement.Panel("replaced").Width(125).Height(95)
            .Width(min: 10, max: 50).Width(min: 100, max: 150)
            .Height(min: 100, max: 120).Height(min: 40, max: 60).Apply(scene);
        FluentTextBox field = FluentElement.TextBox("field", "Nombre").Size(80)
            .Width(min: 140, max: 200).Height(min: 64, max: 64).Placeholder("Ana");
        field.Apply(scene);

        var guarded = FluentElement.Panel("guarded").Size(10, 120)
            .Width(min: 30, max: 70).Height(min: 20, max: 90);
        Reject(() => guarded.Size(-1), "side");
        Reject(() => guarded.Size(double.NaN), "side");
        Reject(() => guarded.Width(min: -1, max: 80), "min");
        Reject(() => guarded.Width(min: 50, max: 49), "max");
        Reject(() => guarded.Height(min: double.NaN, max: 60), "min");
        Reject(() => guarded.Height(min: 10, max: double.PositiveInfinity), "max");
        Reject(() => guarded.Height(min: 10, max: double.MaxValue), "max");
        guarded.Apply(scene);

        scene.Arrange(500, 500, renderer);
        Require(FindBox(scene, "square").Bounds is { Width: 32, Height: 32 },
            "Size(side) sets both dimensions.");
        Require(FindBox(scene, "replaced").Bounds is { Width: 125, Height: 60 },
            "Disjoint ranges replace both bounds while preserving preferred dimensions.");
        Require(FindBox(scene, "field").Bounds is { Width: 140, Height: 64 } && field.PlaceholderText == "Ana",
            "A text box retains its type and accepts equal limits and independent constraints.");
        Require(FindBox(scene, "guarded").Bounds is { Width: 30, Height: 90 },
            "Rejected sizes and ranges leave the previous layout intact.");
    }

    private static void CheckSpacingOverloads(SkiaRenderer renderer)
    {
        static FluentElement Sample() => FluentElement.Panel("sample").Text("Sample");

        (UiRect Bounds, UiRect Content, float NextY) Measure(FluentElement element)
        {
            var scene = new RenderScene();
            element.Apply(scene);
            FluentElement.Panel("next").Height(10).Apply(scene);
            scene.Arrange(400, 300, renderer);
            var sample = FindBox(scene, "sample");
            return (sample.Bounds, sample.ContentBounds, FindBox(scene, "next").Bounds.Y);
        }

        var axes = Measure(Sample().Padding(x: 16, y: 8).Margin(y: 7, x: 3));
        Require(axes == Measure(Sample().Padding(16, 8).Margin(3, 7)) &&
            axes == Measure(Sample().Padding(horizontal: 16, vertical: 8).Margin(horizontal: 3, vertical: 7)),
            "The new axes match both existing two-argument forms.");
        Require(Measure(Sample().Padding(x: 12).Margin(top: 9)) ==
            Measure(Sample().Padding(12, 0, 12, 0).Margin(0, 9, 0, 0)),
            "An individual axis or side leaves other sides at their defaults.");
        Require(Measure(Sample().Padding(12).Padding(top: 4).Margin(all: 6).Margin(y: 2)) ==
            Measure(Sample().Padding(left: 12, top: 4, right: 12, bottom: 12).Margin(6, 2)),
            "Partial updates preserve existing spacing on omitted sides.");
        Require(Measure(Sample().Padding(x: 7, y: 5, right: 0, bottom: 2).Margin(left: 3, top: 1, x: 8, y: 6)) ==
            Measure(Sample().Padding(7, 5, 0, 2).Margin(3, 1, 8, 6)),
            "Explicit sides, including zero, take precedence over axes in either argument order.");

        FluentTextBox field = FluentElement.TextBox("sample", "Name").Height(90)
            .Padding(left: 4, y: 6).Margin(x: 10, bottom: 5).Placeholder("Ana");
        Require(field.PlaceholderText == "Ana" && Measure(field) ==
            Measure(FluentElement.TextBox("sample", "Name").Height(90).Padding(4, 6, 0, 6).Margin(10, 0, 10, 5)),
            "Named spacing preserves editor geometry and the typed fluent chain.");

        var guarded = Sample().Padding(6).Margin(8);
        Reject(() => guarded.Padding(x: -1, left: 0, right: 0), "x");
        Reject(() => guarded.Margin(y: double.NaN), "y");
        Reject(() => guarded.Padding(y: 7, right: double.PositiveInfinity), "right");
        Reject(() => guarded.Margin(x: 1, bottom: -2), "bottom");
        Require(Measure(guarded) == Measure(Sample().Padding(all: 6).Margin(all: 8)),
            "Invalid spacing leaves the previous layout intact.");
    }

    private static void Reject(Action configure, string parameter)
    {
        try { configure(); }
        catch (ArgumentOutOfRangeException error) when (error.ParamName == parameter) { return; }
        throw new InvalidOperationException($"Expected invalid dimension '{parameter}' to be rejected.");
    }
}
