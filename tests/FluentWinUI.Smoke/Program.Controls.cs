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
        Console.WriteLine("GPU card fallback, focus, toggle, slider and ripple passed.");
    }
}
