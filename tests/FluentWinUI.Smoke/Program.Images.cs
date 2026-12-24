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
            renderer.TrimImageCache(0, TimeSpan.FromMinutes(1));
            Require(renderer.RasterImageCacheBytes == cachedBytes, "Recent images survive pressure during the grace period.");
            renderer.TrimImageCache(0, TimeSpan.Zero);
            Require(renderer.RasterImageCacheBytes == 0, "An idle pixel cache can be released.");
            Paint(contain);
            Require(renderer.RasterImageCacheBytes == cachedBytes && bitmap.GetPixel(left + 12, midY) == SKColors.Red,
                "An evicted request decodes again with identical pixels.");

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
            CheckInlineIcons(imagePath);
            CheckImageUpdates();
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

    private static void CheckImageUpdates()
    {
        using var files = new ImageFixtures();
        using var renderer = new SkiaRenderer();
        using var baseline = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(1344, 800));
        using var expected = SKSurface.Create(new SKImageInfo(1344, 800));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var task = renderer.PreloadImageAsync(files.Paths[0], 140, 95, ImageFit.Stretch, cancelled.Token);
        Require(task.IsCanceled && renderer.RasterImageCacheBytes == 0, "Cancelled preloads publish no pixels.");
        var loads = files.Paths.Select(path => renderer.PreloadImageAsync(path, 140, 95, ImageFit.Stretch));
        Require(Task.WhenAll(loads).GetAwaiter().GetResult().All(success => success), "Preload PNG and SVG cards.");
        long loaded = renderer.RasterImageCacheBytes;
        Require(!renderer.PreloadImageAsync(files.Paths[0] + ".missing", 140, 95).GetAwaiter().GetResult() &&
            renderer.RasterImageCacheBytes == loaded, "A failed preload preserves the cache.");
        var scene = new RenderScene();
        double opacity = 1;
        files.Build(scene, () => opacity);
        scene.Arrange(672, 400, renderer);
        Require(scene.CanRedrawRegion && !scene.CanRedrawGpuRegion, "Use raster damage and direct GPU drawing on shadowed cards.");
        foreach (float scale in new[] { 1.25f, 1f, 1.5f, 2f, 1.25f })
        {
            foreach (var surface in new[] { actual, expected })
            {
                surface.Canvas.ResetMatrix();
                surface.Canvas.Scale(scale);
            }
            foreach (double alpha in new[] { 1d, .5, 0, .25, 1 })
            {
                opacity = alpha;
                Require(renderer.TryDrawUpdated(actual.Canvas, scene, default, SKColors.White, out int count, null, true),
                    "Shadowed image cards should support local painting.");
                if (alpha == .5) Require(count < scene.Boxes.Length, "Do not redraw the full gallery.");
                expected.Canvas.Clear(SKColors.White);
                baseline.Draw(expected.Canvas, scene);
                using var a = actual.PeekPixels();
                using var b = expected.PeekPixels();
                if (!a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()))
                {
                    var got = a.GetPixelSpan<SKColor>();
                    var want = b.GetPixelSpan<SKColor>();
                    int mismatches = 0;
                    for (int i = 0; i < got.Length; i++)
                        if (got[i] != want[i] && ++mismatches <= 4)
                            Console.WriteLine($"Shadow pixel ({i % a.Width},{i / a.Width}) {got[i]} vs {want[i]}");
                    Require(false, $"Shadow damage at {scale}x and opacity {alpha}, {mismatches} pixels.");
                }
            }
            if (scale == 1.25f && renderer.EstimatedSvgCacheBytes == 0)
                Require(renderer.RasterImageCacheBytes == loaded, "The first frame reuses all preloaded sizes.");
        }
        Require(renderer.EstimatedSvgCacheBytes is > 0 and <= 2 * 1024 * 1024, "Bound the SVG estimate.");
        Console.WriteLine("Preload, cancellation, PNG/SVG sizing and shadow damage match full redraw.");
    }

    private static void CheckInlineIcons(string pngPath)
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        string svg = Path.Combine(folder, "test.svg");
        string jpeg = Path.Combine(folder, "test.jpg");
        string webp = Path.Combine(folder, "test.webp");
        try
        {
            File.WriteAllText(svg, """<svg xmlns="http://www.w3.org/2000/svg" width="24" height="24"><rect width="24" height="24" fill="red"/></svg>""");
            using (var source = new SKBitmap(24, 24))
            {
                source.Erase(SKColors.Red);
                using var jpgData = source.Encode(SKEncodedImageFormat.Jpeg, 95);
                using var webpData = source.Encode(SKEncodedImageFormat.Webp, 95);
                File.WriteAllBytes(jpeg, jpgData.ToArray());
                File.WriteAllBytes(webp, webpData.ToArray());
            }

            using var renderer = new SkiaRenderer();
            using var bitmap = new SKBitmap(220, 100);
            using var canvas = new SKCanvas(bitmap);
            foreach (string path in new[] { svg, pngPath, jpeg, webp })
            {
                var scene = new RenderScene();
                FluentElement.Button("icon").Text("Abrir").TextAlign(TextAlignment.Left).Icon(path, 20, 8).Apply(scene);
                scene.Arrange(220, 100, renderer);
                var bounds = FindBox(scene, "icon").Bounds;
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas, scene);
                int x = (int)bounds.X + 22;
                int y = (int)(bounds.Y + bounds.Height / 2);
                var color = bitmap.GetPixel(x, y);
                Require(path == pngPath ? color.Green > 200 : color.Red > 200,
                    $"{Path.GetExtension(path)} draws the icon before the text.");
                var foreground = scene.Palette[ThemeColor.Text];
                Require(ContainsPixel(bitmap, new UiRect(x + 19, y - 8, 42, 16),
                    new SKColor(foreground.Red, foreground.Green, foreground.Blue, foreground.Alpha)),
                    "The label remains visible to the right.");
            }
        }
        finally
        {
            File.Delete(svg);
            File.Delete(jpeg);
            File.Delete(webp);
            Directory.Delete(folder);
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
