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
        var card = FluentElement.Card("card").Size(220, 70)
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

        void Click()
        {
            Require(scene.PressPointer(x, y), "The async button takes pointer input.");
            scene.ReleasePointer(x, y)?.Invoke();
        }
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
