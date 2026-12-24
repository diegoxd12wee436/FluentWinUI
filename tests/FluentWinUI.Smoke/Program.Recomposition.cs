using FluentWinUI.Core;
using FluentWinUI.Skia;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckRecomposition()
    {
        CheckUpdates();
        using var renderer = new SkiaRenderer();
        int oldClicks = 0;
        int newClicks = 0;
        int changes = 0;
        var oldEditor = FluentElement.TextBox("editor", "Notes");
        var newEditor = FluentElement.TextBox("editor", "Updated notes").OnTextChanged(_ => changes++);
        var scene = new RenderScene { Palette = FluentPalette.Dark };
        Compose(scene, 6, "Guardar", ThemeColor.ButtonHover, oldEditor, () => oldClicks++);
        Arrange();
        var list = FindBox(scene, "list").Node;
        Require(scene.ScrollTo(list, 160), "The list scrolls before recomposition.");
        Arrange();
        var oldRow = FindBox(scene, "item-8").Node;
        Require(scene.FocusNode(oldRow), "A materialized row can hold keyboard focus.");
        var oldSave = FindBox(scene, "save");
        var (x, y) = Center(oldSave);
        scene.MovePointer(x, y);
        scene.Activate(FindBox(scene, "check").Node);
        oldEditor.Text = "Draft";
        var replacement = new RenderScene();
        Compose(replacement, 18, "Guardar cambios", ThemeColor.DangerButtonHover, newEditor, () => newClicks++);

        scene.ReplaceComposition(replacement);
        Arrange();
        var save = FindBox(scene, "save");
        var check = FindBox(scene, "check");
        Require(save.Node.Text == "Guardar cambios" && save.Node != oldSave.Node && scene.Hovered == save.Node &&
            save.Node.ResolvePaintStyle(scene.Palette).HoverBackground == scene.Palette[ThemeColor.DangerButtonHover],
            "Recomposition installs new text and hover styling under the stationary pointer.");
        RequireNear(check.Bounds.X - save.Bounds.Right, 18, "Updated spacing");
        Require(scene.Palette == FluentPalette.Dark && check.Node.Control?.IsChecked == true &&
            newEditor.Text == "Draft" && changes == 0, "Palette, checkbox and editor state survive without change callbacks.");
        var newList = FindBox(scene, "list").Node;
        Require(scene.TryGetScrollViewport(newList, out var viewport) && viewport.Offset == 160 &&
            scene.Focused is { Id: "item-8", Text: "Guardar cambios 8" } && scene.Focused != oldRow,
            "The virtual list retains its offset and focused row while rendering the revised row.");
        scene.PressPointer(x, y);
        scene.ReleasePointer(x, y)?.Invoke();
        Require(oldClicks == 0 && newClicks == 1, "Recomposition uses the latest click handler.");

        var incompatible = new RenderScene();
        FluentElement.Design("gallery").Child(FluentElement.Panel("actions").Child(
            FluentElement.Checkbox("save").Text("Different kind"))).Apply(incompatible);
        scene.ReplaceComposition(incompatible);
        Arrange();
        Require(scene.Focused is null && FindBox(scene, "save").Node.Control?.IsChecked == false,
            "A node with a different kind does not inherit state.");
        Console.WriteLine("Scene recomposition retained focus, scroll and control state and installed new layout and handlers.");

        void Arrange() => scene.Arrange(440, 320, renderer);

        static void Compose(RenderScene target, int gap, string label, ThemeColor hover, FluentTextBox editor, Action click)
        {
            FluentElement.Panel("gallery").VStack(4).Child(
                FluentElement.Panel("actions").HStack(gap).Child(
                    FluentElement.Button("save").Text(label).Size(154, 40).Hover(hover).OnClick(click),
                    FluentElement.Checkbox("check").Size(120, 40)),
                editor.Height(32),
                FluentElement.VirtualList("list", 100, 20, index =>
                    FluentElement.Button($"item-{index}").Text($"{label} {index}")).Height(140))
                .Apply(target);
        }
    }
}
