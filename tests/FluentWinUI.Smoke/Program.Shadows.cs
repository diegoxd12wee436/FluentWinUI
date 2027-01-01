using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckShadows()
    {
        using var renderer = new SkiaRenderer();
        var element = FluentElement.Panel("card").Margin(24).Size(112, 70).BorderRadius(13).Background("#FFFFFF")
            .Shadow("#FF0000", offsetX: -10, offsetY: 3, blur: 3)
            .Shadow("#0000FF", inset: false, offsetX: 10, offsetY: 3, blur: 3)
            .Shadow("#CC000000", inset: true, offsetX: 8, offsetY: 0, blur: 2)
            .Shadow("#8000FF00", inset: true, offsetX: 0, offsetY: 5, blur: 0);
        var scene = new RenderScene();
        element.Apply(scene);
        element.Shadow("#FF00FF", inset: true, offsetY: -8, blur: 2);
        scene.Arrange(200, 148, renderer);
        var card = FindBox(scene, "card");
        var rect = card.Bounds;
        Require(card.Node.Style.AdditionalShadows.Length == 3, "Mounted shadows own a snapshot of the builder layers.");
        int x = (int)rect.X;
        int y = (int)rect.Y;
        foreach (int scale in new[] { 1, 2 })
        {
            using var bitmap = new SKBitmap(200 * scale, 148 * scale);
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(scale);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            SKColor Pixel(float px, float py) => bitmap.GetPixel((int)(px * scale), (int)(py * scale));

            var left = Pixel(x - 6, y + 35);
            var right = Pixel(rect.Right + 6, y + 35);
            Require(left.Red > 230 && left.Blue < 15 && left.Alpha > 200 &&
                right.Blue > 230 && right.Red < 15 && right.Alpha > 200,
                "Both outer layers paint behind the card at their own offsets.");
            Require(Pixel(x + 2, y + 35).Red < 100 &&
                Pixel(x + 56, y + 35) == SKColors.White &&
                Pixel(x + 56, y + 2).Green > 235 && Pixel(x + 56, y + 2).Red < 150,
                "The blurred and sharp inset layers darken or tint different interior edges.");
            Require(Pixel(x + 56, y - 16).Alpha == 0 &&
                Pixel(x + 1, y + 1).Green < 10, "Inset color stays inside the rounded outline.");

            int cached = renderer.CachedShadowImages;
            long bytes = renderer.CachedShadowBytes;
            long allocated = MeasureWarmAllocations(renderer, canvas, scene);
            Require(cached == scale * 4 && renderer.CachedShadowImages == cached &&
                renderer.CachedShadowBytes == bytes, "A stable draw reuses all four images at the current scale.");
            Require(allocated <= 1024, "Warm layered shadows exceeded the managed allocation budget.");
            Console.WriteLine($"Layered shadows at {scale:P0}: {allocated} managed bytes / 256 draws (best of three).");
        }

        using var budgetBitmap = new SKBitmap(846, 530);
        using var budgetCanvas = new SKCanvas(budgetBitmap);
        for (int i = 0; i < 16; i++)
        {
            var sample = new RenderScene();
            FluentElement.Panel("sample").Size(782, 466).BorderRadius(i + 6)
                .Shadow("#80234060", offsetY: 6, blur: 4).Apply(sample);
            sample.Arrange(budgetBitmap.Width, budgetBitmap.Height, renderer);
            renderer.Draw(budgetCanvas, sample);
        }
        Require(renderer.CachedShadowBytes is > 0 and <= 16 * 1024 * 1024 && renderer.CachedShadowImages < 16,
            "The shadow cache evicts old images to enforce its pixel budget.");

        int retained = renderer.CachedShadowImages;
        var oversized = new RenderScene();
        FluentElement.Panel("wide").Margin(24).Size(4600, 42).Background("#FFFFFF")
            .Shadow("#000000", inset: true, offsetX: 8, offsetY: 0, blur: 1).Apply(oversized);
        oversized.Arrange(4700, budgetBitmap.Height, renderer);
        budgetCanvas.Clear(SKColors.Transparent);
        renderer.Draw(budgetCanvas, oversized);
        Require(budgetBitmap.GetPixel(26, 45).Red < 30 && budgetBitmap.GetPixel(64, 45) == SKColors.White &&
            renderer.CachedShadowImages == retained, "An oversized inset still paints without entering the cache.");
        Console.WriteLine("Outer shadows, rounded inset shadows, DPI and cache eviction passed.");
    }
}
