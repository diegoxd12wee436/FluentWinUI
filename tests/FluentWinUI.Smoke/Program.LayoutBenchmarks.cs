using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private sealed class LayoutMeter(SkiaRenderer renderer) : ITextMeasurer
    {
        public int Calls;
        public long? MeasurementVersion => 0;
        public TextMeasurement MeasureText(string text, TextStyle style)
        {
            Calls++;
            return renderer.MeasureText(text, style);
        }
        public TextMeasurement MeasureText(string text, TextStyle style, float width, float height)
        {
            Calls++;
            return renderer.MeasureText(text, style, width, height);
        }
    }

    private static void BenchmarkLayout()
    {
        const int steps = 256, passes = 4;
        using var renderer = new SkiaRenderer();
        var meter = new LayoutMeter(renderer);
        var grid = new RenderScene();
        bool show = true;
        var table = FluentElement.Panel("table").Grid("Auto, *, 2*, 60", gap: 3, rows: "Auto, Auto, *");
        for (int i = 0; i < 24; i++)
        {
            int row = 2 * i;
            var name = FluentElement.Design($"name{i}").Text($"Row {i}").Cell(row, 0, rowSpan: 2);
            if (i % 4 == 0)
                name.Visibility(() => show ? ElementVisibility.Visible : ElementVisibility.Collapsed);
            table.Child(name,
                FluentElement.Design($"body{i}").Text("A wrapping line in a spanning cell")
                    .WrapText().Cell(row, 1, columnSpan: 2),
                FluentElement.Panel($"nested{i}").Grid("Auto, *", 1, "Auto").Cell(row + 1, 1, columnSpan: 2)
                    .Child(FluentElement.Design("left").Cell(0, 0).Text("Auto"),
                        FluentElement.Design("right").Cell(0, 1).Text("Star")),
                FluentElement.Design($"end{i}").Size(40, 18).Background("#2474DD").Cell(row, 3, rowSpan: 2));
        }
        table.Child(FluentElement.Design("implicit").Height(21)).Apply(grid);
        Run("M1-grid", grid, i =>
        {
            show = (i / 16) % 2 == 0;
            grid.Arrange(420 + i, 460, meter);
        });

        var scroll = new RenderScene();
        var editor = FluentElement.TextBox("editor", "Search");
        var outer = FluentElement.Panel("outer").VStack(3).Height(380).Scroll(ScrollAxis.Vertical);
        var inner = FluentElement.Panel("inner").VStack(2).Height(220).Scroll(ScrollAxis.Vertical);
        inner.Child(editor, FluentElement.VirtualTextList("list", 100_000, 24, i => $"Item {i}",
            FluentElement.Button("item")).Height(96));
        for (int i = 0; i < 64; i++)
        {
            inner.Child(FluentElement.Design($"inner{i}").Text($"Nested {i}").WrapText());
            outer.Child(FluentElement.Button($"outer{i}").Text($"Action {i}").Height(31));
        }
        FluentElement.Panel("page").Child(FluentElement.Panel("viewport").VStack(3).Height(380)
            .Scroll(ScrollAxis.Vertical).Child(inner, outer)).Apply(scroll);
        scroll.Arrange(500, 460, meter);
        var page = FindBox(scroll, "viewport").Node;
        var nested = FindBox(scroll, "inner").Node;
        var list = FindBox(scroll, "list").Node;
        Require(scroll.FocusNode(page), "Focus before nested scroll benchmark.");
        Run("M2-scroll", scroll, i =>
        {
            int step = i % 64;
            if (step == 0)
                editor.Text = i % 128 == 0 ? "filter" : "";
            scroll.ScrollTo(page, step == 63 ? 200 : step % 12 * 2.25);
            scroll.ScrollTo(nested, step == 62 ? 1200 : step % 16 * 2.5);
            scroll.ScrollTo(list, step == 60 ? 50000 : step / 4 * 24);
            scroll.Arrange(500 + (i / 64 % 2) * 40, 460, meter);
        });

        void Run(string name, RenderScene scene, Action<int> step)
        {
            var timings = new long[passes * steps];
            for (int i = 0; i < steps; i++)
                step(i);
            meter.Calls = 0;
            long startBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < timings.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                step(i % steps);
                timings[i] = Stopwatch.GetTimestamp() - start;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            int calls = meter.Calls;
            Array.Sort(timings);
            double us = 1_000_000d / Stopwatch.Frequency;
            Console.WriteLine(FormattableString.Invariant(
                $"{name} steps={timings.Length} mean_us={timings.Average()*us:F3} p95_us={timings[(int)Math.Ceiling(.95*timings.Length)-1]*us:F3} bytes={bytes} measures={calls}"));
            // Trace the full sequence separately so validation does not skew timing or allocation counts.
            using var trace = new MemoryStream();
            using var output = new BinaryWriter(trace);
            using var image = new SKBitmap(680, 460);
            using var canvas = new SKCanvas(image);
            for (int i = 0; i < steps; i++)
            {
                step(i);
                output.Write(scene.Focused?.Id ?? "");
                output.Write(scene.Boxes.Length);
                foreach (ref readonly var box in scene.Boxes)
                {
                    output.Write(box.Node.Id);
                    output.Write(box.Node.DisplayText);
                    Write(box.Bounds);
                    Write(box.ContentBounds);
                    output.Write(box.ContentHeight);
                    output.Write(box.ClipBounds.HasValue);
                    if (box.ClipBounds is { } clip)
                        Write(clip);
                    output.Write(box.IsHidden);
                    output.Write(box.IsEnabled);
                    output.Write(box.LastDescendantIndex);
                }
                output.Write(scene.ScrollViewports.Length);
                foreach (var v in scene.ScrollViewports)
                {
                    output.Write(v.Node.Id);
                    Write(v.Bounds);
                    Write(v.ThumbBounds);
                    output.Write(v.Offset);
                    output.Write(v.MaximumOffset);
                    output.Write(v.OwnerBoxIndex);
                    output.Write(v.PaintAfterBoxIndex);
                }
                if (i % 32 is 0 or 31 || i % 64 is 60 or 62)
                {
                    canvas.Clear(SKColors.Transparent);
                    renderer.Draw(canvas, scene);
                    output.Write(SHA256.HashData(image.GetPixelSpan()));
                }
            }
            output.Flush();
            Console.WriteLine($"{name} trace={Convert.ToHexString(SHA256.HashData(trace.GetBuffer().AsSpan(0, (int)trace.Length)))}");

            void Write(UiRect rect)
            {
                output.Write(rect.X);
                output.Write(rect.Y);
                output.Write(rect.Width);
                output.Write(rect.Height);
            }
        }
    }
}
