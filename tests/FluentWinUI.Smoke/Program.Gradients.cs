using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckGradientFills()
    {
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        GradientStop[] stops = [("#FF0000", 0), ("#00FF00", .5), ("#0000FF", 1)];
        FluentElement.Button("linear").Size(180, 44).BorderRadius(10).Gradient(0, stops).Apply(scene);
        stops[1] = ("#FFFFFF", .5);
        FluentElement.Panel("radial").Size(150, 66).BorderRadius(8)
            .RadialGradient((.3, .5), .45, ("#FFFFFF", 0), ("#0000FF", 1)).Apply(scene);
        FluentElement.Panel("ring").Size(78, 78).Overlay().Padding(10).BorderRadius(39)
            .ConicGradient((.5, .5), -90, ("#FF0000", 0), ("#FF0000", .25), ("#00FF00", .25),
                ("#00FF00", .5), ("#0000FF", .5), ("#0000FF", .75), ("#FFFF00", .75), ("#FFFF00", 1))
            .Child(FluentElement.Panel("ring-center").Size(58, 58).BorderRadius(29).Background("#FFFFFF"))
            .Apply(scene);
        scene.Arrange(280, 260, renderer);
        var linear = FindBox(scene, "linear").Bounds;
        var radial = FindBox(scene, "radial").Bounds;
        var ring = FindBox(scene, "ring").Bounds;

        foreach (int scale in new[] { 1, 2 })
        {
            using var bitmap = new SKBitmap(280 * scale, 260 * scale);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(scale);
            renderer.Draw(canvas, scene);

            SKColor Pixel(float x, float y) => bitmap.GetPixel((int)(x * scale), (int)(y * scale));
            float x = linear.X + linear.Width / 2;
            float y = linear.Y + linear.Height / 2;
            Require(Pixel(linear.X + 10, y).Red > 215 && Pixel(x, y).Green > 245 &&
                Pixel(linear.Right - 10, y).Blue > 215, "The linear fill samples all three stops.");
            Require(Pixel(linear.X + 1, linear.Y + 1).Alpha == 0, "Gradient fill respects rounded corners.");

            x = radial.X + radial.Width * .3f;
            y = radial.Y + radial.Height / 2;
            var horizontal = Pixel(x + 13, y);
            var vertical = Pixel(x, y + 13);
            Require(Pixel(x, y).Red > 240 && Pixel(x + 40, y) == SKColors.Blue &&
                Math.Abs(horizontal.Red - vertical.Red) <= 3, "The radial fill stays circular with an offset center.");

            x = ring.X + ring.Width / 2;
            y = ring.Y + ring.Height / 2;
            Require(Pixel(x + 24, y - 24) == SKColors.Red && Pixel(x + 24, y + 24) == SKColors.Lime &&
                Pixel(x - 24, y + 24) == SKColors.Blue && Pixel(x - 24, y - 24) == SKColors.Yellow &&
                Pixel(x, y) == SKColors.White, "Conic hard stops sweep clockwise around the ring.");
        }

        try
        {
            FluentElement.Design("invalid").Gradient(0, ("#FFFFFF", .8), ("#000000", .2));
            throw new InvalidOperationException("Stops out of order were accepted.");
        }
        catch (ArgumentException) { }

        CheckAnimatedGradient(renderer);
        CheckConicBorder(renderer);
        CheckGradientScrollOcclusion(renderer);
        Console.WriteLine("Multipoint linear, radial and conic gradients passed at 100% and 200% DPI.");
    }

    private static void CheckConicBorder(SkiaRenderer renderer)
    {
        GradientStop[] stops = [("#FF0000", 0), ("#FF0000", .25), ("#00FF00", .25),
            ("#00FF00", .5), ("#0000FF", .5), ("#0000FF", .75), ("#FFFF00", .75), ("#FFFF00", 1)];
        SKColor[] colors = [SKColors.Red, SKColors.Yellow, SKColors.Blue, SKColors.Lime];
        int calls = 0;
        FluentElement Ring() => FluentElement.Button("ring").AutomationName("Guardar").OnClick(() => calls++)
            .Size(112, 48).Background("#121A30").BorderRadius(20, 4, 14, 8)
            .ConicBorder(2, Motion.Loop(0, 360, 4), stops);
        using var sheet = new SKBitmap(1500, 540);
        using var output = new SKCanvas(sheet);
        output.Clear(new SKColor(42, 48, 66));
        int row = 0;
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var clock = new TestClock();
            var scene = new RenderScene(clock);
            scene.Mount(Ring().Margin(24));
            scene.Arrange(160, 96, renderer);
            var box = FindBox(scene, "ring");
            var b = box.Bounds;
            using var bitmap = new SKBitmap((int)(160 * scale), (int)(96 * scale));
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(scale);
            void Draw()
            {
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas, scene);
            }
            SKColor Pixel(float x, float y) => bitmap.GetPixel((int)((b.X + x) * scale), (int)((b.Y + y) * scale));
            for (int quarter = 0; quarter < 4; quarter++)
            {
                Draw();
                Require(scene.HasActiveAnimations && Pixel(111, 30) == colors[quarter] &&
                    Pixel(56, 24) == new SKColor(18, 26, 48) && Pixel(0, 0).Alpha == 0 &&
                    Pixel(108, 4).Alpha == 255 && Pixel(109, 30) == new SKColor(18, 26, 48),
                    $"Animated inner border, quarter {quarter}, scale {scale}, edge {Pixel(111, 30)}.");
                output.DrawBitmap(bitmap, quarter * 300 + 150 - (b.X + 56) * scale,
                    row * 135 + 67 - (b.Y + 24) * scale, SKSamplingOptions.Default);
                clock.Advance(1000);
            }
            row++;
            scene.PaintMotionEnabled = false;
            Draw();
            Require(!scene.HasActiveAnimations && Pixel(111, 30) == colors[0], "Reduced motion uses angle zero.");
            float x = b.X + 1, y = b.Y + 24;
            Require(scene.Boxes.Length == 1 && box.Node.AutomationName == "Guardar" &&
                scene.PressPointer(x, y) && scene.Focused == box.Node, "The outer two DIPs belong to the same button.");
            scene.ReleasePointer(x, y)?.Invoke();
            Require(calls == row && !scene.MoveFocus(false), "One activation and one tab stop.");
            Draw();
            Require(Pixel(111, 30) == colors[0] && Pixel(108, 30) != new SKColor(18, 26, 48),
                "The focus outline remains distinct from the animated ring.");
            output.DrawBitmap(bitmap, 1350 - (b.X + 56) * scale, (row - 1) * 135 + 67 - (b.Y + 24) * scale,
                SKSamplingOptions.Default);
            scene.Unmount();
            scene.PaintMotionEnabled = true;
            scene.Mount(Ring().Margin(24).Enabled(false));
            scene.Arrange(160, 96, renderer);
            Require(!scene.MoveFocus(false) && !scene.PressPointer(x, y) &&
                !scene.Activate(FindBox(scene, "ring").Node), "Disabled rings cannot be activated.");
            scene.Unmount();
            scene.Mount(FluentElement.Panel("clip").Margin(24).Size(112, 16).Child(Ring()));
            scene.Arrange(160, 96, renderer);
            Draw();
            Require(scene.HasActiveAnimations && Pixel(1, 24).Alpha == 0, "Parent clips the lower border.");
            scene.Arrange(160, 8, renderer);
            Draw();
            Require(!scene.HasActiveAnimations, "Leaving the viewport releases the border clock.");
            scene.Unmount();
        }
        SaveReview(sheet, "ConicBorder");
        foreach (Action invalid in new Action[] {
            () => Ring().ConicBorder(-1, 0, stops), () => Ring().ConicBorder(1, double.NaN, stops),
            () => Ring().ConicBorder(1, 0, ("#FFFFFF", .8), ("#000000", .2)) })
        {
            try { invalid(); throw new InvalidOperationException("Invalid conic border accepted."); }
            catch (ArgumentException) { }
        }
    }

    private static void SaveReview(SKBitmap sheet, string name)
    {
        if (!Environment.GetCommandLineArgs().Contains("--capture")) return;
        Directory.CreateDirectory("artifacts/ui-review");
        using var file = File.Create($"artifacts/ui-review/{name}.png");
        Require(sheet.Encode(file, SKEncodedImageFormat.Png, 100), "Save the render review.");
    }

    private static void CheckAnimatedGradient(SkiaRenderer renderer)
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        var angle = Motion.Loop(0, 360, seconds: 1.2);
        FluentElement.Button("animated").Size(108, 48).Gradient(angle, ("#FF0000", 0), ("#0000FF", 1)).Apply(scene);
        scene.Arrange(160, 124, renderer);
        using var bitmap = new SKBitmap(160, 124);
        using var canvas = new SKCanvas(bitmap);
        renderer.Draw(canvas, scene);
        Require(scene.HasActiveAnimations && bitmap.GetPixel(11, 24).Red > 210,
            "The animated gradient begins with its first stop on the left.");
        clock.Advance(600);
        renderer.Draw(canvas, scene);
        Require(bitmap.GetPixel(11, 24).Blue > 210,
            "Changing the gradient angle leaves the box stationary and reverses its colors.");

        for (int i = 0; i < 128; i++)
        {
            clock.Advance(17);
            renderer.Draw(canvas, scene);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 256; i++)
        {
            clock.Advance(17);
            renderer.Draw(canvas, scene);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated <= 1024, "Changing the gradient angle must reuse the shader.");
        Console.WriteLine($"Animated gradient: {allocated} managed bytes / 256 draws.");
    }

    private static void CheckGradientScrollOcclusion(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        FluentElement.Panel("overlay").Overlay().Child(
            FluentElement.VirtualList("rows", 100, 20, i => FluentElement.Design($"row-{i}")).Size(120, 80),
            FluentElement.Panel("cover").Size(60, 80).RadialGradient((.5, .5), .5, ("#010101", 0), ("#FFFFFF", 1)),
            FluentElement.Panel("translucent-cover").Size(60, 80).Margin(60, 0, 0, 0).Background("#010101")
                .Gradient(0, ("#00010101", 0), ("#80FFFFFF", 1)))
            .Apply(scene);
        scene.Arrange(220, 160, renderer);
        var viewport = scene.ScrollViewports[0];
        Require(!scene.CanScrollAt(viewport, viewport.Bounds.X + 20, viewport.Bounds.Y + 20) &&
            scene.CanScrollAt(viewport, viewport.Bounds.X + 80, viewport.Bounds.Y + 20),
            "An opaque gradient blocks the list wheel while a translucent gradient does not.");
    }
}
