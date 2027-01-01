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
        CheckRetainedThemeShadows();
        CheckShadowStampReuse();
        Console.WriteLine("Outer shadows, rounded inset shadows, DPI and cache eviction passed.");
    }
    private static void CheckRetainedThemeShadows()
    {
        foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (bool preserve in new[] { false, true })
        foreach (bool moving in new[] { false, true })
        {
            const int w = 192, h = 104;
            int shift = 0;
            using var partial = new SkiaRenderer();
            using var full = new SkiaRenderer();
            var scene = new RenderScene { Palette = FluentPalette.Light };
            var card = FluentElement.Panel("themed-shadow").Size(42, 24).Margin(38, 30, 0, 0)
                .Background("#229955").Shadow(ThemeColor.AccentButton, 17, 15, 4)
                .AddShadow(ThemeColor.Warning, offsetX: -16, offsetY: 2, blur: 3)
                .Glow(ThemeColor.Focus, 6);
            if (moving) card.Translate(() => ((double)shift, 0d));
            scene.Mount(card);
            scene.Arrange(w, h, partial);
            var bounds = FindBox(scene, "themed-shadow").Bounds;
            var onlyShadow = new UiRect(bounds.X + 16, bounds.Bottom + 6, 8, 4);
            var info = new SKImageInfo((int)(w * dpi), (int)(h * dpi));
            using var actual = SKSurface.Create(info);
            using var expected = SKSurface.Create(info);
            actual.Canvas.Scale(dpi);
            expected.Canvas.Scale(dpi);
            for (int frame = 0; frame < 5; frame++)
            {
                shift = frame * 9;
                if (frame == 2) scene.Palette = FluentPalette.Dark;
                if (frame == 4) scene.Palette = FluentPalette.Light.With(ThemeColor.AccentButton, "#00000000");
                Require(partial.TryDrawUpdated(actual.Canvas, scene, moving ? default : onlyShadow,
                    SKColors.White, out _, null, preserve), "The scene must exercise incremental rendering.");
                expected.Canvas.Clear(SKColors.White);
                full.Draw(expected.Canvas, scene);
                using var a = actual.PeekPixels();
                using var b = expected.PeekPixels();
                Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),
                    $"Retained theme shadow mismatch at {dpi}x, preserve={preserve}, moving={moving}, frame={frame}.");
            }
        }
    }
    private static void CheckShadowStampReuse()
    {
        using var shared = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(200, 130));
        using var expected = SKSurface.Create(new SKImageInfo(200, 130));
        actual.Canvas.Scale(1.25f); expected.Canvas.Scale(1.25f);
        var palette = FluentPalette.Dark.With(ThemeColor.AccentButton, "#BB3355FF");
        for (int i = 0; i < 12; i++)
        {
            using var fresh = new SkiaRenderer();
            var scene = new RenderScene { Palette = palette };
            var box = FluentElement.Panel("stamp").Size(44, 24).Margin(30).BorderRadius(9).Background("#229955");
            float offset = i % 6 - 3.25f;
            if (i < 6)
            {
                if (i % 2 == 0) box.Shadow(ThemeColor.AccentButton, offset, -offset, 4);
                else box.Shadow("#BB3355FF", offset, -offset, 4);
            }
            else box.AddShadow("#BB3355FF", inset: true, offsetX: offset, offsetY: -offset, blur: 4);
            scene.Mount(box);
            scene.Arrange(160, 104, shared);
            actual.Canvas.Clear(SKColors.White); expected.Canvas.Clear(SKColors.White);
            shared.Draw(actual.Canvas, scene); fresh.Draw(expected.Canvas, scene);
            using var a = actual.PeekPixels();
            using var b = expected.PeekPixels();
            Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()), $"Shadow offset {offset} reused wrong pixels.");
            Require(shared.CachedShadowImages == (i < 6 ? 1 : i - 4),
                "Only outer shadows with matching resolved color and shape share their stamp.");
        }
    }

}
