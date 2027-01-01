using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckGpuCardsAndControls()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(300, 300);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        int clicks = 0;
        var card = FluentElement.Card("card").Margin(left:24,top:24).Size(220, 70)
            .Style(element => element.Background("#0000FF")).Background("#FF0000");
        FluentElement.Button("inside").Ripple().Text("Inside").OnClick(() => clicks++).Apply(card);
        card.Apply(scene);
        FluentElement.Toggle("toggle").Text("Toggle").Variant(ToggleVariant.Outline)
            .ToggleColors("#00FF00", "#0000FF", thumb: "#FFFF00").ToggleSize(56, 22, radius: 5, thumbInset: 3)
            .Apply(scene);
        FluentElement.Slider("slider", 0, 10, 2, 0).Text("Slider").Apply(scene);
        scene.Arrange(300, 20, renderer);
        Require(!scene.HasVisibleGpuCard(), "A card outside the viewport does not request GPU.");
        scene.Arrange(300, 300, renderer);
        Require(scene.HasVisibleGpuCard(), "A visible card requests GPU.");
        var inside = scene.Boxes[1];
        var toggle = scene.Boxes[2];
        var slider = scene.Boxes[3];
        float x = inside.Bounds.X + 2;
        float y = inside.Bounds.Y + 2;

        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        int toggleY = (int)(toggle.Bounds.Y + toggle.Bounds.Height / 2);
        int trackX = (int)toggle.Bounds.Right - 9 - 56;
        Require(bitmap.GetPixel(trackX + 26, toggleY) == SKColors.Blue &&
            bitmap.GetPixel(trackX + 11, toggleY) == SKColors.Yellow, "The toggle uses the custom size and off and thumb colors.");
        Require(bitmap.GetPixel(30, 30) != SKColors.Red, "Raster shows the card fallback.");
        Require(!scene.PressPointer(x, y) && !scene.Activate(inside.Node), "Fallback excludes card input.");
        Require(scene.MoveFocus(false) && scene.Focused == toggle.Node, "Tab skips the hidden card child.");
        Require(scene.Activate(toggle.Node) && toggle.Node.Control?.Value == 1, "Keyboard activation toggles the value.");
        scene.FinishAnimations();
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(trackX + 26, toggleY) == SKColors.Lime, "Activation switches to the custom on color.");
        Require(scene.MoveFocus(false) && scene.Focused == slider.Node, "Focus moves to the slider.");
        Require(scene.SetControlValue(slider.Node, 7.1) && slider.Node.Control?.Value == 8, "Slider snaps to its step.");
        scene.PressPointer(slider.Bounds.Right - 1, slider.Bounds.Y + 2);
        Require(slider.Node.Control?.Value == 10, "Pointer input reaches the slider maximum.");
        scene.CancelPointer();

        scene.SetHardwareCardsEnabled(true);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(30, 30) == SKColors.Red, "Hardware capability enables the card paint path.");
        Require(scene.PressPointer(x, y), "Card child can be pressed with hardware enabled.");
        var ripple = scene.GetRipple(inside.Node);
        Require(ripple is { } origin && origin.X == x && origin.Y == y, "Ripple starts at pointer coordinates.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1, "Card child activates once.");
        scene.FinishAnimations();
        Require(scene.GetVisualState(scene.Boxes[0].Node).Hover == 1, "Hovering card content also elevates the card.");
        Require(!scene.HasActiveAnimations, "Control animations can return to idle.");
        CheckFractionalButton(renderer);
        CheckAsyncClick(renderer);
        CheckCheckbox(renderer);
        CheckRadioGroup(renderer);
        CheckDropdown(renderer);
        CheckTabs(renderer);
        CheckProgress(renderer);
        CheckEnabledState(renderer);
        CheckKeyboardNavigation(renderer);
        Console.WriteLine("GPU card fallback, focus, toggle, slider and ripple passed.");
    }

    private static void CheckCheckbox(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(260, 160);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        var changed = new List<bool?>();
        var transitions = new List<(double From, double To)>();
        scene.ControlValueChanged += (node, from, to) =>
        {
            if (node.Id == "three-state")
                transitions.Add((from, to));
        };
        FluentElement.Checkbox("three-state", isThreeState: true).Text("Select all")
            .Size(180, 44).OnCheckedChanged(changed.Add).Apply(scene);
        FluentElement.Checkbox("two-state", isChecked: null).Text("Two states").Size(180, 44).Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var first = FindBox(scene, "three-state");
        var three = first.Node;
        var two = FindBox(scene, "two-state").Node;
        Require(three.Control?.IsChecked == false && two.Control?.IsChecked is null && changed.Count == 0,
            "A checkbox can start unchecked or mixed without firing a change callback.");
        Require(scene.MoveFocus(reverse: false) && scene.Focused == three,
            "Tab reaches the checkbox.");

        int markX = (int)first.Bounds.X + 12;
        int markY = (int)(first.Bounds.Y + (first.Bounds.Height - 18) / 2);
        renderer.Draw(canvas, scene);
        var uncheckedPixel = bitmap.GetPixel(markX + 8, markY + 4);
        Require(scene.Activate(three) && three.Control?.IsChecked == true,
            "Keyboard activation checks the checkbox.");
        renderer.Draw(canvas, scene);
        var checkedPixel = bitmap.GetPixel(markX + 8, markY + 4);
        Require(uncheckedPixel != checkedPixel && bitmap.GetPixel(markX + 8, markY + 12).Red > 150,
            "The checked checkbox has an accent fill and a light check mark.");

        var (x, y) = Center(first);
        Require(scene.PressPointer(x, y), "Clicking the label presses the checkbox.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(three.Control?.IsChecked is null, "The next pointer activation reaches the mixed state.");
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(markX + 8, markY + 9) == SKColors.White &&
            bitmap.GetPixel(markX + 8, markY + 12) == checkedPixel, "The mixed state uses a horizontal bar.");
        scene.Palette = FluentPalette.Dark;
        renderer.Draw(canvas, scene);
        var darkAccent = scene.Palette[ThemeColor.AccentButton];
        Require(bitmap.GetPixel(markX + 8, markY + 4) == new SKColor(darkAccent.Red, darkAccent.Green, darkAccent.Blue),
            "The checkbox switches to the active theme colors without changing state.");

        Require(scene.Activate(three) && three.Control?.IsChecked == false &&
            changed.SequenceEqual(new bool?[] { true, null, false }) &&
            transitions.SequenceEqual(new[] { (0d, 1d), (1d, 2d), (2d, 0d) }),
            "Tri-state activation wraps and each change is reported once with the correct previous and current state.");
        Require(scene.Activate(two) && two.Control?.IsChecked == false &&
            scene.Activate(two) && two.Control?.IsChecked == true &&
            scene.Activate(two) && two.Control?.IsChecked == false,
            "A two-state checkbox can start mixed and then alternate between unchecked and checked.");
        Console.WriteLine("Checkbox pointer, keyboard, states, change notifications and theme painting passed.");
    }

    private static void CheckRadioGroup(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(360, 260);
        using var canvas = new SKCanvas(bitmap);
        var changes = new List<int>();
        var group = FluentElement.RadioGroup("difficulty", ["Normal", "Difícil", "Experto"], selectedIndex: 1,
            selectionChanged: changes.Add).HStack(6);
        var scene = new RenderScene();
        FluentElement.Button("before").Text("Before").Apply(scene);
        group.Apply(scene);
        FluentElement.Radio("standalone").Text("Standalone").Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var groupNode = FindBox(scene, "difficulty").Node;
        var first = FindBox(scene, "option-0");
        var second = FindBox(scene, "option-1");
        var third = FindBox(scene, "option-2");
        var standalone = FindBox(scene, "standalone").Node;
        scene.ControlValueChanged += (node, _, _) =>
        {
            if (node.RadioGroup == groupNode)
                Require(first.Node.Control!.Value + second.Node.Control!.Value + third.Node.Control!.Value == 1,
                    "Observers always see exactly one selected option during a group transition.");
        };
        Require(groupNode.SelectedRadioOption == second.Node && second.Node.RadioGroup == groupNode && changes.Count == 0,
            "The group has one initial selection and stable option ownership.");

        renderer.Draw(canvas, scene);
        var accent = scene.Palette[ThemeColor.AccentButton];
        var dot = new SKColor(accent.Red, accent.Green, accent.Blue);
        Require(bitmap.GetPixel((int)second.Bounds.X + 21, (int)(second.Bounds.Y + second.Bounds.Height / 2)) == dot &&
            bitmap.GetPixel((int)first.Bounds.X + 21, (int)(first.Bounds.Y + first.Bounds.Height / 2)) != dot,
            "Only the selected radio button paints the accent dot.");

        Require(scene.MoveFocus(reverse: false) && scene.Focused?.Id == "before" &&
            scene.MoveFocus(reverse: false) && scene.Focused == second.Node &&
            scene.MoveFocus(reverse: false) && scene.Focused == standalone &&
            scene.MoveFocus(reverse: true) && scene.Focused == second.Node,
            "Tab and Shift+Tab give the selected option the group's single tab stop.");
        Require(scene.MoveRadioFocus(reverse: false) && scene.Focused == third.Node && groupNode.SelectedRadioOption == third.Node &&
            scene.MoveRadioFocus(reverse: false) && scene.Focused == first.Node && groupNode.SelectedRadioOption == first.Node,
            "Forward arrows select the next option and wrap.");
        Require(scene.MoveRadioFocus(reverse: true) && scene.Focused == third.Node && groupNode.SelectedRadioOption == third.Node,
            "Backward arrows wrap to the last option.");
        var (x, y) = Center(second);
        Require(scene.PressPointer(x, y), "The radio label takes pointer input.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(scene.Focused == second.Node && groupNode.SelectedRadioOption == second.Node && scene.Activate(second.Node) &&
            !scene.SetControlValue(second.Node, 0) && changes.SequenceEqual(new[] { 2, 0, 2, 1 }),
            "Pointer selection replaces the previous option and repeating activation or clearing it cannot deselect the group.");
        Require(scene.Activate(standalone) && standalone.Control?.IsChecked == true && groupNode.SelectedRadioOption == second.Node,
            "An independent radio button keeps separate selection state.");

        var otherScene = new RenderScene();
        group.Apply(otherScene);
        otherScene.Arrange(360, 260, renderer);
        Require(scene.SetControlValue(third.Node, 1) && groupNode.SelectedRadioOption == third.Node &&
            FindBox(otherScene, "difficulty").Node.SelectedRadioOption?.Id == "option-1",
            "Programmatic selection preserves exclusivity and each mounted group keeps its own selection.");
        Console.WriteLine("Radio groups paint one selection, support pointer and wrapped arrows, and take one tab stop.");
    }

    private static void CheckDropdown(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        var changes = new List<int>();
        int backgroundClicks = 0;
        string[] items = ["Español", "English", "Français", "Italiano", "Português", "Deutsch",
            "Nederlands", "Polski", "Svenska", "Dansk", "Suomi", "Norsk"];
        var dropdown = FluentElement.Dropdown("language", items, selectedIndex: 10, selectionChanged: changes.Add).Text("Idioma");
        FluentElement.Panel("page").Overlay().Child(
            FluentElement.Panel("clip").Size(116, 44).Child(dropdown),
            FluentElement.Button("behind").Size(75, 44).Margin(245, 0, 0, 0).OnClick(() => backgroundClicks++)).Apply(scene);
        items[10] = "Changed outside the scene";
        scene.ArrangeBackground(320, 240, renderer);
        var trigger = FindBox(scene, "language").Node;
        Require(trigger.DisplayText == "Suomi" && trigger.Text == "Idioma" && changes.Count == 0,
            "A dropdown displays its own selected label while preserving its accessible name.");
        Require(scene.FocusNode(trigger) && scene.Activate(trigger) && scene.IsDropdownOpen(trigger),
            "Keyboard activation opens the dropdown in the top layer.");
        scene.ArrangeBackground(320, 240, renderer);
        var menu = FindBox(scene, "dropdown-menu");
        Require(menu.Bounds.Y == 44 && menu.Bounds.Bottom <= 240 && menu.Bounds.Right <= 320 && scene.Focused?.Text == "Suomi" &&
            scene.Focused?.DropdownOwner == trigger && scene.TryGetDropdownBox(trigger, out _),
            "The scrollable popup fits the viewport and reveals the selected option beyond the anchor's clip.");
        Require(!scene.Activate(FindBox(scene, "behind").Node), "The open dropdown blocks background activation.");

        Require(scene.MoveDropdownFocus(reverse: true, toEdge: true), "Home requests the first dropdown option.");
        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.Focused?.Text == "Español" && trigger.DisplayText == "Suomi" && changes.Count == 0,
            "Moving through the list does not commit a selection.");
        Require(scene.MoveDropdownFocus(reverse: false, toEdge: true), "End requests the last dropdown option.");
        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.Focused?.Text == "Norsk" && scene.Activate(scene.Focused) && !scene.IsDropdownOpen(trigger) &&
            scene.Focused == trigger && trigger.DisplayText == "Norsk" && changes.SequenceEqual(new[] { 11 }),
            "Committing with the keyboard selects the focused option once, closes the menu and restores focus.");

        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.ExpandDropdown(trigger) && !scene.ExpandDropdown(trigger), "Repeated expansion keeps a single menu.");
        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.PressPointer(265, 20), "A press outside the dropdown is consumed.");
        scene.ReleasePointer(265, 20)?.Invoke();
        Require(!scene.IsDropdownOpen(trigger) && trigger.DisplayText == "Norsk" && backgroundClicks == 0,
            "Outside dismissal leaves the selection unchanged and prevents click-through.");

        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.MoveDropdownFocus(reverse: false), "A down arrow can open a focused dropdown.");
        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.MoveDropdownFocus(reverse: true, toEdge: true), "Home scrolls back to the start.");
        scene.ArrangeBackground(320, 240, renderer);
        var (x, y) = Center(FindBox(scene, "option-1"));
        Require(scene.PressPointer(x, y), "The menu accepts a click on a visible option.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(scene.Focused == trigger && !scene.IsDropdownOpen(trigger) && trigger.DisplayText == "English" &&
            changes.SequenceEqual(new[] { 11, 1 }), "Pointer selection updates the trigger and restores focus once.");

        scene.ArrangeBackground(320, 240, renderer);
        Require(scene.ExpandDropdown(trigger) && scene.CollapseDropdown(trigger) && scene.Focused == trigger &&
            trigger.DisplayText == "English", "Explicit dismissal leaves the current value and focus intact.");

        var bottom = new RenderScene();
        FluentElement.Panel("bottom-root").Overlay().Child(
            FluentElement.Dropdown("bottom-dropdown", ["One", "Two"]).Size(110, 44).Margin(0, 190, 0, 0)).Apply(bottom);
        bottom.ArrangeBackground(320, 240, renderer);
        Require(bottom.ExpandDropdown(FindBox(bottom, "bottom-dropdown").Node), "A trigger near the bottom can open its menu.");
        bottom.ArrangeBackground(320, 240, renderer);
        RequireNear(FindBox(bottom, "dropdown-menu").Bounds.Bottom, 190,
            "A dropdown opens above its trigger when there is more space above");
        Console.WriteLine("Dropdown popup placement, scrolling, keyboard and pointer selection, and dismissal passed.");
    }

    private static void CheckTabs(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(360, 300);
        using var canvas = new SKCanvas(bitmap);
        var changes = new List<int>();
        var tabs = FluentElement.Tabs("workspace", [
            new("Vista", FluentElement.Slider("zoom", 0, 10, 1, 2)),
            new("Opciones", FluentElement.Checkbox("labels").Text("Mostrar etiquetas"))], selectionChanged: changes.Add);
        var scene = new RenderScene();
        FluentElement.Button("before-tabs").Apply(scene);
        tabs.Apply(scene);
        FluentElement.Button("after-tabs").Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);

        var owner = FindBox(scene, "workspace").Node;
        var first = FindBox(scene, "tab-0");
        var second = FindBox(scene, "tab-1");
        var slider = FindBox(scene, "zoom").Node;
        Require(owner.IsTabGroup && owner.SelectedTab == first.Node && first.Node.ChoiceGroup == owner &&
            scene.TryGetTabBox(first.Node.TabPanel!, out _) && !scene.TryGetTabBox(second.Node.TabPanel!, out _) && changes.Count == 0,
            "Only the selected tab panel participates in layout and accessibility.");

        renderer.Draw(canvas, scene);
        var accent = scene.Palette[ThemeColor.AccentButton];
        var indicator = new SKColor(accent.Red, accent.Green, accent.Blue);
        Require(bitmap.GetPixel((int)(first.Bounds.X + first.Bounds.Width / 2), (int)first.Bounds.Bottom - 2) == indicator &&
            bitmap.GetPixel((int)(second.Bounds.X + second.Bounds.Width / 2), (int)second.Bounds.Bottom - 2) != indicator,
            "The selected header has the themed indicator.");

        Require(scene.MoveFocus(reverse: false) && scene.Focused?.Id == "before-tabs" &&
            scene.MoveFocus(reverse: false) && scene.Focused == first.Node &&
            scene.MoveFocus(reverse: false) && scene.Focused == slider &&
            scene.MoveFocus(reverse: true) && scene.Focused == first.Node,
            "Tab enters on the selected header, skips other headers, and proceeds into the visible panel.");
        Require(scene.SetControlValue(slider, 7), "The first tab's slider can change before switching panels.");
        var (x, y) = Center(second);
        Require(scene.PressPointer(x, y), "Clicking another header selects its tab.");
        scene.ReleasePointer(x, y)?.Invoke();
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        Require(scene.Focused == second.Node && owner.SelectedTab == second.Node && !scene.FocusNode(slider) &&
            !scene.Activate(slider) && scene.MoveFocus(reverse: false) && scene.Focused?.Id == "labels" &&
            scene.Activate(scene.Focused), "A collapsed panel cannot take input and the newly selected panel can.");

        Require(scene.MoveFocus(reverse: true) && scene.Focused == second.Node && scene.MoveTabFocus(reverse: false),
            "Arrow navigation wraps from the last tab to the first.");
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        Require(scene.Focused == first.Node && FindBox(scene, "zoom").Node == slider && slider.Control?.Value == 7,
            "Returning to the first tab restores its existing control and value.");
        Require(scene.MoveTabFocus(reverse: false, toEdge: true), "End moves to the last tab.");
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        Require(FindBox(scene, "labels").Node.Control?.IsChecked == true && scene.MoveTabFocus(reverse: true, toEdge: true),
            "The second panel also retains its state and Home returns to the first tab.");
        Require(changes.SequenceEqual(new[] { 1, 0, 1, 0 }), "Each distinct selection is reported exactly once.");

        var other = new RenderScene();
        tabs.Apply(other);
        other.Arrange(360, 300, renderer);
        Require(FindBox(other, "zoom").Node.Control?.Value == 2,
            "A second mount gets its own tab selection and panel control state.");
        Console.WriteLine("Tabs show one panel, preserve state, paint selection and support pointer and keyboard navigation.");
    }

    private static void CheckProgress(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(240, 200);
        using var canvas = new SKCanvas(bitmap);
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        double? value = .5;
        int reads = 0;
        FluentElement.ProgressBar("bar").Margin(left:24,top:24).Text("Progress").Width(160).Progress(() => { reads++; return value; }).Apply(scene);
        FluentElement.ProgressRing("ring", .25).Margin(left:24).Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var bar = FindBox(scene, "bar");
        var ring = FindBox(scene, "ring");
        var accent = scene.Palette[ThemeColor.AccentButton];
        var fill = new SKColor(accent.Red, accent.Green, accent.Blue);
        int x = (int)bar.Bounds.X;
        int y = (int)(bar.Bounds.Y + bar.Bounds.Height / 2);
        int ringX = (int)(ring.Bounds.X + ring.Bounds.Width / 2);
        int ringY = (int)(ring.Bounds.Y + ring.Bounds.Height / 2);
        renderer.Draw(canvas, scene);
        Require(reads == 1 && bar.Node.Control?.ProgressValue == .5 && !scene.HasActiveAnimations &&
            bitmap.GetPixel(x + 24, y) == fill && bitmap.GetPixel(x + 120, y) != fill,
            "The bar reads once per frame and fills half its track without scheduling animation.");
        Require(bitmap.GetPixel(ringX + 9, ringY - 11) == fill && bitmap.GetPixel(ringX - 9, ringY - 11) != fill,
            "The quarter ring fills only its first quadrant.");
        Require(scene.TryGetProgressBox(bar.Node, out _) && !scene.MoveFocus(reverse: false) &&
            !scene.SetControlValue(bar.Node, 1), "Progress is discoverable without becoming a tab stop or editable control.");

        value = null;
        renderer.Draw(canvas, scene);
        Require(scene.HasActiveAnimations && bitmap.GetPixel(x + 24, y) == fill, "An indeterminate bar begins moving.");
        clock.Advance(600);
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(x + 24, y) != fill && bitmap.GetPixel(x + 136, y) == fill,
            "After half a cycle the indeterminate segment has moved to the other end.");
        scene.PaintMotionEnabled = false;
        renderer.Draw(canvas, scene);
        Require(!scene.HasActiveAnimations && bitmap.GetPixel(x + 24, y) == fill,
            "With animation disabled the indeterminate segment stays visible and still.");

        scene.PaintMotionEnabled = true;
        value = 2;
        renderer.Draw(canvas, scene);
        Require(bar.Node.Control?.ProgressValue == 1 && !scene.HasActiveAnimations && bitmap.GetPixel(x + 136, y) == fill,
            "Returning to a determinate value clamps to full progress and stops the animation.");
        int lastReads = reads;
        scene.Arrange(bitmap.Width, 12, renderer);
        renderer.Draw(canvas, scene);
        Require(!scene.HasActiveAnimations && reads == lastReads, "An offscreen progress binding does not run or request frames.");

        var spinning = new RenderScene(clock);
        FluentElement.ProgressRing("spinner").Margin(24).Apply(spinning);
        spinning.Arrange(bitmap.Width, bitmap.Height, renderer);
        renderer.Draw(canvas, spinning);
        Require(spinning.HasActiveAnimations && bitmap.GetPixel(ringX + 9, 40 - 11) == fill,
            "A visible indeterminate ring starts in its first quadrant.");
        clock.Advance(600);
        renderer.Draw(canvas, spinning);
        Require(bitmap.GetPixel(ringX + 9, 40 - 11) != fill && bitmap.GetPixel(ringX - 9, 40 + 11) == fill,
            "The ring rotates as the clock advances.");
        Console.WriteLine("Progress bar and ring paint determinate values, animate only when visible, and honor reduced motion.");
    }

    private static void CheckEnabledState(SkiaRenderer renderer)
    {
        using var bitmap = new SKBitmap(320, 260);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        bool canEdit = true;
        int clicks = 0;
        int changes = 0;
        var pointer = new List<ElementPointerEventKind>();
        scene.EnabledStateChanged += (_, _) => changes++;
        FluentElement.Button("disabled").Text("Disabled").Size(125, 40).Background("#FF0000").Hover(bg: "#00FF00")
            .Enabled(false).OnClick(() => clicks++).Apply(scene);
        FluentElement.Panel("editor-group").Enabled(() => canEdit).Child(
            FluentElement.Toggle("edit").Enabled(true).Text("Edit").OnPointer(e => pointer.Add(e.Kind)).OnClick(() => clicks++),
            FluentElement.Dropdown("levels", ["One", "Two"])).Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var disabled = FindBox(scene, "disabled");
        var edit = FindBox(scene, "edit");
        var dropdown = FindBox(scene, "levels").Node;
        Require(!disabled.IsEnabled && scene.TryGetButtonBox(disabled.Node, out _) &&
            !scene.TryGetInteractiveBox(disabled.Node, out _) && !scene.FocusNode(disabled.Node),
            "A disabled button remains visible and discoverable but cannot take focus or activation.");
        var (x, y) = Center(disabled);
        scene.MovePointer(x, y);
        Require(scene.Hovered is null && !scene.PressPointer(x, y) && !scene.Activate(disabled.Node),
            "Disabled elements ignore hover, clicks and keyboard activation.");
        renderer.Draw(canvas, scene);
        var buttonColor = scene.Palette[ThemeColor.Button];
        Require(bitmap.GetPixel((int)disabled.Bounds.X + 6, (int)disabled.Bounds.Y + 8) ==
            new SKColor(buttonColor.Red, buttonColor.Green, buttonColor.Blue), "A disabled button uses the muted palette.");

        Require(scene.MoveFocus(reverse: false) && scene.Focused == edit.Node, "Tab skips the disabled button.");
        (x, y) = Center(edit);
        Require(scene.PressPointer(x, y), "The enabled toggle captures pointer input.");
        canEdit = false;
        Require(scene.RefreshEnabled() && !scene.RefreshEnabled(), "Only changes in effective enabled state raise notifications.");
        Require(scene.Focused is null && scene.Hovered is null && scene.Pressed is null &&
            pointer.Contains(ElementPointerEventKind.Canceled), "Disabling a container clears focus and cancels its child's capture.");
        Require(scene.ReleasePointer(x, y) is null && !scene.SetControlValue(edit.Node, 1) && clicks == 0 &&
            FindBox(scene, "edit").Bounds == edit.Bounds && !scene.IsEnabled(edit.Node),
            "An explicitly enabled child inherits a disabled parent without changing geometry.");

        canEdit = true;
        Require(scene.RefreshEnabled() && scene.FocusNode(edit.Node) && scene.Activate(edit.Node) && clicks == 1,
            "Reenabling restores input using the same control instance.");
        Require(scene.ExpandDropdown(dropdown), "The enabled dropdown can open.");
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        canEdit = false;
        Require(scene.RefreshEnabled() && !scene.IsDropdownOpen(dropdown) && changes == 4,
            "Disabling the trigger closes its dropdown and the enabled-state event fires once per change.");
        Console.WriteLine("Enabled state inheritance, muted paint, pointer cancellation, focus, activation and dropdown dismissal passed.");
    }

    private static void CheckKeyboardNavigation(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        int actionCount = 0;
        int automaticIndex = -1;
        FluentElement.Panel("keyboard-layout").Overlay().Child(
            FluentElement.Button("current").Size(40, 32).TabIndex(2)
                .OnKey(FluentKey.Enter, () => actionCount++).OnKey(FluentKey.Right, () => actionCount++),
            FluentElement.Button("diagonal").Size(40, 32).Margin(48, 44, 0, 0).TabIndex(1),
            FluentElement.Button("off-tab").Size(40, 32).Margin(50, 0, 0, 0).TabIndex(() => automaticIndex),
            FluentElement.Button("blocked").Size(40, 32).Margin(95, 0, 0, 0).Enabled(false),
            FluentElement.Button("same-row").Size(40, 32).Margin(144, 0, 0, 0).TabIndex(2),
            FluentElement.Button("out-of-view").Size(40, 32).Margin(420, 0, 0, 0)).Apply(scene);
        scene.ArrangeBackground(320, 180, renderer);
        var origin = FindBox(scene, "current").Node;
        var diagonal = FindBox(scene, "diagonal").Node;
        var row = FindBox(scene, "same-row").Node;
        Require(scene.MoveFocus(reverse: false) && scene.Focused == diagonal &&
            scene.MoveFocus(reverse: false) && scene.Focused == origin && scene.MoveFocus(reverse: false) && scene.Focused == row &&
            !scene.MoveFocus(reverse: false), "Tab sorts by index with layout order as the tiebreaker and skips unavailable elements.");
        Require(scene.MoveFocus(reverse: true) && scene.Focused == origin, "Shift+Tab reverses the same order.");
        Require(scene.HandleKey(FluentKey.Enter) && scene.HandleKey(FluentKey.Enter, repeat: true) && actionCount == 1 &&
            scene.HandleKey(FluentKey.Right, repeat: true) && actionCount == 2 && !scene.HandleKey(FluentKey.Escape),
            "Handlers are scoped to focus and repeated activation keys are consumed without repeating the action.");
        Require(scene.MoveFocus(FluentKey.Right) && scene.Focused == row && !scene.MoveFocus(FluentKey.Right),
            "Right prefers an aligned element and ignores disabled, clipped and non-tab-stop candidates.");
        Require(scene.MoveFocus(FluentKey.Left) && scene.Focused == origin &&
            scene.MoveFocus(FluentKey.Down) && scene.Focused == diagonal,
            "Left and Down move focus using the arranged positions.");

        automaticIndex = 0;
        scene.ClearFocus();
        Require(scene.MoveFocus(reverse: false) && scene.Focused?.Id == "off-tab",
            "A tab-order predicate is reevaluated on navigation without needing layout.");

        var strip = new RenderScene();
        int selected = 1;
        FluentElement.Panel("journal").CenteredStrip(() => selected, itemWidthRatio: .7, gap: 12).Height(40).Child(
            Card(0), Card(1), Card(2)).Apply(strip);
        strip.Arrange(220, 140, renderer);
        Require(strip.MoveFocus(reverse: false) && strip.Focused?.Id == "card-1" && !strip.MoveFocus(reverse: false),
            "Only the centered journal card is in the Tab order.");
        Require(strip.HandleKey(FluentKey.Right) && strip.Focused?.Id == "card-2",
            "A card's right-arrow handler can center and focus another card even when it was clipped.");
        Require(strip.HandleKey(FluentKey.Right) && strip.Focused?.Id == "card-0",
            "The strip wraps while keeping the visible card and focus in sync.");
        Console.WriteLine("Tab order, key handlers, spatial navigation and focused journal cards passed.");

        FluentElement Card(int index) => FluentElement.Button($"card-{index}").Height(40)
            .TabIndex(() => selected == index ? 0 : -1).OnKey(FluentKey.Right, () =>
            {
                selected = (index + 1) % 3;
                strip.Arrange(220, 140, renderer);
                strip.FocusNode(FindBox(strip, $"card-{selected}").Node);
            });
    }

    private static void CheckAsyncClick(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        var pending = new TaskCompletionSource();
        int opens = 0;
        FluentElement.Button("prepare").Text("Preparar partida").OnClickAsync(() =>
        {
            opens++;
            return pending.Task;
        }).Apply(scene);
        scene.Arrange(300, 170, renderer);
        var box = scene.Boxes[0];
        var (x, y) = Center(box);

        Click();
        Click();
        scene.Activate(box.Node);
        Require(opens == 1, "A double click and another activation start only one pending dialog.");

        pending.SetResult();
        Require(opens == 1, "The second click is discarded instead of running after the dialog closes.");
        pending = new TaskCompletionSource();
        Click();
        Require(opens == 2, "A click can reopen the dialog after it closes.");
        pending.SetCanceled();
        pending = new TaskCompletionSource();
        scene.Activate(box.Node);
        Require(opens == 3, "Cancellation allows the button to be activated again.");
        pending.SetResult();
        Console.WriteLine("Async button double click, reactivation, and cancellation passed.");
        CheckActionLifetime(renderer);

        void Click()
        {
            Require(scene.PressPointer(x, y), "The async button takes pointer input.");
            scene.ReleasePointer(x, y)?.Invoke();
        }
    }

    private static void CheckActionLifetime(SkiaRenderer renderer)
    {
        var field = FluentElement.TextBox("name", "Nombre").Tooltip("Ayuda").Placeholder("Nombre")
            .Tooltip("Editar nombre").ReadOnly(false);
        field.Text = "Edición 日 🧭";
        var scene = new RenderScene();
        var pending = new TaskCompletionSource();
        int calls = 0, updates = 0;
        CancellationToken token = default;
        var root = FluentElement.Panel("root").Child(field,
            FluentElement.Button("save").Text("Guardar").OnClickAsync(ct =>
            {
                calls++;
                token = ct;
                return pending.Task;
            }, _ => updates++));
        scene.Mount(root);
        scene.Arrange(400, 260, renderer);
        var button = FindBox(scene, "save");
        var action = button.Node.AsyncAction!;
        var first = action.InvokeAsync();
        scene.Activate(button.Node);
        Require(calls == 1 && action.IsRunning && !action.InvokeAsync().Result, "Only one submit can be pending.");
        pending.SetException(new InvalidOperationException("save"));
        Require(!first.Result && action.Error?.Message == "save" && !action.IsRunning, "Failure is observable.");
        pending = new();
        var retry = action.InvokeAsync();
        action.Cancel();
        Require(token.IsCancellationRequested, "The operation receives cancellation.");
        pending.SetResult();
        Require(!retry.Result && action.Status == ActivationStatus.Canceled && field.Text == "Edición 日 🧭", "Cancel retains edits.");
        Require(action.InvokeAsync().Result && action.Error == null && calls == 3, "A manual retry succeeds.");
        pending = new();
        var late = action.InvokeAsync();
        int beforeClose = updates;
        scene.Unmount();
        Require(token.IsCancellationRequested && !action.InvokeAsync().Result && scene.Boxes.Length == 0, "Unmount closes the action.");
        pending.SetResult();
        Require(!late.Result && updates == beforeClose, "A late completion cannot publish to the detached view.");
        scene.Mount(root);
        scene.Mount(root);
        scene.Arrange(400, 260, renderer);
        var next = FindBox(scene, "save");
        Require(scene.Boxes.Length == 3 && button.Bounds == next.Bounds && next.Node.AsyncAction != action &&
            next.Node.AsyncAction!.InvokeAsync().Result && calls == 5, "Mount replaces nodes and isolates action state.");
        bool rejected = false;
        try { scene.Mount(FluentElement.TextBox("bad", "Bad").AsButton()); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected && scene.Boxes.Length == 3, "A native field cannot become a button.");
    }

    private static void CheckFractionalButton(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        int clicks = 0;
        var button = FluentElement.Button("fractional").Text("Guardar").Size(139.5, 44.5).Padding(2.5, 1.25)
            .FontSize(14.5).Border("#8DC4FF", .75).BorderRadius(5.5).Hover(scale: 1.05)
            .Animate(AnimationCurve.CubicBezier(.42, 0, .58, 1)).OnClick(() => clicks++);
        button.Apply(scene);
        scene.Arrange(300, 170, renderer);
        var box = scene.Boxes[0];
        Require(box.Bounds.Width == 139.5 && box.Node.Style.Radius == 5.5 &&
            Math.Abs(box.Node.Style.HoverScale - 1.05) < .000001,
            "Ordinary decimal literals reach layout, styling and hover scale.");

        var (x, y) = Center(box);
        Require(scene.PressPointer(x, y), "The button with fractional styles takes pointer input.");
        scene.ReleasePointer(x, y)?.Invoke();
        scene.ClearFocus();
        Require(scene.MoveFocus(false) && scene.Focused == box.Node && scene.Activate(box.Node) && clicks == 2,
            "The same button can be activated by pointer and through keyboard focus.");

        foreach (double scale in new[] { double.NaN, double.PositiveInfinity, 1e100, 1e-300, 0, -1 })
        {
            try
            {
                button.Hover(scale: scale);
                throw new InvalidOperationException($"Invalid hover scale was accepted: {scale}.");
            }
            catch (ArgumentOutOfRangeException error) when (error.ParamName == "scale")
            {
                // Invalid values must be rejected before reaching the renderer.
            }
        }
    }
}
