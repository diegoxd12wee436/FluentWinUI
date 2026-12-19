using FluentWinUI.Core;
using FluentWinUI.Skia;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckLayoutConstraints(SkiaRenderer renderer)
    {
        var centered = new RenderScene();
        FluentElement.Panel("frame").MinWidth(200).MaxWidth(640).HAlign(Align.Center)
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
            FluentElement.Spacer("first-spring").MinHeight(20).MaxHeight(30),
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
}
