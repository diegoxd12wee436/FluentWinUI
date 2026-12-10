using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckImageFiles()
    {
        string imagePath = Path.GetTempFileName();
        string invalidPath = Path.GetTempFileName();
        try
        {
            WriteStripedPng(imagePath, 96, 32);
            File.WriteAllText(invalidPath, "not a PNG file");

            using var renderer = new SkiaRenderer();
            using var bitmap = new SKBitmap(180, 180);
            using var canvas = new SKCanvas(bitmap);
            var contain = CreateImageScene(renderer, imagePath, ImageFit.Contain);
            var bounds = FindBox(contain, "image").Bounds;
            int left = (int)bounds.X;
            int top = (int)bounds.Y;
            int midY = top + 48;

            Paint(contain);
            Require(bitmap.GetPixel(left + 48, top + 12).Alpha == 0, "Contain leaves letterboxing above a wide image.");
            Require(bitmap.GetPixel(left + 12, midY) == SKColors.Red &&
                bitmap.GetPixel(left + 84, midY) == SKColors.Blue, "Contain displays both ends of the image.");
            long cachedBytes = renderer.RasterImageCacheBytes;
            Paint(contain);
            Require(cachedBytes > 0 && renderer.RasterImageCacheBytes == cachedBytes, "Drawing the same image reuses cached pixels.");

            var cover = CreateImageScene(renderer, imagePath, ImageFit.Cover);
            Paint(cover);
            Require(bitmap.GetPixel(left + 48, top + 12) == SKColors.Lime, "Cover fills the complete square.");
            Require(bitmap.GetPixel(left + 12, midY) == SKColors.Lime &&
                bitmap.GetPixel(left + 84, midY) == SKColors.Lime, "Cover crops both horizontal ends.");
            Require(bitmap.GetPixel(left - 2, midY).Alpha == 0, "Cover clips horizontal overflow at the element edge.");

            var stretch = CreateImageScene(renderer, imagePath, ImageFit.Stretch, radius: 22);
            Paint(stretch);
            Require(bitmap.GetPixel(left + 48, top + 12) == SKColors.Lime, "Stretch fills the complete square.");
            Require(bitmap.GetPixel(left + 12, midY) == SKColors.Red &&
                bitmap.GetPixel(left + 84, midY) == SKColors.Blue, "Stretch shows both ends without letterboxing.");
            Require(bitmap.GetPixel(left + 1, top + 1).Alpha == 0, "An image respects round corner clipping.");
            Require(renderer.RasterImageCacheBytes == cachedBytes, "Matching decoded sizes share pixels across fit modes.");

            long beforeInvalid = renderer.RasterImageCacheBytes;
            foreach (string brokenPath in new[] { invalidPath, invalidPath + "-missing" })
            {
                var broken = CreateImageScene(renderer, brokenPath, ImageFit.Stretch, background: "#262F54");
                Paint(broken);
                Require(bitmap.GetPixel(left + 48, midY) == new SKColor(38, 47, 84),
                    "An invalid or missing image preserves its element's background.");
            }
            Require(renderer.RasterImageCacheBytes == beforeInvalid, "Failed decodes do not grow the pixel cache.");

            CheckImageCachePressure();
            Console.WriteLine("PNG loading, image fit, rounded clip, invalid files and pixel cache budget passed.");

            void Paint(RenderScene scene)
            {
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas, scene);
            }
        }
        finally
        {
            File.Delete(imagePath);
            File.Delete(invalidPath);
        }
    }

    private static void CheckImageCachePressure()
    {
        const long cacheLimit = 32L * 1024 * 1024;
        string firstPath = Path.GetTempFileName();
        string secondPath = Path.GetTempFileName();
        try
        {
            WriteStripedPng(firstPath, 3072, 2048);
            WriteStripedPng(secondPath, 3072, 2048);
            using var renderer = new SkiaRenderer();
            using var bitmap = new SKBitmap(180, 180);
            using var canvas = new SKCanvas(bitmap);
            var first = CreateImageScene(renderer, firstPath, ImageFit.Cover);
            var second = CreateImageScene(renderer, secondPath, ImageFit.Cover);
            var outside = new RenderScene();
            FluentElement.Panel("spacer").Height(200).Apply(outside);
            FluentElement.Panel("out-of-view").Size(96, 96).ImageFile(firstPath).Apply(outside);
            outside.Arrange(180, 180, renderer);
            renderer.Draw(canvas, outside);
            Require(renderer.RasterImageCacheBytes == 0, "Offscreen images do not allocate decoded pixels.");

            foreach (var scene in new[] { first, second, first })
            {
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas, scene);
                Require(bitmap.GetPixel(72, 72).Green > 200, "A PNG still draws while the pixel cache is under pressure.");
                Require(renderer.RasterImageCacheBytes is > 0 and <= cacheLimit, "Decoded image pixels stay within the cache budget.");
            }

            Require(renderer.RasterImageCacheBytes < 1024 * 1024,
                "Large source PNGs retain thumbnail-sized pixels for small destinations.");

            using var fullResolution = new SkiaRenderer();
            canvas.Save();
            canvas.Scale(32);
            canvas.Translate(-24, -24);
            foreach (var scene in new[] { first, second, first })
            {
                canvas.Clear(SKColors.Transparent);
                fullResolution.Draw(canvas, scene);
                Require(bitmap.GetPixel(20, 20).Alpha == 255, "Each image draws at full resolution.");
                Require(fullResolution.RasterImageCacheBytes == 3072L * 2048 * 4,
                    "A full-resolution decode evicts its predecessor before surpassing the cache budget.");
            }
            canvas.Restore();
        }
        finally
        {
            File.Delete(firstPath);
            File.Delete(secondPath);
        }
    }

    private static RenderScene CreateImageScene(SkiaRenderer renderer, string path, ImageFit fit, float radius = 0,
        string? background = null)
    {
        var scene = new RenderScene();
        var image = FluentElement.Panel("image").Size(96, 96).ImageFile(path, fit).BorderRadius(radius);
        if (background is not null)
            image.Background(background);
        image.Apply(scene);
        scene.Arrange(180, 180, renderer);
        return scene;
    }

    private static void WriteStripedPng(string path, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { Color = SKColors.Red };
        canvas.Clear(SKColors.Blue);
        int stripeWidth = width / 3;
        canvas.DrawRect(0, 0, stripeWidth, height, paint);
        paint.Color = SKColors.Lime;
        canvas.DrawRect(stripeWidth, 0, stripeWidth, height, paint);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var file = File.Create(path);
        png.SaveTo(file);
    }
}
