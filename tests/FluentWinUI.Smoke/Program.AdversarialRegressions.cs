using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckAdversarialRegressions()
    {
        CheckCompositionTransactions();
        CheckStaleInputAndAttachment();
        CheckPopupAndScrollGeometry();
        CheckFiniteInputAndLayoutLimits();
        CheckCustomClipAndCanvasRecovery();
        CheckEnabledRetainedPixels();
        CheckAdversarialRasterParity();
        Console.WriteLine("Adversarial regressions: independent scenes, teardown reentry, input, popup, scroll, validation and retained pixels passed.");
    }

    private static RenderScene AdversarialScene(FluentElement root, float width = 480, float height = 360,
        ITextMeasurer? measurer = null)
    {
        var scene = new RenderScene();
        scene.Mount(root);
        scene.Arrange(width, height, measurer);
        return scene;
    }

    private static void CheckCompositionTransactions()
    {
        int starts = 0;
        Task Start() { starts++; return Task.CompletedTask; }
        var source = AdversarialScene(VStack(Text("Original", "label"), Toggle("toggle"),
            Button("go").OnClickAsync(Start)));
        var destination = new RenderScene();
        destination.ReplaceComposition(source);
        destination.Arrange(480, 360);
        destination.UpdateText("label", "Changed");
        destination.Activate(FindBox(destination, "toggle").Node);
        Require(FindBox(source, "label").Node.Text == "Original" &&
            FindBox(source, "toggle").Node.Control!.Value == 0, "Replacing from another scene never mutates it.");
        destination.SetActionsAttached(false);
        destination.ReplaceComposition(source);
        destination.Arrange(480, 360);
        destination.Activate(FindBox(destination, "go").Node);
        source.Activate(FindBox(source, "go").Node);
        Require(starts == 1, "Detaching a replacement cannot disable source actions.");

        var scene = new RenderScene();
        var completion = new TaskCompletionSource<bool>();
        int cancellations = 0;
        Task Pending(CancellationToken token)
        {
            token.Register(() =>
            {
                cancellations++;
                scene.Mount(Text("Latest", "new"));
            });
            return completion.Task;
        }
        try
        {
            scene.Mount(VStack(Button("pending").OnClickAsync(Pending), Button("other")));
            scene.Arrange(480, 360);
            scene.Activate(FindBox(scene, "pending").Node);
            scene.Unmount();
            scene.Arrange(480, 360);
            Require(cancellations == 1 && FindBox(scene, "new").Node.Text == "Latest",
                "A cancellation callback may request a new composition; it runs after teardown.");
        }
        finally { completion.TrySetResult(true); }
    }

    private static void CheckStaleInputAndAttachment()
    {
        int calls = 0;
        var scene = AdversarialScene(Button("go").OnClick(() => calls++));
        var (x, y) = Center(FindBox(scene, "go"));
        scene.PressPointer(x, y);
        var activation = scene.ReleasePointer(x, y);
        Require(activation is not null, "A valid pointer release returns activation.");
        scene.Unmount();
        activation!();
        Require(calls == 0, "A saved activation cannot outlive its mounted node.");

        scene.Mount(Button("go").OnPointer(e =>
        {
            if (e.Kind == ElementPointerEventKind.Released) scene.Unmount();
        }).OnClick(() => calls++));
        scene.Arrange(480, 360);
        (x, y) = Center(FindBox(scene, "go"));
        scene.PressPointer(x, y);
        scene.ReleasePointer(x, y)?.Invoke();
        Require(calls == 0, "Release callback reentry must not activate a removed node.");

        Task Work() { calls++; return Task.CompletedTask; }
        scene.SetActionsAttached(false);
        Button("async").OnClickAsync(Work).Apply(scene);
        scene.Arrange(480, 360);
        scene.Activate(FindBox(scene, "async").Node);
        Require(calls == 0, "Applying a new async command to a detached scene keeps it detached.");
        scene.SetActionsAttached(true);
        scene.Activate(FindBox(scene, "async").Node);
        Require(calls == 1, "Reattachment enables the newly added command.");

        int changes = 0;
        scene.Mount(RadioGroup("group", ["one", "two"], selectionChanged: _ => changes++));
        scene.Arrange(480, 360);
        scene.FocusNode(FindBox(scene, "option-0").Node);
        bool reenter = true;
        scene.FocusChanged += () =>
        {
            if (!reenter) return;
            reenter = false;
            scene.Mount(Button("replacement"));
            scene.Arrange(480, 360);
        };
        scene.MoveRadioFocus(false);
        Require(changes == 0, "Radio focus reentry must not notify the removed group's selection handler.");
    }

    private static void CheckPopupAndScrollGeometry()
    {
        bool enabled = true;
        var scene = AdversarialScene(Dropdown("drop", ["A", "B"]).Enabled(() => enabled));
        scene.ExpandDropdown(FindBox(scene, "drop").Node);
        scene.Arrange(480, 360);
        enabled = false;
        scene.Arrange(480, 360);
        Require(!scene.IsPopupOpen && !scene.Boxes.ToArray().Any(b => b.Node.Id == "dropdown-menu"),
            "Disabling the popup owner removes its painted geometry in that Arrange.");

        bool show = true;
        scene.Mount(VStack(Panel("above").Visible(() => show).VStack().Child(
            Enumerable.Range(0, 20).Select(i => Text("A", $"label-{i}")).ToArray()),
            Panel("scroll").Height(70).Scroll().Child(Panel("tall").Height(400))));
        scene.Arrange(600, 1200);
        var old = scene.ScrollViewports[0];
        show = false;
        scene.Arrange(600, 1200);
        Require(!scene.CanScrollAt(old, old.Bounds.X + 3, old.Bounds.Y + 3),
            "A viewport snapshot from an earlier arrangement is rejected.");

        FluentElement OverlayScroll(double opacity) => Panel("overlay").Size(200).Overlay()
            .Child(VirtualList("items", 100, 25, i => Text($"Item {i}", $"row-{i}")).Size(180),
                Panel("decoration").Size(180).Background("#112233").Opacity(opacity));
        foreach (var opacity in new[] { 0d, 1d })
        {
            scene.Mount(OverlayScroll(opacity));
            scene.Arrange(400, 400);
            var viewport = scene.ScrollViewports[0];
            Require(scene.CanScrollAt(viewport, viewport.Bounds.X + 20, viewport.Bounds.Y + 20) == (opacity == 0),
                "Invisible passive decoration is not an opaque scroll occluder.");
        }
    }

    private static void CheckFiniteInputAndLayoutLimits()
    {
        var scene = AdversarialScene(ValueSlider("slider", 30).Width(220));
        var (x, y) = Center(FindBox(scene, "slider"));
        scene.PressPointer(x, y);
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            scene.MovePointer(bad, y);
        Require(double.IsFinite(FindBox(scene, "slider").Node.Control!.Value), "Nonfinite input cannot poison a slider.");
        Require(scene.ReleasePointer(float.NaN, y) is null && scene.Pressed is null,
            "An invalid release cancels and clears capture.");

        var gestures = new List<DragGesture>();
        scene.Mount(Button("drag").Size(130, 60).OnDrag(gestures.Add));
        scene.Arrange(480, 360);
        (x, y) = Center(FindBox(scene, "drag"));
        scene.PressPointer(x, y);
        scene.MovePointer(x + 30, y);
        scene.MovePointer(float.NaN, y);
        scene.MovePointer(float.MaxValue, -float.MaxValue);
        scene.ReleasePointer(float.PositiveInfinity, y);
        Require(gestures.Count >= 1 && gestures.All(g => float.IsFinite(g.DeltaX) && float.IsFinite(g.DeltaY) &&
            float.IsFinite(g.VelocityX) && float.IsFinite(g.VelocityY)), "Gesture displacement and velocity stay finite.");

        int invalidIndex = int.MaxValue - 1;
        bool rejected = false;
        try { Panel("grid").Cell(invalidIndex, 0); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        Require(rejected, "Dense grids reject impossible sparse coordinates before allocating tracks.");

        rejected = false;
        try { AdversarialScene(Panel("invalid").Visibility(() => (ElementVisibility)999)); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        Require(rejected, "Dynamic visibility validates the same enum as the static overload.");

        rejected = false;
        try { AdversarialScene(VirtualList("list", 10, 30, i => Panel("duplicate").Text(i.ToString())).Height(90)); }
        catch (InvalidOperationException error) when (error.Message.Contains("duplicate")) { rejected = true; }
        Require(rejected, "Realized virtual sibling IDs are unique.");
        scene = AdversarialScene(VirtualList("list", 10, 30, i =>
            Panel($"row-{i}").Child(Panel("child").Text(i.ToString()))).Height(90));
        rejected = false;
        try { scene.UpdateText("child", "new"); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected, "IDs can repeat in separate row scopes but a global update may not be ambiguous.");
    }

    private static void CheckCustomClipAndCanvasRecovery()
    {
        using var renderer = new SkiaRenderer();
        using var paint = new SKPaint { Color = SKColors.Red };
        void Fill(SkiaDrawingContext context) => context.Canvas.DrawRect(0, 0, context.Width, context.Height, paint);
        using var a = SKSurface.Create(new SKImageInfo(160, 160));
        using var b = SKSurface.Create(new SKImageInfo(160, 160));
        a.Canvas.Clear(); b.Canvas.Clear();
        renderer.Draw(a.Canvas, AdversarialScene(Panel("round").Size(100).BorderRadius(30).Draw(Fill), 160, 160));
        renderer.Draw(b.Canvas, AdversarialScene(Panel("round").Size(100).BorderRadius(30, 30, 30, 30).Draw(Fill), 160, 160));
        using var pa = a.PeekPixels(); using var pb = b.PeekPixels();
        Require(pa.GetPixelSpan().SequenceEqual(pb.GetPixelSpan()) && pa.GetPixelColor(24, 24).Alpha == 0,
            "Uniform custom radius clips exactly like four equal radii.");

        var scene = AdversarialScene(Button("bad").Size(100).Hover(scale: 1.2)
            .Draw(_ => throw new InvalidOperationException("Intentional draw failure.")));
        var (x, y) = Center(FindBox(scene, "bad"));
        scene.MovePointer(x, y);
        int saves = a.Canvas.SaveCount;
        var matrix = a.Canvas.TotalMatrix;
        bool failed = false;
        try { renderer.Draw(a.Canvas, scene); }
        catch (InvalidOperationException error) when (error.Message.Contains("Intentional")) { failed = true; }
        Require(failed && a.Canvas.SaveCount == saves && a.Canvas.TotalMatrix == matrix,
            "A failing custom draw restores the caller's canvas including interaction scale.");
    }

    private static void CheckEnabledRetainedPixels()
    {
        foreach (bool preserve in new[] { true, false })
        {
            using var incremental = new SkiaRenderer();
            using var reference = new SkiaRenderer();
            var info = new SKImageInfo(240, 180, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var a = SKSurface.Create(info);
            using var b = SKSurface.Create(info);
            bool enabled = true;
            var scene = AdversarialScene(Button("enabled").Text("Enabled").Size(140, 60)
                .Background("#FF0000").Enabled(() => enabled), 240, 180, incremental);
            foreach (bool next in new[] { true, false, true })
            {
                enabled = next;
                scene.RefreshEnabled();
                Require(incremental.TryDrawUpdated(a.Canvas, scene, default, SKColors.Transparent,
                    out _, null, preserve), "Enabled changes can use a retained renderer.");
                b.Canvas.Clear(); reference.Draw(b.Canvas, scene);
                using var pa = a.PeekPixels(); using var pb = b.PeekPixels();
                Require(pa.GetPixelSpan().SequenceEqual(pb.GetPixelSpan()), "Enabled changes repaint exact fresh pixels.");
            }
        }
    }

    private static void CheckAdversarialRasterParity()
    {
        // Fixed witness seed from the original 77 divergent frames, kept at
        // its original dimensions, sequence, and exact byte oracle.
        var rng = new Random(91474);
        using var renderer = new SkiaRenderer(); using var reference = new SkiaRenderer();
        var info = new SKImageInfo(480, 340, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var a = SKSurface.Create(info); using var b = SKSurface.Create(info);
        string[] colors = ["#242637", "#AE4488", "#234567", "#FF88AA", "#BBAA11"];
        string[] labels = ["x", "Longer text", "áéíóú", "一二三", "x y z", "", "123456789"];
        for (int i = 0; i < 180; i++)
        {
            var buttons = Enumerable.Range(0, 5).Select(j =>
            {
                var e = Button($"b{j}").Text(labels[rng.Next(labels.Length)]).Width(50 + rng.Next(30))
                    .Height(25 + rng.Next(24)).Background(colors[rng.Next(colors.Length)]).BorderRadius(rng.Next(0, 18));
                if (rng.Next(2) == 0) e.Hover("#445566", scale: 1 + rng.NextDouble() * .2).Pressed("#664488");
                if (rng.Next(5) == 0) e.Shadow("#44000000", offsetX: 2, offsetY: 2, blur: 3);
                if (rng.Next(5) == 0) e.Opacity(.5);
                if (rng.Next(4) == 0) e.Border("#8899AA", 1);
                if (rng.Next(6) == 0) e.Rotate(rng.Next(-15, 16));
                return e;
            }).ToArray();
            var scene = AdversarialScene(Panel("root").Size(400, 260).VStack(4).Background("#202020").Child(
                HStack(buttons[..3]).Gap(3), HStack(buttons[3..]).Gap(3),
                Text("x", "label").Width(200).Height(36).Wrap().BorderRadius(8).Background("#000022")), 480, 340, renderer);
            renderer.ReleaseRetainedFrame();
            a.Canvas.Clear(); b.Canvas.Clear();
            for (int frame = 0; frame < 10; frame++)
            {
                UiRect damage = default;
                if (frame % 3 == 0)
                {
                    var result = scene.UpdateText("label", labels[rng.Next(labels.Length)], renderer);
                    if (result.Changed && result.Damage is null) scene.Arrange(480, 340, renderer);
                    damage = result.Damage ?? default;
                }
                else if (frame % 3 == 1)
                {
                    var box = FindBox(scene, $"b{rng.Next(5)}");
                    var (x, y) = Center(box);
                    scene.MovePointer(x, y); scene.FocusNode(box.Node);
                }
                else { scene.CancelPointer(); scene.ClearFocus(); }
                Require(renderer.TryDrawUpdated(a.Canvas, scene, damage, SKColors.Transparent, out _, null, true),
                    "The deterministic adversarial scene retains its raster path.");
                b.Canvas.Clear(); reference.Draw(b.Canvas, scene);
                using var pa = a.PeekPixels(); using var pb = b.PeekPixels();
                Require(pa.GetPixelSpan().SequenceEqual(pb.GetPixelSpan()),
                    $"Seed 91474 scene {i} frame {frame}: retained raster must match the full draw.");
            }
        }
    }
}
