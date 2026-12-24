using System.Diagnostics;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void BenchmarkUpdates()
    {
        const int width = 1048, height = 848, frames = 60;
        using var renderer = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(width, height));
        using var expected = SKSurface.Create(new SKImageInfo(width, height));
        var scene = new RenderScene();
        var table = FluentElement.Panel("table").VStack(0);
        for (int y = 0; y < 40; y++)
        {
            var row = FluentElement.Panel($"row{y}").Size(1000, 20).HStack(0);
            for (int x = 0; x < 50; x++)
                FluentElement.Design($"v{y}-{x}").Size(20, 20).Text("0").Apply(row);
            row.Apply(table);
        }
        table.Apply(scene);
        scene.Arrange(width, height, renderer);
        Run(expected, false);
        Run(actual, true);
        using var a = actual.PeekPixels();
        using var b = expected.PeekPixels();
        Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()), "Dense update produces identical output.");
        using var replace = new SKPaint { BlendMode = SKBlendMode.Src };
        var clock = new TestClock();
        var moving = new RenderScene(clock);
        double shift = 0;
        FluentElement.Button("animated").Size(44, 22).Background("#2563EB")
            .Hover("#20B294", scale: 1.25).Animate(AnimationCurve.Linear, 80)
            .Translate(() => (shift, 5)).Rotate(() => shift / 2).Opacity(() => .5 + shift / 240).Apply(moving);
        table.Apply(moving);
        moving.Arrange(width, height, renderer);
        int painted = 0;
        for (int i = -8; i < 0; i++) Dynamic(i);
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < frames; i++) Dynamic(i);
        double dynamicMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds / frames;
        start = Stopwatch.GetTimestamp();
        for (int i = 0; i < frames; i++)
            expected.Draw(actual.Canvas, 0, 0, new SKSamplingOptions(), replace);
        double copyMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds / frames;
        Console.WriteLine($"Dynamic {dynamicMs:F3} ms/frame, painted {painted}/{moving.Boxes.Length}, isolated copy {copyMs:F3} ms/frame.");
        for (int i = -8; i < 0; i++) Dynamic(i, true);
        start = Stopwatch.GetTimestamp();
        for (int i = 0; i < frames; i++) Dynamic(i, true);
        Console.WriteLine($"Dynamic persistent {Stopwatch.GetElapsedTime(start).TotalMilliseconds / frames:F3} ms/frame.");

        void Dynamic(int step, bool preserve = false)
        {
            shift = (step + 8) % 24 * 4;
            if (step % 12 == 0) moving.MovePointer(32, 32);
            if (step % 12 == 6) moving.LeavePointer();
            clock.Advance(16);
            moving.AdvanceAnimations();
            if (!renderer.TryDrawUpdated(actual.Canvas, moving, default, SKColors.White, out painted, null, preserve))
            {
                actual.Canvas.Clear(SKColors.White);
                renderer.Draw(actual.Canvas, moving);
                painted = moving.Boxes.Length;
            }
        }

        void Run(SKSurface surface, bool incremental)
        {
            int drawn = 0;
            long ticks = 0;
            for (int i = 0; i < 8; i++)
                Step(i);
            ticks = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < frames; i++)
                Step(i);
            double ms = ticks * 1000d / Stopwatch.Frequency / frames;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Console.WriteLine($"Incremental={incremental}, 2000 labels, {frames} frames: {ms:F3} ms/frame, " +
                $"{bytes} managed bytes total, painted {drawn}/{scene.Boxes.Length}.");

            void Step(int i)
            {
                long start = Stopwatch.GetTimestamp();
                var update = scene.UpdateText("v20-25", i % 2 == 0 ? "1" : "2", renderer);
                if (incremental)
                {
                    Require(update.ArrangedBoxes == 1 && renderer.TryDrawUpdated(surface.Canvas, scene,
                        update.Damage!.Value, SKColors.White, out drawn), "A fixed cell updates in isolation.");
                }
                else
                {
                    // The reference starts with the new string already installed.
                    start = Stopwatch.GetTimestamp();
                    scene.Arrange(width, height, renderer);
                    surface.Canvas.Clear(SKColors.White);
                    renderer.Draw(surface.Canvas, scene);
                    drawn = scene.Boxes.Length;
                }
                ticks += Stopwatch.GetTimestamp() - start;
            }
        }
    }

    private static void CheckIndicatorWidths()
    {
        using var renderer = new SkiaRenderer();
        var meter = new LayoutMeter(renderer);
        var scene = new RenderScene();
        var row = FluentElement.Panel("row").Size(728, 14).HStack(0);
        for (int i = 0; i < 50; i++)
        {
            var label = FluentElement.Design($"c{i}").Font("Segoe UI", 10).Height(14).Text("0");
            row.Child(i == 25 ? label : label.Width(14));
        }
        row.Child(FluentElement.Spacer("rest")).Apply(scene);
        scene.Arrange(776, 608, meter);
        meter.Calls = 0;
        var fixedUpdate = scene.UpdateText("c24", "1", meter);
        int fixedCalls = meter.Calls;
        meter.Calls = 0;
        var grown = scene.UpdateText("c25", "8888", meter);
        int variableCalls = meter.Calls;
        float after = FindBox(scene, "c26").Bounds.X;
        var shrunk = scene.UpdateText("c25", "1", meter);
        Require(fixedUpdate.ArrangedBoxes == 1 && grown.ArrangedBoxes == 52 &&
            grown.Damage is { Width: < 400 } && shrunk.Damage is { Width: < 400 } &&
            FindBox(scene, "c26").Bounds.X < after, "The variable indicator only damages the moving part of its row.");
        Console.WriteLine($"Indicator text measures in the affected row: fixed {fixedCalls}, variable {variableCalls}.");
    }

    private static void CheckDynamicUpdates()
    {
        using var incremental = new SkiaRenderer();
        using var full = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(480, 360));
        using var reference = SKSurface.Create(new SKImageInfo(480, 360));
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        int reads = 0, frame = 0;
        FluentElement.Button("hover").Size(72, 29).Text("A").Hover("#FF9020", scale: 1.4)
            .Animate(AnimationCurve.Linear, 80).Apply(scene);
        FluentElement.Design("moving").Size(42, 20).Background("#36B785").Pivot(.2, .6)
            .Translate(() => { reads++; return ((frame % 5) * 28.25, frame % 2 == 0 ? -22 : 14); })
            .Rotate(Motion.Loop(0, 360, seconds: .8)).Opacity(() => (frame % 5) / 4d).Apply(scene);
        FluentElement.Design("cover").Size(100, 31).Background("#C23C77").Opacity(.6).Apply(scene);
        FluentElement.Design("far").Size(80, 22).Text("far").Apply(scene);
        scene.Arrange(240, 180, incremental);
        var clear = new SKColor(25, 26, 27, 150);
        foreach (bool preserve in new[] { false, true })
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            foreach (var surface in new[] { actual, reference })
            {
                surface.Canvas.ResetMatrix();
                surface.Canvas.Scale(scale);
            }
            for (frame = 0; frame < 16; frame++)
            {
                if (frame == 1) scene.MovePointer(45, 40);
                if (frame == 7) scene.LeavePointer();
                clock.Advance(16);
                scene.AdvanceAnimations();
                if (!preserve) actual.Canvas.Clear(SKColors.Magenta);
                reads = 0;
                Require(incremental.TryDrawUpdated(actual.Canvas, scene, default, clear, out _, null, preserve),
                    "A dynamic leaf should use the region path.");
                Require(reads == (frame % 5 == 0 ? 0 : 1), "Sample a visible transform once per frame.");
                reference.Canvas.Clear(clear);
                full.Draw(reference.Canvas, scene);
                using var a = actual.PeekPixels();
                using var b = reference.PeekPixels();
                if (!a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()))
                {
                    var pixels = a.GetPixelSpan<SKColor>();
                    var expected = b.GetPixelSpan<SKColor>();
                    for (int i = 0; i < pixels.Length; i++)
                        Require(pixels[i] == expected[i], $"Dynamic pixels at {scale}, frame {frame}, ({i%480},{i/480}) {pixels[i]} vs {expected[i]}.");
                }
            }
        }
    }

    private static void CheckUpdates()
    {
        CheckDynamicUpdates();
        CheckIndicatorWidths();
        using var renderer = new SkiaRenderer();
        using var baseline = new SkiaRenderer();
        using var target = SKSurface.Create(new SKImageInfo(600, 450));
        using var reference = SKSurface.Create(new SKImageInfo(600, 450));
        var scene = Build("Inicial");
        scene.Arrange(400, 300, renderer);
        var button = FindBox(scene, "outside").Node;
        Require(scene.FocusNode(button), "Focus the unchanged sibling.");
        scene.FinishAnimations();
        long version = scene.LayoutVersion;
        Require(!scene.UpdateText("label", "Inicial", renderer).Changed, "Identical text does no work.");
        int painted = 0;
        foreach (float scale in new[] { 1f, 1.25f, 1.5f })
        {
            foreach (string value in new[] { "Hola", "Texto más largo para ajustar en varias líneas", "", "Corto" })
            {
                var update = scene.UpdateText("label", value, renderer);
                Require(update.ArrangedBoxes == 3 && update.Damage.HasValue && version == scene.LayoutVersion,
                    "Only the fixed panel and its two children are rearranged.");
                Require(scene.Focused == button && FindBox(scene, "outside").Node == button,
                    "Focus and sibling identity survive the update.");
                var expected = Build(value);
                expected.Arrange(400, 300, baseline);
                expected.FocusNode(FindBox(expected, "outside").Node);
                expected.FinishAnimations();
                for (int i = 0; i < scene.Boxes.Length; i++)
                {
                    ref readonly var a = ref scene.Boxes[i];
                    ref readonly var b = ref expected.Boxes[i];
                    Require(a.Bounds == b.Bounds && a.ContentBounds == b.ContentBounds &&
                        a.ClipBounds == b.ClipBounds && a.LastDescendantIndex == b.LastDescendantIndex,
                        "Incremental layout agrees with full layout.");
                }
                var clear = new SKColor(22, 33, 44, 120);
                target.Canvas.ResetMatrix();
                target.Canvas.Scale(scale);
                target.Canvas.Clear(SKColors.Magenta); // Presentation buffers are not persistent.
                Require(renderer.TryDrawUpdated(target.Canvas, scene, update.Damage!.Value, clear, out painted),
                    "The static raster scene accepts incremental drawing.");
                reference.Canvas.ResetMatrix();
                reference.Canvas.Scale(scale);
                reference.Canvas.Clear(clear);
                baseline.Draw(reference.Canvas, expected);
                using var pixels = target.PeekPixels();
                using var original = reference.PeekPixels();
                Require(pixels.GetPixelSpan().SequenceEqual(original.GetPixelSpan()),
                    $"Incremental pixels match full draw at {scale} for '{value}'.");
            }
            Require(painted < scene.Boxes.Length, "The renderer skipped unaffected boxes.");
        }

        var auto = new RenderScene();
        FluentElement.Panel("auto").Text("Short").WrapText().Apply(auto);
        auto.Arrange(130, 200, renderer);
        var fallback = auto.UpdateText("auto", "This change affects the intrinsic height.", renderer);
        Require(fallback.Changed && fallback.Damage is null, "Intrinsic growth requests full layout.");
        auto.Arrange(130, 200, renderer);
        Require(auto.Boxes[0].Bounds.Height > 32, "Auto height grows after fallback.");

        var glass = new RenderScene();
        FluentElement.Panel("blur").Size(100, 50).Blur(8).Apply(glass);
        glass.Arrange(400, 300, renderer);
        Require(!renderer.TryDrawUpdated(target.Canvas, glass, new(0, 0, 100, 50), SKColors.Black, out _),
            "Backdrop sampling requires a complete frame.");
        var duplicate = new RenderScene();
        FluentElement.Panel("one").Child(FluentElement.Design("title").Text("First")).Apply(duplicate);
        FluentElement.Panel("two").Child(FluentElement.Design("title").Text("Second")).Apply(duplicate);
        duplicate.Arrange(400, 300, renderer);
        bool rejected = false;
        try { duplicate.UpdateText("title", "Wrong", renderer); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected && duplicate.Boxes[1].Node.Text == "First" && duplicate.Boxes[3].Node.Text == "Second",
            "Ambiguous IDs cannot change either label.");

        var reordered = new RenderScene();
        FluentElement.Panel("root").Child(FluentElement.Button("a"), FluentElement.Button("b")).Apply(reordered);
        reordered.Arrange(400, 300, renderer);
        Require(reordered.FocusNode(FindBox(reordered, "a").Node), "Focus before a reorder.");
        var next = new RenderScene();
        FluentElement.Panel("root").Child(FluentElement.Button("b"), FluentElement.Button("a")).Apply(next);
        reordered.ReplaceComposition(next);
        reordered.Arrange(400, 300, renderer);
        Require(reordered.Focused == FindBox(reordered, "a").Node, "Reordered siblings still match by ID.");
        Console.WriteLine($"Incremental update passed. Layout 3/{scene.Boxes.Length}, paint {painted}/{scene.Boxes.Length}.");

        static RenderScene Build(string label)
        {
            var result = new RenderScene();
            FluentElement.Panel("root").VStack(8).Background("#90302E42").Child(
                FluentElement.Panel("fixed").Size(170, 120).VStack(3).Padding(5).BorderRadius(12)
                    .Background("#55102030").Child(
                        FluentElement.Design("label").Text(label).WrapText(),
                        FluentElement.Panel("bar").Height(12).Background("#CE5F14")),
                FluentElement.Button("outside").Size(142, 32).Text("Focusable"),
                FluentElement.Panel("untouched").Size(160, 50).Child(FluentElement.Design("caption").Text("Stable"))
            ).Apply(result);
            return result;
        }
    }
}
