using FluentWinUI.Core;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private sealed class MutableMeter : ITextMeasurer
    {
        public long? MeasurementVersion { get; set; }
        public float Height = 37;
        public int Calls;
        public TextMeasurement MeasureText(string text, TextStyle style)
        {
            Calls++;
            return new(10 * text.Length, Height + text.Length);
        }
    }

    private static void CheckLayoutReuse()
    {
        bool first = true;
        RenderScene Grid()
        {
            var scene = new RenderScene();
            var grid = FluentElement.Panel("grid").Grid(85, gap: 4).Child(
                FluentElement.Design("a").Cell(0, 0, columnSpan: 2).Height(19)
                    .Visibility(() => first ? ElementVisibility.Visible : ElementVisibility.Collapsed),
                FluentElement.Design("b").Cell(1, 0, rowSpan: 2).Height(23)
                    .Visibility(() => first ? ElementVisibility.Collapsed : ElementVisibility.Visible),
                FluentElement.Design("last").Cell(70, 1).Height(22));
            for (int i = 0; i < 9; i++)
                grid.Child(FluentElement.Design($"item{i}").Height(10 + i));
            grid.Apply(scene);
            return scene;
        }

        var retained = Grid();
        foreach (int width in new[] { 360, 640, 640, 255, 360, 360 })
        {
            if (width != 255)
                first = !first;
            var fresh = Grid();
            retained.Arrange(width, 500);
            fresh.Arrange(width, 500);
            Compare(retained, fresh);
        }

        static RenderScene Stack()
        {
            var scene = new RenderScene();
            FluentElement.Panel("view").VStack(2.3).Height(230).Scroll(ScrollAxis.Vertical).Child(
                FluentElement.Design("label").Text("one").Margin(1.5, 3.1).Padding(4.2).WrapText(),
                FluentElement.VirtualTextList("virtual", 16, 90, i => $"Row {i}",
                    FluentElement.Design("sample")).Height(103),
                FluentElement.Button("last").Text("last").Height(160)).Apply(scene);
            return scene;
        }

        var fast = Stack();
        var reference = Stack();
        var stable = new MutableMeter { MeasurementVersion = 1 };
        var uncached = new MutableMeter();
        var auto = new RenderScene();
        FluentElement.Panel("auto").Grid("Auto, *", rows: "Auto").Child(
            FluentElement.Design("natural").Text("one").Cell(0, 0)).Apply(auto);
        auto.Arrange(430, 400, stable);
        Require(stable.Calls == 1, "Grid should share a natural size between both axes and placement.");
        auto.UpdateText("natural", "changed", stable);
        auto.Arrange(430, 400, stable);
        Require(FindBox(auto, "natural").Bounds.Width == 70, "Auto column kept the old label width.");
        Layout();
        fast.ScrollTo(FindBox(fast, "view").Node, 7.75);
        reference.ScrollTo(FindBox(reference, "view").Node, 7.75);
        stable.Calls = 0;
        Layout();
        Require(stable.Calls == 0, "Translation should reuse stable labels and retained virtual rows.");
        stable.Height = uncached.Height = 52;
        stable.MeasurementVersion = 2;
        auto.Arrange(430, 400, stable);
        Require(FindBox(auto, "natural").Bounds.Height == 59, "Auto row ignored the metric version.");
        Layout();
        fast.UpdateText("label", "new label", stable);
        reference.UpdateText("label", "new label", uncached);
        Layout();
        stable = new MutableMeter { Height = 44, MeasurementVersion = 2 };
        uncached.Height = 44;
        Layout();
        Console.WriteLine("Grid reflow, collapsed siblings, fractional scroll, text and metric invalidation passed.");

        void Layout()
        {
            fast.Arrange(430, 400, stable);
            reference.Arrange(430, 400, uncached);
            Compare(fast, reference);
            Require(fast.ScrollViewports.Length == reference.ScrollViewports.Length, "Viewport count changed.");
            for (int i = 0; i < fast.ScrollViewports.Length; i++)
            {
                var a = fast.ScrollViewports[i];
                var b = reference.ScrollViewports[i];
                Require(a.Bounds == b.Bounds && a.MaximumOffset == b.MaximumOffset && a.ThumbBounds == b.ThumbBounds,
                    "Scroll extent or thumb changed after reuse.");
            }
        }

        static void Compare(RenderScene actual, RenderScene expected)
        {
            Require(actual.Boxes.Length == expected.Boxes.Length, "Layout box count changed.");
            for (int i = 0; i < actual.Boxes.Length; i++)
            {
                var a = actual.Boxes[i];
                var b = expected.Boxes[i];
                Require(a.Node.Id == b.Node.Id && a.Bounds == b.Bounds && a.ContentBounds == b.ContentBounds &&
                    a.ContentHeight == b.ContentHeight && a.ClipBounds == b.ClipBounds &&
                    a.LastDescendantIndex == b.LastDescendantIndex, $"Stale geometry on {a.Node.Id}.");
            }
        }
    }
}
