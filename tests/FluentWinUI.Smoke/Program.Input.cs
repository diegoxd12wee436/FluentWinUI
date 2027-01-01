using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckInputReuse()
    {
        CheckInputControlReentry();
        Require(InputTrace() == InputTrace(rebuild: true),
            "Cached navigation, hover, capture and gestures match a fresh scene rebuilt before each step.");
        var scene = new RenderScene();
        bool enabled = true, collapsed = false;
        FluentElement.Panel("row").Size(260, 40).HStack(0).Child(
            FluentElement.Button("a").Size(40, 32).TabIndex(1),
            FluentElement.Button("skip").Size(40, 32).TabIndex(-1),
            FluentElement.Button("b").Size(40, 32).Enabled(() => enabled)
                .Visibility(() => collapsed ? ElementVisibility.Collapsed : ElementVisibility.Visible),
            FluentElement.Button("c").Size(40, 32).TabIndex(1)).Apply(scene);
        scene.Arrange(340, 150);
        Require(scene.MoveFocus(false) && scene.Focused?.Id == "b" &&
            scene.MoveFocus(false) && scene.Focused?.Id == "a" &&
            scene.MoveFocus(FluentKey.Right) && scene.Focused?.Id == "b", "Tab and spatial orders differ.");
        enabled = false;
        Require(scene.RefreshEnabled() && scene.Focused == null && scene.MoveFocus(false) && scene.Focused?.Id == "a" &&
            scene.MoveFocus(FluentKey.Right) && scene.Focused?.Id == "c", "Disabled stops leave both orders.");
        enabled = true;
        scene.RefreshEnabled();
        scene.ClearFocus();
        Require(scene.MoveFocus(false) && scene.Focused?.Id == "b", "Re-enabled stop returns without layout.");
        collapsed = true;
        scene.Arrange(340, 150);
        Require(scene.MoveFocus(false) && scene.Focused?.Id == "a", "Collapsed stop leaves the order.");
        scene.ShowPopup(FluentElement.Button("modal").Size(42, 30));
        scene.Arrange(340, 150);
        Require(scene.MoveFocus(true) && scene.Focused?.Id == "modal" && scene.DismissPopup() &&
            scene.MoveFocus(false) && scene.Focused?.Id == "c", "Popup focus wraps and dismissal restores the prior order.");

        var overlay = new RenderScene();
        bool contains = false, active = true;
        var stack = FluentElement.Panel("layers").Overlay().Size(100, 48);
        stack.Child(FluentElement.Button("base").Size(150, 48).Cursor(CursorKind.Hand));
        for (int i = 0; i < 145; i++) stack.Child(FluentElement.Design($"f{i}").Size(1, 1));
        stack.Child(FluentElement.Button("cover").Size(100, 48).HitTest(_ => contains)
            .Enabled(() => active).Tooltip("cover").Cursor(CursorKind.IBeam)).Apply(overlay);
        overlay.Arrange(320, 150);
        overlay.MovePointer(60, 40);
        overlay.MovePointer(61, 40);
        Require(overlay.Hovered?.Id == "base" && overlay.PointerCursor == CursorKind.Hand,
            "Custom holes pass through indexed layers.");
        contains = true;
        overlay.MovePointer(61, 40);
        Require(overlay.Hovered?.Id == "cover" && overlay.PointerCursor == CursorKind.IBeam &&
            overlay.TooltipDelayRemaining.HasValue, "Predicates, cursors and tooltip targets stay live.");
        active = false;
        overlay.RefreshEnabled();
        Require(overlay.Hovered == null, "Disabled foreground blocks the underlying hit.");
        overlay.MovePointer(128, 40);
        Require(overlay.Hovered == null, "Clipped children do not receive pointer events.");

        var list = new RenderScene();
        FluentElement.VirtualTextList("items", 10000, 24, i => $"Item {i}", FluentElement.Button("item"))
            .Height(96).Apply(list);
        list.Arrange(300, 160);
        var old = FindBox(list, "item-0").Node;
        list.FocusNode(old);
        list.MoveFocus(false);
        list.MoveFocus(FluentKey.Down);
        list.ScrollTo(list.ScrollViewports[0].Node, 24000);
        list.Arrange(300, 160);
        list.MovePointer(16, 6);
        Require(list.Hovered?.Id == "item-1000" && old.Id == "item-0" && !list.FocusNode(old) &&
            list.FocusNode(list.Hovered) && list.MoveFocus(false) && list.Focused?.Id == "item-1001",
            "Scrolling rebuilds the order without rebinding identity.");

        using var renderer = new SkiaRenderer();
        var local = new RenderScene();
        var line = FluentElement.Panel("line").Size(600, 40).HStack(0);
        for (int i = 0; i < 130; i++) line.Child(FluentElement.Design($"n{i}").Size(1, 16));
        line.Child(FluentElement.Design("label").Text("i").Height(28),
            FluentElement.Button("next").Size(42, 28), FluentElement.Spacer("fill")).Apply(local);
        local.Arrange(660, 110, renderer);
        local.MovePointer(30, 30);
        local.MovePointer(31, 30);
        // Local panel updates require an idle pointer, but LeavePointer keeps the geometry.
        local.LeavePointer();
        var update = local.UpdateText("label", "A much wider label than before", renderer);
        var (x, y) = Center(FindBox(local, "next"));
        local.MovePointer(x, y);
        Require(update.Damage.HasValue && local.Hovered?.Id == "next", "Local reflow invalidates indexed geometry.");
        CheckFocusPixels(false);
        CheckFocusPixels(true);
        Console.WriteLine("Input order, indexed hits, virtual identity, reflow and focus pixels passed.");
    }

    private static void CheckInputControlReentry()
    {
        var failures = new List<string>();
        void Check(bool result, string message) { if (!result) failures.Add(message); }

        // A validator registered before UI Automation can synchronously correct a value.
        // Late subscribers and Fluent callbacks must never overwrite the corrected state.
        foreach (bool returnToSameValue in new[] { false, true })
        {
            var scene = new RenderScene();
            List<double> local = [], later = [];
            FluentElement.ValueSlider("volume", 10).OnChange(local.Add).Size(120, 36).Apply(scene);
            scene.Arrange(260, 170);
            var slider = FindBox(scene, "volume").Node;
            bool first = true;
            scene.ControlValueChanged += (_, _, current) =>
            {
                if (current != 70 || !first) return;
                first = false;
                scene.SetControlValue(slider, 30);
                if (returnToSameValue) scene.SetControlValue(slider, 70);
            };
            scene.ControlValueChanged += (_, _, current) => later.Add(current);
            scene.SetControlValue(slider, 70);
            double[] expected = returnToSameValue ? [30, 70] : [30];
            Check(local.SequenceEqual(expected) && later.SequenceEqual(expected) &&
                slider.Control!.Value == expected[^1],
                $"Slider ABA={returnToSameValue}: local [{string.Join(',', local)}], observer [{string.Join(',', later)}].");
        }
        // A nested edit to another slider must not swallow this slider's notification.
        {
            var scene = new RenderScene();
            var calls = new List<string>();
            FluentElement.Panel("root").VStack(2).Child(
                FluentElement.ValueSlider("source", 0).OnChange(_ => calls.Add("source")).Size(100, 28),
                FluentElement.ValueSlider("other", 0).OnChange(_ => calls.Add("other")).Size(100, 28)).Apply(scene);
            scene.Arrange(260, 170);
            var source = FindBox(scene, "source").Node;
            var other = FindBox(scene, "other").Node;
            scene.ControlValueChanged += (n, _, _) => { if (n == source) scene.SetControlValue(other, 20); };
            scene.SetControlValue(source, 40);
            Check(calls.SequenceEqual(["other", "source"]), "Independent controls lost their callbacks.");
        }
        // A nested layout may keep this node but move it to a different slot.
        {
            var scene = new RenderScene();
            bool hide = false;
            int local = 0, later = 0;
            FluentElement.Panel("root").VStack(1).Child(
                FluentElement.Panel("heading").Size(100, 20)
                    .Visibility(() => hide ? ElementVisibility.Collapsed : ElementVisibility.Visible),
                FluentElement.ValueSlider("gain", 0).Size(100, 24).OnChange(_ => local++)).Apply(scene);
            scene.Arrange(260, 170);
            var n = FindBox(scene, "gain").Node;
            scene.ControlValueChanged += (_, _, _) => { hide = true; scene.Arrange(260, 170); };
            scene.ControlValueChanged += (_, _, _) => later++;
            scene.SetControlValue(n, 75);
            Check(local == 1 && later == 1 && n.Control!.Value == 75, "A layout-only move lost a live notification.");
        }
        // Redirecting a radio selection while the previous option is being deselected
        // must not emit a later, false 'selected' announcement for the intermediate option.
        {
            var scene = new RenderScene();
            List<int> callbacks = [];
            List<string> late = [];
            FluentElement.RadioGroup("pick", ["A", "B", "C"], selectionChanged: callbacks.Add).Apply(scene);
            scene.Arrange(320, 310);
            var a = FindBox(scene, "option-0").Node;
            var b = FindBox(scene, "option-1").Node;
            var c = FindBox(scene, "option-2").Node;
            scene.ControlValueChanged += (node, _, current) => { if (node == a && current == 0) scene.Activate(c); };
            scene.ControlValueChanged += (node, _, current) => late.Add($"{node.Id}:{current}");
            scene.Activate(b);
            Check(c.Control!.IsChecked == true && callbacks.SequenceEqual([2]) &&
                late.Count(e => e == "option-0:0") == 1 && late.Count(e => e == "option-2:1") == 1 && !late.Contains("option-1:1"),
                $"Radio: selection callbacks [{string.Join(',', callbacks)}], observer [{string.Join(',', late)}].");
        }
        // Closing the popup is user-observable. A handler can disable the trigger,
        // replace the page, or open a different modal before the option click returns.
        foreach (string consequence in new[] { "disabled", "recomposed", "new modal" })
        {
            var scene = new RenderScene();
            bool enabled = true;
            int calls = 0, changes = 0;
            FluentElement.Dropdown("menu", ["A", "B"], selectionChanged: _ => calls++)
                .Enabled(() => enabled).Size(150, 36).Apply(scene);
            scene.Arrange(320, 310);
            var owner = FindBox(scene, "menu").Node;
            scene.ExpandDropdown(owner);
            scene.Arrange(320, 310);
            var option = FindBox(scene, "option-1").Node;
            scene.ControlValueChanged += (node, _, _) => { if (node == owner) changes++; };
            scene.PopupChanged += (_, _) =>
            {
                if (scene.IsPopupOpen) return;
                if (consequence == "disabled") { enabled = false; scene.RefreshEnabled(); }
                else if (consequence == "recomposed") { scene.ReplaceComposition(new RenderScene()); scene.Arrange(320, 310); }
                else { scene.ShowPopup(FluentElement.Button("new-modal").Size(100, 32)); scene.Arrange(320, 310); }
            };
            scene.Activate(option);
            Check(owner.Control!.Value == 0 && calls == 0 && changes == 0,
                $"Dropdown after {consequence}: old value {owner.Control.Value}, callbacks {calls}, events {changes}.");
        }
        Require(failures.Count == 0, string.Join(Environment.NewLine, failures));
        Console.WriteLine("Control reentry: live slider/ABA, independent observers, redirected choices and invalid dropdown owners passed.");
    }

    private static void CheckFocusPixels(bool layered)
    {
        using var fast = new SkiaRenderer();
        using var full = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(640, 320));
        using var expected = SKSurface.Create(new SKImageInfo(640, 320));
        var scene = new RenderScene();
        FluentElement.Panel("row").Size(260, 52).HStack(5).Child(
            FluentElement.Button("a").Size(58, 36).Text("A").BorderRadius(9),
            FluentElement.Button("b").Size(59, 37).Text("B").Opacity(layered ? .7 : 1),
            FluentElement.Button("c").Size(60, 34).Text("C").Translate(layered ? 3.25 : 0, layered ? 2.5 : 0).Rotate(layered ? 5 : 0)).Apply(scene);
        scene.Arrange(320, 160, fast);
        foreach (bool preserve in new[] { false, true })
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            foreach (var surface in new[] { actual, expected })
            {
                surface.Canvas.ResetMatrix();
                surface.Canvas.Scale(scale);
            }
            foreach (string id in new[] { "", "a", "b", "c", "a", "" })
            {
                if (id == "") scene.ClearFocus();
                else Require(scene.FocusNode(FindBox(scene, id).Node), "Focus target available.");
                if (!preserve) actual.Canvas.Clear(SKColors.Magenta);
                Require(fast.TryDrawUpdated(actual.Canvas, scene, default, SKColors.White, out _, null, preserve),
                    "Focus borders support retained updates.");
                expected.Canvas.Clear(SKColors.White);
                full.Draw(expected.Canvas, scene);
                using var a = actual.PeekPixels();
                using var b = expected.PeekPixels();
                Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()), $"Focus pixels differ at {scale}, {id}, layered={layered}.");
            }
        }
    }
}
