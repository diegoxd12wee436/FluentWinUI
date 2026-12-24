using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckVisualLayers()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        using var renderer = new SkiaRenderer();
        using var reference = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(360, 120));
        using var expected = SKSurface.Create(new SKImageInfo(360, 120));
        static VisualLayer Disk(string key, SKColor color) => new(key, (canvas, _) =>
        {
            using var paint = new SKPaint { Color = color };
            canvas.DrawCircle(25, 24, 12, paint);
        }, Hover: _ => new LayerPose(45, 0));

        var template = new VisualTemplate(Disk("orb", SKColors.Yellow));
        using var moon = template.Create(100, 48);
        using var planet = template.Create(100, 48);
        int hits = 0;
        var first = FluentElement.Button("a").Size(100, 48).AutomationName("Luna")
            .Layers(moon).Animate(AnimationCurve.Linear, 200).OnClick(() => hits++);
        var second = FluentElement.Button("b").Size(100, 48).AutomationName("Planeta")
            .Layers(planet).Animate(AnimationCurve.Linear, 200).OnClick(() => hits++);
        scene.Mount(FluentElement.Panel("row").Size(240, 48).HStack(12).Child(first, second));
        scene.Arrange(360, 120, renderer);
        var a = FindBox(scene, "a");
        var b = FindBox(scene, "b");
        long version = scene.LayoutVersion;
        Require(scene.MoveFocus(false) && scene.Focused == a.Node && scene.MoveFocus(false) && scene.Focused == b.Node &&
            !scene.MoveFocus(false) && scene.MoveFocus(true) && scene.Focused == a.Node, "Decorations never enter the focus order.");
        Compare();
        var (x, y) = Center(a);
        scene.MovePointer(x, y);
        clock.Advance(100);
        scene.AdvanceAnimations();
        float halfway = scene.GetVisualState(a.Node).Hover;
        Require(Math.Abs(halfway - .5f) < .001f, "Layer uses the scene clock.");
        Compare();
        planet.Edit(edit =>
        {
            edit.Replace(Disk("orb", SKColors.Blue));
            edit.Add(new("ring", (canvas, _) =>
            {
                using var paint = new SKPaint { Color = SKColors.Red };
                canvas.DrawRect(8, 22, 36, 4, paint);
            }, Required: false));
        });
        Compare();
        Require(Pixel(b) == SKColors.Red && moon.Revision == 0 && planet.Revision == 1 &&
            scene.GetVisualState(a.Node).Hover == halfway, "Only the chosen instance changed.");
        planet.Edit(edit => edit.Move("ring", 0));
        Compare();
        Require(Pixel(b) == SKColors.Blue, "Order determines the top pixel.");

        Reject(edit => edit.Remove("orb"));
        Reject(edit => edit.Add(Disk("orb", SKColors.Black)));
        Reject(edit => { edit.Remove("ring"); edit.Move("missing", 0); });
        Reject(edit => edit.Replace(edit["orb"] with { Hover = _ => new(float.NaN, 0) }));
        Reject(edit => edit.Replace(edit["orb"] with { Record = (_, _) => throw new InvalidOperationException("late") }));
        Compare();
        Require(Pixel(b) == SKColors.Blue && scene.Focused == a.Node && scene.LayoutVersion == version &&
            b.Node.AutomationName == "Planeta", "Failed edits preserve pixels, focus, name and layout.");
        scene.MovePointer(-1, -1);
        scene.AdvanceAnimations();
        Require(scene.GetVisualState(a.Node).Hover == halfway, "Reversal has no discontinuity.");
        clock.Advance(100);
        scene.AdvanceAnimations();
        Compare();
        Require(scene.GetVisualState(a.Node).Hover < halfway, "Reverse transition advances.");
        scene.PaintMotionEnabled = false;
        scene.MovePointer(x, y);
        Require(!scene.HasActiveAnimations && scene.GetVisualState(a.Node).Hover == 1, "Reduced motion snaps to target.");
        scene.MovePointer(-1, -1);
        Compare();
        Require(Pixel(a) == SKColors.Yellow && scene.PressPointer(x, y), "The original instance and hit region remain intact.");
        scene.ReleasePointer(x, y)?.Invoke();
        scene.Activate(b.Node);
        scene.FinishAnimations();
        Require(hits == 2 && !scene.HasActiveAnimations, "Both logical controls work and the scene can rest.");
        scene.PaintMotionEnabled = true;
        var ticks = new long[256];
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < ticks.Length; i++)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            if (i % 8 == 0) scene.MovePointer(i % 16 == 0 ? x : -1, y);
            clock.Advance(16);
            scene.AdvanceAnimations();
            Require(renderer.TryDrawUpdated(actual.Canvas, scene, default, SKColors.White, out _), "Layer replay.");
            ticks[i] = System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        var cost = (process.TotalProcessorTime - cpu).TotalMilliseconds;
        Array.Sort(ticks);
        double p95 = ticks[243] * 1000d / System.Diagnostics.Stopwatch.Frequency;
        Console.WriteLine($"Layers 256 frames: bytes={bytes} CPU={cost:F2} ms P95={p95:F4} ms.");
        Compare();
        scene.FinishAnimations();

        int notifications = 0;
        void OnChanged() => notifications++;
        planet.Changed += OnChanged;
        long revision = planet.Revision;
        for (int i = 0; i < 64; i++)
        {
            planet.Edit(edit => edit.Move("ring", i % 2 == 0 ? 1 : 0));
            Reject(edit => edit.Replace(edit["orb"] with
            {
                Record = (_, _) => throw new InvalidOperationException("Recording interrupted")
            }));
            Compare();
        }
        planet.Changed -= OnChanged;
        planet.Edit(edit => edit.Remove("ring"));
        Compare();
        Require(notifications == 64 && planet.Revision == revision + 65 && Pixel(b) == SKColors.Blue,
            "Only committed edits notify current subscribers and optional layers can be removed.");

        void Reject(Action<VisualEdit> change)
        {
            long before = planet.Revision;
            try { planet.Edit(change); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                Require(planet.Revision == before, "Rejected edits do not advance the revision.");
                return;
            }
            throw new InvalidOperationException("Expected a rejected edit.");
        }

        SKColor Pixel(LayoutBox box)
        {
            using var image = actual.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            return bitmap.GetPixel((int)box.Bounds.X + 25, (int)box.Bounds.Y + 24);
        }

        void Compare()
        {
            Require(renderer.TryDrawUpdated(actual.Canvas, scene, default, SKColors.White, out _), "Bounded layers support partial updates.");
            expected.Canvas.Clear(SKColors.White);
            reference.Draw(expected.Canvas, scene);
            using var left = actual.PeekPixels();
            using var right = expected.PeekPixels();
            Require(left.GetPixelSpan().SequenceEqual(right.GetPixelSpan()), "Layer pixels match a complete repaint.");
        }
    }
}
