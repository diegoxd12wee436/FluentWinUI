using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void DrawingGoals()
    {
        var clock = new TestClock();
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(320, 240);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene(clock);
        (double Seconds, double Progress) raw = (-1, -1), shapes = (-1, -1);
        FluentElement.Panel("static").Size(36, 36).Shapes(d => shapes = (d.ElapsedSeconds, d.Progress)).Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        renderer.Draw(canvas, scene);
        Require(!scene.HasActiveAnimations && shapes == (0, 0), "Static drawings do not request animation frames.");

        scene = new RenderScene(clock);
        FluentElement.Panel("shapes").Size(36, 36).Animate(2).Shapes(d =>
        {
            shapes = (d.ElapsedSeconds, d.Progress);
            d.Circle(d.Progress * 30, 18, 3);
        }).Apply(scene);
        FluentElement.Panel("draw").Size(36, 36).Draw(d => raw = (d.ElapsedSeconds, d.Progress)).Animate(2).Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        renderer.Draw(canvas, scene);
        Require(scene.HasActiveAnimations && raw == shapes && raw == (0, 0), "Visible drawings start at zero.");
        clock.Advance(500);
        renderer.Draw(canvas, scene);
        Require(raw == shapes && raw == (.5, .25), "Draw and Shapes use one sampled scene clock.");
        clock.Advance(2000);
        renderer.Draw(canvas, scene);
        Require(raw == shapes && raw == (2.5, .25), "Progress loops while elapsed time continues.");
        scene.PaintMotionEnabled = false;
        renderer.Draw(canvas, scene);
        Require(!scene.HasActiveAnimations && raw == shapes && raw == (0, 0), "Reduced motion holds the first pose.");
        clock.Advance(3000);
        scene.PaintMotionEnabled = true;
        renderer.Draw(canvas, scene);
        clock.Advance(1000);
        renderer.Draw(canvas, scene);
        Require(scene.HasActiveAnimations && raw == shapes && raw == (1, .5), "Re-enabling starts a fresh cycle.");
        long allocated = MeasureWarmAllocations(renderer, canvas, scene);
        Require(allocated <= 1024, "Animated drawing exceeded the warm draw allocation budget.");
        foreach (int size in new[] { 64, 110, 180 })
        {
            canvas.Clear();
            scene.Mount(FluentElement.Panel("illustration").Size(size,size).Shapes(d =>
                d.Gradient(0,0,d.Width,d.Height,"#052842","#378392")
                    .Text("A",2,15).Curve(0,20,5,7,12,15).Curve(1,1,3,9,7,10,15,1)
                    .Arc(10,10,5,90,90).Path("M0 0 L6 0 L0 6 Z")
                    .Svg("missing-test.svg",0,0,8,8)
                    .Circle(d.X(50),d.Y(50),d.Radius(10),"#FF0000")));
            scene.Arrange(320,240,renderer);
            renderer.Draw(canvas,scene);
            Require(bitmap.GetPixel(size/2,size/2) == SKColors.Red, "relative center");
        }
        Console.WriteLine($"Drawing clock passed. Warm draw: {allocated} managed bytes / 256 draws (best of three).");
    }
}
