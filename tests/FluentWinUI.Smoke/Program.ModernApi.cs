using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckModernApi()
    {
        using var renderer = new SkiaRenderer();
        CheckState(renderer);
        CheckTypedControls(renderer);
        CheckKeyedRows(renderer);
        CheckPaletteEffects(renderer);
        Console.WriteLine("Modern API state, carousel, typed controls, keyed rows and themed effects passed.");
    }

    private static void CheckState(SkiaRenderer renderer)
    {
        var index = new State<int>(0);
        var offset = new State<double>(0);
        var visible = new State<bool>(true);
        var label = new State<string>("Ready");
        var scene = new RenderScene();
        int changes = 0;
        scene.LayoutInvalidated += () => changes++;
        var root = Panel("root").Child(
            Panel("strip").Carousel(index, offset).Height(50).Child(
                Button("a"), Button("b"), Button("c")),
            UI.Text(() => $"Index {index.Value}", id: "status").Bind(index).Bind(index),
            UI.Text(label, id: "message").Visible(visible),
            Panel("frame").Size(100).Overlay().Child(Panel("center").Size(20).Center()));
        scene.Mount(root);
        void Arrange() => scene.Arrange(500, 500, renderer);
        Arrange();
        var frame = FindBox(scene, "frame").Bounds;
        Require(FindBox(scene, "center").Bounds == new UiRect(frame.X + 40, frame.Y + 40, 20, 20),
            "Center aligns both axes in the available cell.");
        var middle = Center(FindBox(scene, "a")).X;
        index.Value = 1;
        index.Value = 1;
        offset.Value = 12;
        visible.Value = false;
        Require(changes == 3 && !scene.NeedsBindingPoll, "State changes notify once per scene without polling.");
        Arrange();
        RequireNear(Center(FindBox(scene, "b")).X, middle + 12, "Carousel follows both selection and offset");
        Require(!HasBox(scene, "message") && FindBox(scene, "status").Node.Text == "Index 1",
            "Bound visibility releases space and bound text updates.");
        label.Value = "Again";
        visible.Value = true;
        Arrange();
        Require(FindBox(scene, "message").Node.Text == "Again", "A collapsed binding can become visible.");
        scene.SetActionsAttached(false);
        int detached = changes;
        index.Value = 2;
        Require(changes == detached, "Unloading removes subscriptions.");
        scene.SetActionsAttached(true);
        Arrange();
        index.Value = 0;
        Require(changes == detached + 1, "Reloading restores subscriptions.");

        int selected = 0;
        bool show = true;
        scene.Mount(Panel("plain").Carousel(() => selected).Height(50)
            .Child(UI.Text(() => selected.ToString(), "first"), UI.Text("Next", "second").Visible(() => show)));
        Arrange();
        int replaced = changes;
        index.Value = 2;
        Require(changes == replaced && scene.NeedsBindingPoll && !scene.RefreshBindings(),
            "Replacing the composition drops the old sources and stable delegates do not invalidate.");
        selected = 1;
        Require(scene.RefreshBindings() && changes == replaced + 1, "Delegate changes request layout.");
        Arrange();
        RequireNear(Center(FindBox(scene, "second")).X, middle, "Plain selection is sampled on the next layout");
        Require(FindBox(scene, "first").Node.Text == "1", "A text delegate refreshes without a new composition.");
        show = false;
        Require(scene.RefreshBindings(), "Delegate visibility is observable.");
        Arrange();
        Require(!HasBox(scene, "second"), "Visible(false) collapses the child.");
        int selections = 0, offsets = 0;
        show = true;
        scene.Mount(Panel("mixed").Carousel(() => { selections++; return selected; },
            () => { offsets++; return 0; }).Visible(visible).Child(
                UI.Text(label, "mixed-label").Visible(() => show), UI.Text("Next")));
        Arrange();
        Require(selections == 1 && offsets == 1, "Carousel samples each delegate once per layout.");
        show = false;
        Require(scene.RefreshBindings(), "An observable property must not disable unrelated delegates.");
        Arrange();
        Require(!HasBox(scene, "mixed-label"), "Mixed visibility and text sources update independently.");
        scene.Mount(UI.Text(label).Text("Fixed").Visible(visible).Visible(true)
            .Carousel(index, offset).CenteredStrip(() => 0));
        Arrange();
        replaced = changes;
        label.Value = "Unused";
        visible.Value = false;
        index.Value++;
        offset.Value++;
        Require(changes == replaced && !scene.NeedsBindingPoll, "Overwritten properties release their sources.");
        scene.SetActionsAttached(false);
        scene.Mount(UI.Text(label).Visible(() => true));
        Arrange();
        label.Value = "Detached";
        Require(changes == replaced && !scene.NeedsBindingPoll, "Recomposition preserves a detached host.");
        scene.SetActionsAttached(true);
        Arrange();
        label.Value = "Attached";
        Require(changes == replaced + 1 && scene.NeedsBindingPoll, "Reattachment observes the new composition.");
        scene.Unmount();
        Require(!scene.NeedsBindingPoll, "Unmount releases sampled delegates.");
    }

    private static void CheckTypedControls(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        bool toggled = false, selected = false;
        bool? check = false;
        double slider = 0;
        int tab = -1, choice = -1, radio = -1;
        string edited = "";
        var field = TextBox("edit", "Edit").Bg(ThemeColor.Surface).Color(ThemeColor.Text)
            .Border(ThemeColor.Text).Round(6).Visible(true).Font(size: 18).OnChange(value => edited = value);
        field.Text = "Ana";
        var pending = new TaskCompletionSource();
        int calls = 0;
        Panel("controls").Child(
            Toggle("toggle").Text("Switch").Padding(x: 8).Bold().Variant(ToggleVariant.Pill)
                .ToggleSize(48, 24).ToggleColors(ThemeColor.Success, ThemeColor.Danger, ThemeColor.Text)
                .OnChange(value => toggled = value),
            UI.Checkbox("Acepto", id: "agree").OnChange(value => check = value),
            Slider("slider", 0, 20, 2, 0).Width(160).OnChange(value => slider = value),
            ValueSlider("volume", 35, min: 5, max: 95, step: 5).Round(4).OnChange(value => slider = value),
            Dropdown("select", ["A", "B"]).Bg(ThemeColor.Surface).OnSelect(i => choice = i),
            Tabs("tabs", [new("A", UI.Text("First")), new("B", UI.Text("Second"))]).OnSelect(i => tab = i),
            RadioGroup("group", ["A", "B"]).OnSelect(i => radio = i),
            Radio("single").OnChange(value => selected = value),
            ProgressBar("bar", () => .6), ProgressRing("ring", () => .4),
            Button("submit").Accent().OnClick(async () => { calls++; await pending.Task; })).Apply(scene);
        scene.Arrange(640, 1000, renderer);
        RenderNode Node(string id) => FindBox(scene, id).Node;
        Require(Node("slider").Control?.Value == 0 && Node("volume").Control?.Value == 35 &&
            scene.SetControlValue(Node("volume"), 39) && slider == 40,
            "Both slider argument orders preserve the initial value and step.");
        scene.Activate(Node("toggle"));
        scene.Activate(Node("agree"));
        scene.SetControlValue(Node("slider"), 10);
        scene.SetControlValue(Node("select"), 1);
        scene.Activate(Node("tab-1"));
        scene.Activate(Node("option-1"));
        scene.Activate(Node("single"));
        Require(toggled && check == true && Node("agree").Text == "Acepto" && slider == 10 &&
            choice == 1 && tab == 1 && radio == 1 && selected && edited == "Ana",
            "Typed callbacks receive the value of their control.");
        scene.Activate(Node("submit"));
        scene.Activate(Node("submit"));
        Require(calls == 1 && Node("submit").AsyncAction?.Status == ActivationStatus.Running,
            "Async OnClick uses the existing single-flight action.");
        pending.SetResult();
        var faults = new RenderScene();
        var deferred = new TaskCompletionSource();
        int former = 0, current = 0;
        void FormerObserver(RenderNode node, Exception error) => former++;
        faults.ActionFailed += FormerObserver;
        faults.Mount(Button("deferred", () => deferred.Task));
        faults.Arrange(280, 130, renderer);
        Require(faults.Activate(FindBox(faults, "deferred").Node), "The deferred action starts.");
        faults.ActionFailed -= FormerObserver;
        faults.ActionFailed += (_, _) => current++;
        deferred.SetException(new InvalidOperationException("deferred fault"));
        Require(former == 0 && current == 1, "Only listeners attached at completion receive a pending fault.");
        faults.Unmount();
        using var image = new SKBitmap(640, 1000);
        using var canvas = new SKCanvas(image);
        renderer.Draw(canvas, scene);
        Require(Node("bar").Control?.ProgressValue == .6 && Node("ring").Control?.ProgressValue == .4,
            "Progress factories sample the current values.");
    }

    private static void CheckKeyedRows(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        int built = 0;
        FluentElement Items(IEnumerable<int> values) => List("people", values,
            i => { built++; return Toggle($"row-{i}").Text($"Person {i}"); }, 44, i => i).Height(132);
        scene.Mount(Items(Enumerable.Range(1, 1000)));
        scene.Arrange(360, 260, renderer);
        var first = FindBox(scene, "1");
        Require(built < 1000 && scene.Activate(first.Node) && scene.FocusNode(first.Node),
            "Keyed rows are lazy and interactive.");
        scene.Mount(Items([2, 1, 3]));
        scene.Arrange(360, 260, renderer);
        var moved = FindBox(scene, "1");
        Require(scene.Focused == moved.Node && moved.Node.Control?.Value == 1 && moved.Bounds.Y > first.Bounds.Y &&
            FindBox(scene, "2").Node.Control?.Value == 0, "Focus and values follow keys after reordering.");
        bool duplicate = false;
        try { Items([1, 1]); }
        catch (ArgumentException error) when (error.ParamName == "key") { duplicate = true; }
        Require(duplicate, "Duplicate list keys are rejected.");
        bool anonymous = false;
        try
        {
            var invalid = new RenderScene();
            invalid.Mount(VirtualList("anonymous", 2, 25, i => UI.Text(i.ToString())).Height(100));
            invalid.Arrange(360, 260, renderer);
        }
        catch (InvalidOperationException error) when (error.Message.Contains("explicit ID")) { anonymous = true; }
        Require(anonymous, "Index-based virtual rows require an explicit ID.");
        scene.Mount(TextList("labels", 100, 25, i => $"Item {i}", UI.Text("", id: "label")).Height(100));
        scene.Arrange(360, 260, renderer);
        Require(FindBox(scene, "label-0").Node.Text == "Item 0", "TextList binds its label template.");
        scene.Mount(Panel("scroll").Height(60).Scroll().Child(Panel().Height(200)));
        scene.Arrange(360, 260, renderer);
        Require(scene.ScrollViewports[0].MaximumOffset == 140, "Scroll() is vertical.");
    }

    private static void CheckPaletteEffects(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        Panel("styles").Child(
            UI.Subtitle("Subtitle", "subtitle").Font(size: 21, weight: TextWeight.Bold).Wrap().Ellipsis(),
            Button("styled").Subtle().Bg(ThemeColor.Surface).Color(ThemeColor.Text).Round(7).Animate()
                .Hover(elevation: 4).Pressed("#123456", .95).Ripple(ThemeColor.Focus)
                .Shadow(ThemeColor.Border).Glow(ThemeColor.Text).AddShadow(ThemeColor.Surface, inset: true),
            Toggle("painted", true).ToggleSize(48, 24)
                .ToggleColors(ThemeColor.Success, ThemeColor.Danger, ThemeColor.Text),
            Panel("linear").Height(40).Gradient(45, ThemeColor.Surface, ThemeColor.Text),
            Panel("radial").Height(40).RadialGradient((.5, .5), 1, (ThemeColor.Text, 0), ("#FFFFFF", 1))
                .GradientBorder(2, 0, (ThemeColor.Border, 0), (ThemeColor.Focus, 1)),
            Panel("conic").Height(40).ConicGradient(0, (.5, .5), (ThemeColor.Text, 0), (ThemeColor.Surface, 1)))
            .Apply(scene);
        scene.Arrange(400, 440, renderer);
        using var image = new SKBitmap(400, 440);
        using var canvas = new SKCanvas(image);
        foreach (var palette in new[] { FluentPalette.Light, FluentPalette.Dark, FluentPalette.Light })
        {
            scene.Palette = palette;
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            var toggle = FindBox(scene, "painted").Bounds;
            SKColor Pixel(int inset) => image.GetPixel((int)toggle.Right - inset, (int)(toggle.Y + toggle.Height / 2));
            static SKColor ColorOf(UiColor c) => new(c.Red, c.Green, c.Blue, c.Alpha);
            Require(Pixel(45) == ColorOf(palette[ThemeColor.Success]) && Pixel(21) == ColorOf(palette[ThemeColor.Text]),
                "The rendered track and thumb switch palette without rebuilding.");
            ElementStyle Style(string id) => FindBox(scene, id).Node.Style.ResolveColors(palette);
            var button = Style("styled");
            Require(Style("subtitle").Typography is { Size: 21, Weight: TextWeight.Bold, Wrap: true, Ellipsis: true } &&
                button is { HoverElevation: 4, Radius: 7, PressedScale: .95f } &&
                button.PressedBackground == UiColor.Parse("#123456") && button.Foreground == palette[ThemeColor.Text] &&
                button.Shadow.Color == palette[ThemeColor.Border] && button.AdditionalShadows[0].Color == palette[ThemeColor.Text] &&
                button.AdditionalShadows[1].Color == palette[ThemeColor.Surface] &&
                FindBox(scene, "styled").Node.ResolveRippleColor(palette) == palette[ThemeColor.Focus],
                "Typography, interaction styles and shadow layers resolve against the active palette.");
            Require(Style("linear").GradientFill!.Stops.Values[0].Color == palette[ThemeColor.Surface] &&
                Style("radial").GradientFill!.Stops.Values[0].Color == palette[ThemeColor.Text] &&
                Style("radial").Border.Gradient!.Stops.Values[1].Color == palette[ThemeColor.Focus] &&
                Style("conic").GradientFill!.Stops.Values[1].Color == palette[ThemeColor.Surface],
                "Gradient stops and outlines use the current theme.");
        }
    }
}
