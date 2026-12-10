using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckDpiScales()
    {
        const int width = 320;
        const int height = 240;
        int clicks = 0;
        var scene = new RenderScene();
        FluentElement.Button("save").Text("Guardar").FontSize(24).TextColor("#FFFFFF")
            .Background("#000000").Height(52).OnClick(() => clicks++).Apply(scene);
        FluentElement.VirtualList("rows", 1000, 24,
            index => FluentElement.Button($"row-{index}").Text($"Fila {index}")).Height(88).Apply(scene);
        using var renderer = new SkiaRenderer();
        scene.Arrange(width, height, renderer);

        foreach (float scale in new[] { 1.25f, 1.5f, 2f })
        {
            using var bitmap = new SKBitmap((int)(width * scale), (int)(height * scale));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(scale);
            renderer.Draw(canvas, scene);

            var button = scene.Boxes[0].Bounds;
            int left = (int)(button.X * scale);
            int top = (int)(button.Y * scale);
            int right = (int)(button.Right * scale);
            int bottom = (int)(button.Bottom * scale);
            int whitePixels = 0;
            for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                    if (bitmap.GetPixel(x, y) == SKColors.White)
                        whitePixels++;
            Require(whitePixels > 100 * scale, $"Text has solid glyph interiors at {scale:P0}.");

            float pointerX = MathF.Round((button.X + button.Width / 2) * scale) / scale;
            float pointerY = MathF.Round((button.Y + button.Height / 2) * scale) / scale;
            Require(scene.PressPointer(pointerX, pointerY), $"Button hit at {scale:P0}.");
            scene.ReleasePointer(pointerX, pointerY)?.Invoke();

            var list = scene.ScrollViewports[0];
            float scrollX = MathF.Round((list.Bounds.X + 12) * scale) / scale;
            float scrollY = MathF.Round((list.Bounds.Y + 12) * scale) / scale;
            Require(scene.ScrollBy(scrollX, scrollY, 24), $"Wheel targets the list at {scale:P0}.");
            scene.Arrange(width, height, renderer);
            Require(scene.ScrollViewports[0].Offset == list.Offset + 24, $"Scroll remains logical at {scale:P0}.");
        }

        Require(clicks == 3, "The same logical button activates at all three scales.");
        Console.WriteLine("DPI raster pixels, button hits and scroll passed at 125%, 150% and 200%.");
    }
}
