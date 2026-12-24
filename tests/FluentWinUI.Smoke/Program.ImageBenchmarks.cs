using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal sealed class ImageFixtures : IDisposable
{
    internal const int Count = 20, Columns = 5, Width = 112, Height = 76, Gap = 16;
    internal const int ClientWidth = 672, ClientHeight = 400;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("FluentImages-");
    internal readonly string[] Paths = new string[Count];

    internal ImageFixtures()
    {
        using var bitmap = new SKBitmap(672, 456);
        using var canvas = new SKCanvas(bitmap);
        using var ink = new SKPaint { IsAntialias = true, Color = SKColors.White };
        for (int i = 0; i < Count; i++)
        {
            bool svg = (i & 1) != 0;
            string path = Paths[i] = Path.Combine(_folder.FullName, i + (svg ? ".svg" : ".png"));
            var color = new SKColor((byte)(25 + i * 9), 92, 168);
            int x = 100 + 24 * i;
            if (svg)
            {
                File.WriteAllText(path, $"""
                    <svg xmlns="http://www.w3.org/2000/svg" width="672" height="456" viewBox="0 0 672 456">
                    <rect width="672" height="456" fill="#{color.Red:X2}5CA8"/>
                    <circle cx="{x}" cy="228" r="84" fill="#FFFFFF"/></svg>
                    """);
            }
            else
            {
                canvas.Clear(color);
                canvas.DrawCircle(x, 228, 84, ink);
                using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
                using var file = File.Create(path);
                data.SaveTo(file);
            }
        }
    }

    internal void Build(IFluentParent parent, Func<double> opacity)
    {
        var table = FluentElement.Panel("cards").VStack(Gap);
        for (int i = 0; i < Count; i += Columns)
        {
            var row = FluentElement.Panel($"row{i}").HStack(Gap);
            for (int j = i; j < i + Columns; j++)
            {
                var card = FluentElement.Design($"card{j}").Size(Width, Height)
                    .Shadow("#40000000", offsetY: 4, blur: 4).ImageFile(Paths[j], ImageFit.Stretch);
                if (j == 12) card.Opacity(opacity);
                row.Child(card);
            }
            table.Child(row);
        }
        table.Apply(parent);
    }

    public void Dispose()
    {
        foreach (var path in Paths) File.Delete(path);
        _folder.Delete();
    }
}

#if !FLUENT_WINUI_TEST_HOST
internal static partial class Program
{
    private static void BenchmarkImages()
    {
        using var files = new ImageFixtures();
        using var renderer = new SkiaRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(1344, 800));
        var scene = new RenderScene();
        double opacity = 1;
        files.Build(scene, () => opacity);
        scene.Arrange(ImageFixtures.ClientWidth, ImageFixtures.ClientHeight, renderer);
        var canvas = surface.Canvas;
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long peak = 0;
        Run("cold", 1, i => Draw(scene, 1));
        foreach (float scale in new[] { 1.25f, 1.5f, 2f, 1f })
            Run($"scale{(int)(scale * 100)}", 1, i => Draw(scene, scale));
        for (int i = 0; i < 8; i++) Draw(scene, 1.25f);
        Run("warm", 60, i => Draw(scene, 1.25f));
        int painted = 0;
        Run("opacity", 60, i =>
        {
            opacity = (i & 1) == 0 ? .5 : 1;
            if (!renderer.TryDrawUpdated(canvas, scene, default, SKColors.White, out painted))
            {
                Draw(scene, 1.25f);
                painted = scene.Boxes.Length;
            }
        });
        Console.WriteLine($"painted={painted}/{scene.Boxes.Length} shadowBytes={renderer.CachedShadowBytes}");

        var large = files.Paths.Select(path =>
        {
            var card = new RenderScene();
            FluentElement.Design("poster").Size(960, 640).ImageFile(path, ImageFit.Stretch).Apply(card);
            card.Arrange(1100, 760, renderer);
            return card;
        }).ToArray();
        Run("pressure", 40, i => Draw(large[i % large.Length], 1));
        Run("return", 1, i => Draw(scene, 1.25f));

        var blur = new RenderScene();
        FluentElement.Design("glass").Size(240, 144).Acrylic(12, "#50FFFFFF").BorderRadius(15).Apply(blur);
        blur.Arrange(320, 210, renderer);
        using var background = SKSurface.Create(new SKImageInfo(320, 210));
        using var paint = new SKPaint { Color = SKColors.Coral };
        void Effect(int x)
        {
            var c = background.Canvas;
            c.Clear(SKColors.Navy);
            c.DrawRect(0, 0, x, 210, paint);
            renderer.Draw(c, blur);
        }
        for (int i = 0; i < 6; i++) Effect(120);
        Run("static", 80, i => Effect(120), background);
        Run("moving", 80, i => Effect(121 + i % 64), background);
        Console.WriteLine($"peak={peak} hash={Convert.ToHexString(digest.GetHashAndReset())}");

        void Draw(RenderScene target, float scale)
        {
            canvas.ResetMatrix();
            canvas.Scale(scale);
            canvas.Clear(SKColors.White);
            renderer.Draw(canvas, target);
        }

        void Run(string name, int count, Action<int> step, SKSurface? result = null)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                step(i);
                peak = Math.Max(peak, renderer.RasterImageCacheBytes);
            }
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds / count;
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Require(peak <= 32L * 1024 * 1024, "Image pixel budget exceeded.");
            using var pixels = (result ?? surface).PeekPixels();
            digest.AppendData(pixels.GetPixelSpan());
            Console.WriteLine(FormattableString.Invariant($"{name} ms={ms:F4} bytes={bytes} cache={renderer.RasterImageCacheBytes}"));
        }
    }
}
#endif
