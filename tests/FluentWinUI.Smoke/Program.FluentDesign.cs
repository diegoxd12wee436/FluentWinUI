using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckFluentDesign()
    {
        CheckDesignIdentity();
        CheckActionFailures();
        CheckComputedState();
        CheckTextRows();
        CheckReducedToggle();
        CheckDayNight();
        Console.WriteLine("Fluent design checks passed.");
    }

    private static void CheckDesignIdentity()
    {
        var scene = new RenderScene();
        int calls = 0;
        void Save() { calls++; }
        RenderNode Node(string id) => FindBox(scene, id).Node;
        scene.Mount(VStack(
            Button("save").OnClick(Save),
            Button(text: "Guardar", click: Save, id: "save2"),
            Button("star").AutomationName("Favorito").Size(40),
            Checkbox("Acepto"), Checkbox("legacy", isChecked: true),
            Checkbox(text: "Noticias", isChecked: true, id: "news"),
            FluentElement.Checkbox(id: "old", isChecked: null, isThreeState: true)));
        scene.Arrange(480, 850);
        Require(Node("save").Text == "" && Node("save2").Text == "Guardar" && Node("star").Text == "" &&
            Node("star").AutomationName == "Favorito" && scene.Activate(Node("save2")) && calls == 1,
            "Named click overloads and legacy IDs keep their separate meanings.");
        Require(Node("Acepto").Text == "Acepto" && Node("legacy").Text == "" &&
            Node("legacy").Control?.IsChecked == true && Node("news").Text == "Noticias" &&
            Node("news").Control?.IsChecked == true && Node("old").Text == "" && Node("old").Control?.IsChecked == null,
            "Imports, names and three-state checkboxes must preserve the intended label and value.");
        bool duplicate = false;
        try { scene.Mount(VStack(Button("Open", Save), Button("Open", Save))); }
        catch (InvalidOperationException) { duplicate = true; }
        Require(duplicate, "Repeated labels need stable distinct IDs.");
        int selected = 0;
        scene.Mount(VStack(Button("Open", () => selected = 1, id: "a"), Button("Open", () => selected = 2, id: "b")));
        scene.Arrange(440, 280);
        Require(scene.FocusNode(Node("b")), "Set initial focus.");
        scene.Mount(VStack(Button("Abrir", () => selected = 20, id: "b"), Button("Abrir", () => selected = 10, id: "a")));
        scene.Arrange(440, 280);
        Require(scene.Focused == Node("b") && scene.Focused.Text == "Abrir" && scene.Activate(scene.Focused) && selected == 20,
            "Translation and sibling reordering preserve focus by ID and use the new action.");
        scene.Unmount();
        scene.Mount(VStack(Button(text: "Guardar").OnClick(Save), UI.Button("Abrir", id: "open"),
            Button("old").Text("Etiqueta"), Button(id: "image").AutomationName("Icono")));
        scene.Arrange(440, 400);
        Require(Node("Guardar").Text == "Guardar" && scene.Activate(Node("Guardar")) && calls == 2 &&
            Node("open").Text == "Abrir" && Node("old").Text == "Etiqueta" && Node("image").Text == "",
            "Explicit button labels must not change positional or named ID calls.");
        scene.Unmount();
    }

    private static void CheckComputedState()
    {
        var scene = new RenderScene();
        var first = new State<bool>(true);
        var visible = new State<bool>(true);
        var left = new State<string>("a");
        var right = new State<string>("b");
        int changes = 0;
        scene.LayoutInvalidated += () => changes++;
        void Layout() => scene.Arrange(430, 350);
        string Label() => first.Value ? left.Value : right.Value;
        scene.Mount(Panel("root").Child(Text(Label, "choice").Visible(() => visible.Value)));
        Layout();
        int previous = changes;
        right.Value = "B";
        Require(!scene.NeedsBindingPoll && changes == previous, "Only the active branch is read.");
        first.Value = false;
        Require(changes == previous + 1, "Changing the selected source invalidates once.");
        Layout();
        previous = changes;
        left.Value = "A";
        Require(changes == previous && FindBox(scene, "choice").Node.Text == "B", "The old branch disconnects.");
        visible.Value = false;
        Layout();
        Require(!HasBox(scene, "choice") && !scene.NeedsBindingPoll, "Computed visibility collapses without polling.");
        visible.Value = true;
        right.Value = "updated";
        Layout();
        Require(FindBox(scene, "choice").Node.Text == "updated", "Visibility and text reattach.");
        int count = 1;
        scene.Mount(Text(() => Label() + count).PollBindings());
        Layout();
        count++;
        Require(scene.NeedsBindingPoll && scene.RefreshBindings(), "A mixed expression can explicitly poll.");
        scene.Mount(Text(Label).Bind(first).Bind(right));
        Layout();
        Require(!scene.NeedsBindingPoll, "Explicit dependencies keep their contract.");
        scene.Unmount();
        previous = changes;
        first.Value = true;
        right.Value = "detached";
        Require(changes == previous && !scene.NeedsBindingPoll, "Unmount releases subscriptions.");
    }

    private static void CheckTextRows()
    {
        string[] names = Enumerable.Range(0, 10000).Select(i => $"Name {i}").ToArray();
        static FluentElement Row(string name) => Text(name);
        static string Key(string name) => name;
        string Label(int i) => names[i];
        FluentElement Keyed() => List("names", names, Row, 36, Key).Height(144);
        FluentElement Template() => TextList("names", names.Length, 36, Label, Text("")).Height(144);
        FluentElement Plain() => TextRows("names", names, 36).Height(144);
        using var renderer = new SkiaRenderer();
        foreach (var (kind, build) in new (string, Func<FluentElement>)[]
            { ("List", Keyed), ("TextList", Template), ("TextRows", Plain) })
            Compare(kind, build);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        void Compare(string kind, Func<FluentElement> build)
        {
            GC.KeepAlive(build());
            var trees = new FluentElement[16];
            long live = GC.GetTotalMemory(true);
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < trees.Length; i++) trees[i] = build();
            long built = GC.GetAllocatedBytesForCurrentThread() - start;
            long retained = GC.GetTotalMemory(true) - live;
            var scene = new RenderScene();
            scene.Mount(trees[0]);
            GC.KeepAlive(trees);
            void Scroll(int index)
            {
                scene.ScrollTo(scene.ScrollViewports[0].Node, index * 36);
                scene.Arrange(360, 240, renderer);
            }
            scene.Arrange(360, 240, renderer);
            var viewport = scene.ScrollViewports[0];
            Require(viewport.MaximumOffset == names.Length * 36 - 144 && scene.FocusNode(viewport.Node),
                "Uniform label lists have the same extent and one focusable viewport.");
            foreach (int index in new[] { 0, 1, 5000, 9996, 0 })
            {
                Scroll(index);
                Require(scene.Boxes.Length <= 9 && scene.Focused == viewport.Node &&
                    !scene.MoveFocus(false), "Labels remain virtualized and out of the tab order.");
                int count = 0;
                foreach (var box in scene.Boxes)
                {
                    if (box.Node == viewport.Node || box.Bounds.Bottom <= viewport.Bounds.Y ||
                        box.Bounds.Y >= viewport.Bounds.Bottom) continue;
                    Require(box.Bounds.Height == 36 && box.Node.Text == names[index + count++] &&
                        !box.Node.IsActionable, "Realized labels match the window.");
                }
                Require(count == 4, "Four complete labels are visible.");
            }
            for (int i = 1; i <= 32; i++) Scroll(i);
            start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 33; i <= 160; i++) Scroll(i);
            long scroll = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"{kind}: 16 builds {built} B, approximate retained {retained} B, 128 scrolls {scroll} B.");
            scene.Unmount();
        }
        var sample = new RenderScene();
        string[] repeated = ["A", "A", "B"];
        var snapshot = TextRows("labels", repeated, 36).Height(144);
        repeated[0] = "changed";
        sample.Mount(snapshot);
        sample.Arrange(360, 240);
        Require(FindBox(sample, "labels-0").Node.AutomationName == "A" &&
            FindBox(sample, "labels-1").Node.AutomationName == "A", "Duplicate labels retain accessible text by position.");
        sample.Mount(TextRows("labels", Array.Empty<string>(), 36).Height(144));
        sample.Arrange(360, 240);
        Require(sample.Boxes.Length == 1, "Empty snapshots evict old labels.");
        sample.Unmount();
        try { TextRows("invalid", ["a", null!], 36); throw new InvalidOperationException("Null label accepted."); }
        catch (ArgumentException) { }
    }

    private static void CheckDayNight()
    {
        using var renderer = new SkiaRenderer();
        using var sheet = new SKBitmap(1056, 384);
        using var canvas = new SKCanvas(sheet);
        canvas.Clear(new SKColor(22, 28, 44));
        for (int row = 0; row < 2; row++)
        {
            var clock = new TestClock();
            var scene = new RenderScene(clock) { Palette = FluentPalette.Dark };
            int changes = 0, notifications = 0;
            bool night = false;
            void Changed(bool value) { changes++; night = value; }
            scene.ControlValueChanged += (_, _, _) => notifications++;
            var toggle = Toggle("night").AutomationName("Modo nocturno");
            if (row == 0) toggle.DayNight();
            else toggle.DayNight(sun: "#FF9266", moon: "#FFE4AB", clouds: "#FFC8CC", stars: "#FFC880")
                .ToggleColors(on: "#402765", off: "#B9678A");
            scene.Mount(toggle.ToggleSize(108, 48, thumbInset: 5).Size(126, 60)
                .Background("#00000000").BorderRadius(30).OnChange(Changed));
            scene.Arrange(176, 96, renderer);
            var box = FindBox(scene, "night");
            var node = box.Node;
            var (x, y) = Center(box);
            Require(scene.Boxes.Length == 1 && node.AutomationName == "Modo nocturno" &&
                node.Control is { Kind: ControlKind.Toggle, IsChecked: false } &&
                !scene.NeedsBindingPoll && !scene.HasActiveAnimations, "One accessible toggle, idle by default.");
            void Frame(int column)
            {
                canvas.Save();
                canvas.Translate(column * 352 + 176 - x * 2, row * 192 + 96 - y * 2);
                canvas.Scale(2);
                renderer.Draw(canvas, scene);
                canvas.Restore();
            }
            Frame(0);
            Require(sheet.GetPixel(116, row * 192 + 96) == (row == 0 ? new SKColor(255, 201, 52) : new SKColor(255, 146, 102)),
                "The sun uses the configured disk color.");
            Require(sheet.GetPixel(232, row * 192 + 126) == (row == 0 ? SKColors.White : new SKColor(255, 200, 204)),
                "Daylight clouds use the configured foreground.");
            Require(scene.MoveFocus(false) && scene.Focused == node && !scene.MoveFocus(false) &&
                scene.ActivateFocused(FluentKey.Space) && scene.ActivateFocused(FluentKey.Space, true) &&
                changes == 1 && night && scene.HasActiveAnimations, "Space starts one transition.");
            clock.Advance(30);
            scene.AdvanceAnimations();
            Frame(1);
            float progress = scene.GetTogglePosition(node);
            Require(progress is > 0 and < 1 && node.Control?.IsChecked == true &&
                scene.ActivateFocused(FluentKey.Enter), "Enter reverses the moving thumb.");
            RequireNear(scene.GetTogglePosition(node), progress, "No jump on reversal");
            clock.Advance(150);
            scene.AdvanceAnimations();
            Require(!scene.HasActiveAnimations && !night && scene.PressPointer(x, y), "Pointer hits the track.");
            scene.ReleasePointer(x, y)?.Invoke();
            clock.Advance(150);
            scene.AdvanceAnimations();
            Require(night && changes == 3 && notifications == 3 && !scene.HasActiveAnimations &&
                scene.Focused == node && scene.GetTogglePosition(node) == 1, "Pointer changes once and settles.");
            scene.ClearFocus();
            scene.LeavePointer();
            Frame(2);
            Require(sheet.GetPixel(940, row * 192 + 96) == (row == 0 ? new SKColor(220, 229, 248) : new SKColor(255, 228, 171)),
                "The moon uses its own color.");
            Require(sheet.GetPixel(862, row * 192 + 100) == (row == 0 ? new SKColor(247, 249, 255) : new SKColor(255, 200, 128)),
                "Night stars use the configured foreground.");
            using var bitmap = new SKBitmap(352, 192);
            using var target = new SKCanvas(bitmap);
            target.Scale(2);
            void AnimateFrames(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    if (i % 10 == 0) scene.Activate(node);
                    clock.Advance(15);
                    scene.AdvanceAnimations();
                    renderer.Draw(target, scene);
                }
            }
            AnimateFrames(40);
            long start = GC.GetAllocatedBytesForCurrentThread();
            AnimateFrames(200);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"DayNight {row}: {bytes} managed bytes / 200 animated frames.");
            Require(bytes <= 1024 && !scene.HasActiveAnimations, "Day/night animation allocation budget.");
            scene.PaintMotionEnabled = false;
            Require(scene.Activate(node) && scene.GetTogglePosition(node) == 0 && !scene.HasActiveAnimations,
                "Reduced motion jumps directly to daylight.");
            scene.Unmount();
            scene.Mount(Toggle("night", true).Variant(ToggleVariant.DayNight).Enabled(false));
            scene.Arrange(176, 96, renderer);
            var disabled = FindBox(scene, "night");
            var (dx, dy) = Center(disabled);
            Require(!scene.MoveFocus(false) && !scene.PressPointer(dx, dy) && !scene.Activate(disabled.Node) &&
                disabled.Node.Control?.IsChecked == true, "Disabled day/night keeps its value and skips focus.");
            scene.Unmount();
        }
        SaveReview(sheet, "DayNight");
    }

    private static void CheckReducedToggle()
    {
        var scene = new RenderScene { PaintMotionEnabled = false };
        scene.Mount(Toggle("motion").Text("Night").Ripple(ThemeColor.Focus).Animate());
        scene.Arrange(300, 100);
        var node = FindBox(scene, "motion").Node;
        Require(scene.MoveFocus(false) && scene.ActivateFocused(FluentKey.Space) &&
            scene.GetTogglePosition(node) == 1 && !scene.HasActiveAnimations,
            "Reduced motion skips both thumb travel and ripple for a new activation.");
        scene.Unmount();
    }

    private static void CheckActionFailures()
    {
        var scene = new RenderScene();
        var failure = new InvalidOperationException("Save failed");
        var late = new TaskCompletionSource();
        int global = 0, local = 0;
        RenderNode? source = null;
        Exception? error = null;
        scene.ActionFailed += (node, ex) => { global++; source = node; error = ex; };
        Task Fail() => Task.FromException(failure);
        scene.Mount(VStack(Button("save", Fail),
            Button("observed").OnClickAsync(_ => Fail(), action => { if (action.Error != null) local++; }),
            Button("cancel", () => Task.FromCanceled(new CancellationToken(true))),
            Button("late", () => late.Task)));
        scene.Arrange(440, 430);
        RenderNode Node(string id) => FindBox(scene, id).Node;
        var save = Node("save");
        var bounds = FindBox(scene, "save").Bounds;
        float x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
        Require(scene.PressPointer(x, y), "Mouse press on async button.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(global == 1 && source == save && error == failure && scene.Focused == save,
            "Mouse release reports the original failure once.");
        global = 0;
        scene.ClearFocus();
        Require(scene.MoveFocus(false) && scene.Focused == save && scene.ActivateFocused(FluentKey.Enter) &&
            scene.ActivateFocused(FluentKey.Enter, repeat: true) &&
            global == 1 && source == save && error == failure &&
            save.AsyncAction?.Status == ActivationStatus.Failed, "One fallback event contains the original node and error.");
        global = 0;
        Require(scene.ActivateFocused(FluentKey.Space) && global == 1, "Space also reports exactly once.");
        Require(scene.Activate(Node("observed")) && local == 1 && global == 1, "A local observer has priority.");
        Require(scene.Activate(Node("cancel")) && Node("cancel").AsyncAction?.Status == ActivationStatus.Canceled &&
            global == 1, "Cancellation is silent.");
        var pending = Node("late");
        Require(scene.Activate(pending) && pending.AsyncAction?.IsRunning == true, "The late action started.");
        scene.Unmount();
        late.SetException(failure);
        Require(global == 1 && pending.AsyncAction?.Status == ActivationStatus.Canceled, "No notification after unloading.");
    }
}
