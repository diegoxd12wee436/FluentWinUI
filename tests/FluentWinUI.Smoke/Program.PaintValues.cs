using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckPaintValues()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(240, 220);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        double degrees = 0;
        double opacity = 1;
        double scale = 1;
        (double X, double Y) offset = (0, 0);
        var fill = new UiColor(255, 0, 0);
        var foreground = new UiColor(255, 255, 255);
        int rotations = 0;
        int opacityReads = 0;
        int foregroundReads = 0;
        UiColor? nativeForeground = null;
        float nativeOpacity = -1;

        FluentElement.Panel("scope").Size(100, 142).Opacity(() => { opacityReads++; return opacity; }).Child(
            FluentElement.Design("tile").Size(20, 10).Background(() => fill)
                .Pivot(0, 0).Scale(() => scale).Translate(() => offset)
                .Rotate(() => { rotations++; return degrees; }),
            FluentElement.Panel("editor-group").Opacity(.5).Child(
                FluentElement.TextBox("editor", "Native").TextColor(() => { foregroundReads++; return foreground; })))
            .Apply(scene);
        FluentElement.Design("sibling").Size(20, 20).Background(() => throw new InvalidOperationException())
            .Background("#00FF00").Apply(scene);

        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var tile = FindBox(scene, "tile");
        var sibling = FindBox(scene, "sibling");
        int x = (int)tile.Bounds.X;
        int y = (int)tile.Bounds.Y;
        Require(rotations == 0 && opacityReads == 0 && foregroundReads == 0,
            "Layout must never evaluate paint callbacks.");
        Draw();
        Require(bitmap.GetPixel(x + 4, y + 4) == SKColors.Red && nativeOpacity == .5f &&
            nativeForeground == foreground && rotations == 1 && opacityReads == 1 && foregroundReads == 1,
            "The first draw samples opacity, rotation and native text color once.");

        degrees = 90;
        scale = 2;
        offset = (20, 8);
        opacity = .5;
        fill = new UiColor(0, 0, 255);
        foreground = new UiColor(255, 255, 0);
        Draw();
        Require(bitmap.GetPixel(x + 4, y + 4).Alpha == 0 &&
            bitmap.GetPixel(x + 4, y + 39) == SKColors.Blue.WithAlpha(128),
            "Changed transforms, background and group opacity appear on the next draw.");
        Require(nativeOpacity == .25f && nativeForeground == foreground &&
            rotations == 2 && opacityReads == 2 && foregroundReads == 2,
            "Native foreground and combined opacity use the values sampled for the frame.");
        Require(FindBox(scene, "tile").Bounds == tile.Bounds && FindBox(scene, "sibling").Bounds == sibling.Bounds,
            "State changes do not replace or move the layout boxes.");

        opacity = 0;
        Draw();
        Require(bitmap.GetPixel(x + 4, y + 39).Alpha == 0 &&
            bitmap.GetPixel((int)sibling.Bounds.X + 4, (int)sibling.Bounds.Y + 4) == SKColors.Lime &&
            nativeOpacity == 0 && rotations == 2 && foregroundReads == 2,
            "A transparent group skips descendant paint callbacks and leaves siblings unchanged.");

        opacity = 1;
        Draw();
        Require(bitmap.GetPixel(x + 4, y + 39) == SKColors.Blue && nativeOpacity == .5f,
            "A group can become visible again without arranging the scene.");
        long allocated = MeasureWarmAllocations(renderer, canvas, scene);
        Require(allocated <= 1024, "Paint callbacks exceeded the warm drawing allocation budget.");
        Console.WriteLine($"Paint callbacks passed. Warm draw: {allocated} managed bytes / 256 draws (best of three).");

        void Draw()
        {
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene, (_, sampledOpacity, color) =>
            {
                nativeOpacity = sampledOpacity;
                nativeForeground = color;
            });
        }
    }
}
