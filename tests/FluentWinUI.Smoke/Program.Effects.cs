using System.Diagnostics;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckEffects()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(300, 200);
        using var canvas = new SKCanvas(bitmap);
        var scene = CreateEffectScene(renderer, 300, 200, element => element
            .Gradient("#F00000", "#0000F0")
            .Border("#00EF00", 4)
            .BorderRadius(22));

        var bounds = FindBox(scene, "effect").Bounds;
        int left = (int)bounds.X;
        int top = (int)bounds.Y;
        int right = (int)bounds.Right;
        int midY = (int)(bounds.Y + bounds.Height / 2);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        var start = bitmap.GetPixel(left + 18, midY);
        var end = bitmap.GetPixel(right - 18, midY);
        var border = bitmap.GetPixel(left + 2, midY);
        Require(start.Red > start.Blue && end.Blue > end.Red, "The linear gradient progresses left to right.");
        Require(border.Green > 225 && border.Red < 15 && border.Blue < 15, "The inner border covers the gradient at the edge.");
        Require(bitmap.GetPixel(left + 1, top + 1).Alpha == 0, "A rounded gradient and border leave the outer corner clear.");

        var solid = CreateEffectScene(renderer, 300, 200, element => element
            .Gradient("#F00000", "#0000F0").Background("#EC7711"));
        canvas.Clear(SKColors.Cyan);
        renderer.Draw(canvas, solid);
        Require(bitmap.GetPixel(left + 18, midY) == new SKColor(236, 119, 17), "A solid fill can replace a gradient.");
        Require(bitmap.GetPixel(0, 0) == SKColors.Cyan, "An element fill preserves the caller-provided canvas background.");

        using var backdrop = new SKPaint { Color = SKColors.Red };
        var zero = CreateEffectScene(renderer, 300, 200, element => element.Blur(0));
        var mild = CreateEffectScene(renderer, 300, 200, element => element.Blur(2));
        var strong = CreateEffectScene(renderer, 300, 200, element => element.Blur(14));
        int seam = (int)(bounds.X + bounds.Width / 2);

        PaintSeam(canvas, backdrop, seam, bitmap.Height);
        renderer.Draw(canvas, zero);
        byte off = bitmap.GetPixel(seam + 5, midY).Red;
        PaintSeam(canvas, backdrop, seam, bitmap.Height);
        renderer.Draw(canvas, mild);
        byte mildRed = bitmap.GetPixel(seam + 5, midY).Red;
        PaintSeam(canvas, backdrop, seam, bitmap.Height);
        renderer.Draw(canvas, strong);
        byte strongRed = bitmap.GetPixel(seam + 5, midY).Red;
        Require(off == 0 && strongRed > mildRed + 12, "Larger blur amounts mix distant backdrop pixels more strongly.");
        Require(bitmap.GetPixel(seam + 5, top - 1) == SKColors.Blue, "Backdrop blur stays within the element bounds.");

        var rounded = CreateEffectScene(renderer, 300, 200, element => element.Blur(14).BorderRadius(24));
        PaintSeam(canvas, backdrop, left + 8, bitmap.Height);
        renderer.Draw(canvas, rounded);
        Require(bitmap.GetPixel(left + 8, top + 1) == SKColors.Blue, "Rounded corners clip the backdrop filter.");
        Require(bitmap.GetPixel(left + 9, midY).Red > 0, "The backdrop filter still runs within the rounded shape.");

        var acrylic = CreateEffectScene(renderer, 300, 200, element => element.Acrylic(14, "#8000D030").BorderRadius(24));
        canvas.Clear(SKColors.Black);
        renderer.Draw(canvas, acrylic);
        Require(bitmap.GetPixel(left + 1, top + 1) == SKColors.Black, "Acrylic tint respects its rounded clip.");
        Require(bitmap.GetPixel(seam, midY).Green > 80, "Acrylic paints its configured tint.");

        var translucent = new SKColor(120, 90, 40, 128);
        canvas.Clear(translucent);
        renderer.Draw(canvas, strong);
        Require(Math.Abs(bitmap.GetPixel(seam, midY).Alpha - translucent.Alpha) <= 1,
            "The filtered translucent backdrop replaces the current pixels without doubling their alpha.");
        CheckBackdropReuse();
        Console.WriteLine("Backdrop blur, acrylic, alpha, solid fill, gradient and border passed.");
    }

    private static void CheckBackdropReuse()
    {
        using var renderer = new SkiaRenderer();
        using var reference = new SkiaRenderer();
        using var actual = SKSurface.Create(new SKImageInfo(600, 400));
        using var expected = SKSurface.Create(new SKImageInfo(600, 400));
        using var paint = new SKPaint { Color = new SKColor(210, 55, 45, 178) };
        var blur = CreateEffectScene(renderer, 300, 200, e => e.Blur(8).BorderRadius(18));
        var glass = CreateEffectScene(renderer, 300, 200, e => e.Acrylic(8, "#66232A36").BorderRadius(18));
        var stronger = CreateEffectScene(renderer, 300, 200, e => e.Blur(15).BorderRadius(18));
        int edge = (int)FindBox(blur, "effect").Bounds.X;
        foreach (float scale in new[] { 1f, 1.25f, 2f })
        {
            Check(blur, 150);
            Check(blur, 150);
            Check(blur, 150);
            Check(glass, 150);
            Check(glass, edge - 3);
            Check(glass, edge - 5); // Only the sampling halo changes.
            Check(glass, edge - 5);
            Check(stronger, edge - 5);

            void Check(RenderScene scene, int seam)
            {
                Draw(actual.Canvas, renderer, false);
                Draw(expected.Canvas, reference, true);
                using var a = actual.PeekPixels();
                using var b = expected.PeekPixels();
                Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),
                    $"Raster backdrop reuse matches uncached pixels at {scale}x, seam {seam}.");

                void Draw(SKCanvas canvas, SkiaRenderer target, bool uncached)
                {
                    canvas.ResetMatrix();
                    canvas.Scale(scale);
                    canvas.Translate(.25f, .5f);
                    canvas.Clear(new SKColor(35, 85, 195, 120));
                    canvas.DrawRect(0, 0, seam, 200, paint);
                    if (uncached)
                        canvas.Save();
                    target.Draw(canvas, scene);
                    if (uncached)
                        canvas.Restore();
                }
            }
        }
    }

    private static RenderScene CreateEffectScene(SkiaRenderer renderer, int width, int height,
        Action<FluentElement> configure)
    {
        var scene = new RenderScene();
        var element = FluentElement.Design("effect").Margin(24).Size(width - 64, height - 64);
        configure(element);
        element.Apply(scene);
        scene.Arrange(width, height, renderer);
        return scene;
    }

    private static void PaintSeam(SKCanvas canvas, SKPaint backdrop, int seam, int height)
    {
        canvas.Clear(SKColors.Blue);
        canvas.DrawRect(0, 0, seam, height, backdrop);
    }

    private static void BenchmarkEffects()
    {
        const int width = 480;
        const int height = 300;
        const int frames = 120;
        using var renderer = new SkiaRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        Console.WriteLine($"Raster-only benchmark at {width}×{height}, {frames} warmed draws per material.");
        Console.WriteLine("Managed bytes exclude Skia native allocations, GPU memory and the WinUI host.");

        Benchmark("Gradient and border", element => element.Gradient("#F04243", "#444CE7").Border("#44FFFFFF"));
        Benchmark("Blur 16", element => element.Blur(16).BorderRadius(18));
        Benchmark("Acrylic 16", element => element.Acrylic(16, "#66232A36").BorderRadius(18));
        Benchmark("Blur 16 moving", element => element.Blur(16).BorderRadius(18), moving: true);
        Benchmark("Acrylic 16 moving", element => element.Acrylic(16, "#66232A36").BorderRadius(18), moving: true);

        void Benchmark(string label, Action<FluentElement> configure, bool moving = false)
        {
            var scene = CreateEffectScene(renderer, width, height, configure);
            using var red = new SKPaint { Color = SKColors.Red };
            for (int i = 0; i < 30; i++)
            {
                PaintSeam(surface.Canvas, red, moving ? width / 2 + i : width / 2, height);
                renderer.Draw(surface.Canvas, scene);
            }

            var canvas = surface.Canvas;
            long allocated = 0;
            long drawTicks = 0;
            for (int i = 0; i < frames; i++)
            {
                PaintSeam(canvas, red, moving ? width / 2 + i : width / 2, height);
                long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
                long started = Stopwatch.GetTimestamp();
                renderer.Draw(canvas, scene);
                drawTicks += Stopwatch.GetTimestamp() - started;
                allocated += GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            }

            double millisecondsPerFrame = drawTicks * 1000d / Stopwatch.Frequency / frames;
            Console.WriteLine($"{label,-22} {millisecondsPerFrame:F3} ms/draw, {(double)allocated / frames:F2} managed bytes/draw.");
        }
    }
}
