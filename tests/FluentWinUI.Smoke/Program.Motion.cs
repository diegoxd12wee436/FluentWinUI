using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckPaintMotion()
    {
        var loop = Motion.Loop(0, 360, seconds: 1.2);
        Require(loop.Sample(TimeSpan.Zero) == 0 && loop.Sample(TimeSpan.FromSeconds(.6)) == 180 &&
            loop.Sample(TimeSpan.FromSeconds(1.2)) == 0, "A loop starts, reaches its midpoint and wraps.");
        var backAndForth = Motion.PingPong(10, 30, seconds: .6);
        Require(backAndForth.Sample(TimeSpan.FromSeconds(.6)) == 30 &&
            backAndForth.Sample(TimeSpan.FromSeconds(.9)) == 20 &&
            backAndForth.Sample(TimeSpan.FromSeconds(1.2)) == 10, "Ping-pong reverses during the second leg.");
        var delayed = Motion.Delay(.6, Motion.Delay(.3, loop));
        Require(delayed.Sample(TimeSpan.FromSeconds(.85)) == 0 &&
            delayed.Sample(TimeSpan.FromSeconds(1.5)) == 180, "Delay holds the starting value before playback.");

        var clock = new TestClock();
        var scene = new RenderScene(clock);
        bool visible = false;
        FluentElement.Design("hand").Size(40, 8).Background("#FF0000").Rotate(loop)
            .Visibility(() => visible ? ElementVisibility.Visible : ElementVisibility.Collapsed)
            .Apply(scene);

        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(150, 110);
        using var canvas = new SKCanvas(bitmap);
        ArrangeAndDraw();
        Require(!scene.HasActiveAnimations, "A collapsed motion does not request frames.");
        clock.Advance(900);
        visible = true;
        ArrangeAndDraw();
        var bounds = FindBox(scene, "hand").Bounds;
        int x = (int)bounds.X;
        int y = (int)bounds.Y;
        Require(scene.HasActiveAnimations && bitmap.GetPixel(x + 4, y + 4) == SKColors.Red,
            "A visible motion begins at its first pose.");
        clock.Advance(300);
        Draw();
        Require(bitmap.GetPixel(x + 4, y + 4).Alpha == 0 &&
            bitmap.GetPixel(x + 20, y + 19) == SKColors.Red,
            "A quarter of the loop rotates the bar by 90 degrees without arranging again.");

        long allocated = MeasureWarmAllocations(renderer, canvas, scene);
        Require(allocated <= 1024, "A running motion exceeded the warm drawing allocation budget.");
        scene.PaintMotionEnabled = false;
        Draw();
        Require(!scene.HasActiveAnimations && bitmap.GetPixel(x + 4, y + 4) == SKColors.Red,
            "Reduced motion draws its first pose and releases the frame clock.");

        scene.PaintMotionEnabled = true;
        Draw();
        visible = false;
        ArrangeAndDraw();
        Require(!scene.HasActiveAnimations, "Collapsing a running motion releases the frame clock.");

        var clipped = new RenderScene(clock);
        FluentElement.Panel("clip").Size(100, 12)
            .Child(FluentElement.Design("hidden-by-clip").Size(28, 20).Margin(0, 34, 0, 0).Rotate(loop))
            .Apply(clipped);
        FluentElement.Design("outside").Size(28, 20).Margin(0, 220, 0, 0).Rotate(loop).Apply(clipped);
        clipped.Arrange(bitmap.Width, bitmap.Height, renderer);
        renderer.Draw(canvas, clipped);
        Require(!clipped.HasActiveAnimations, "Neither a fully clipped nor offscreen motion requests frames.");

        var pulse = new RenderScene(clock);
        FluentElement.Design("pulse").Margin(24).Size(20, 20).Background("#FF0000")
            .Opacity(Motion.PingPong(0, 1, seconds: .6)).Scale(Motion.PingPong(1, 2, seconds: .6))
            .Apply(pulse);
        pulse.Arrange(bitmap.Width, bitmap.Height, renderer);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, pulse);
        Require(pulse.HasActiveAnimations && bitmap.GetPixel(34, 34).Alpha == 0,
            "A visible opacity motion can start transparent and still request frames.");
        clock.Advance(600);
        renderer.Draw(canvas, pulse);
        Require(bitmap.GetPixel(19, 34) == SKColors.Red, "Opacity and scale are sampled against the same clock.");
        Console.WriteLine($"Paint motion and visibility passed. Warm draw: {allocated} managed bytes / 256 draws (best of three).");

        void Draw()
        {
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
        }

        void ArrangeAndDraw()
        {
            scene.Arrange(bitmap.Width, bitmap.Height, renderer);
            Draw();
        }
    }
}
