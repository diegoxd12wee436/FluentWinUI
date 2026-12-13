using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckOutlines()
    {
        const int width = 190;
        const int height = 285;
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        FluentElement.Panel("corners").Size(138, 46).BorderRadius(4).BorderRadius(22, 0, 16, 0)
            .RadialGradient((.4, .5), .7, ("#FFFFFF", 0), ("#888888", 1))
            .Shadow("#CC0055AA", inset: true, offsetX: 6, offsetY: 5, blur: 0)
            .Apply(scene);
        FluentElement.Panel("dash").Size(138, 42).BorderRadius(0, 14, 0, 10)
            .Border("#FFFFFF", BorderLineStyle.Dashed, width: 4).Apply(scene);
        FluentElement.Panel("dot").Size(138, 42).Border(ThemeColor.Text, BorderLineStyle.Dotted, width: 4).Apply(scene);
        FluentElement.Panel("gradient-outline").Size(138, 42).BorderRadius(15, 0, 12, 0).BorderRadius(0)
            .GradientBorder(6, 0, BorderLineStyle.Dashed, ("#FF0000", 0), ("#00FF00", .5), ("#0000FF", 1))
            .Apply(scene);
        FluentElement.Design("custom").Size(138, 30).BorderRadius(0, 15, 0, 10)
            .Draw(context => context.Canvas.DrawColor(SKColors.Yellow)).Apply(scene);
        scene.Arrange(width, height, renderer);
        var asymmetric = FindBox(scene, "corners").Bounds;
        var dash = FindBox(scene, "dash").Bounds;
        var dot = FindBox(scene, "dot").Bounds;
        var gradient = FindBox(scene, "gradient-outline");
        var custom = FindBox(scene, "custom").Bounds;
        Require(gradient.Node.Style.Corners.IsSquare, "A uniform radius replaces the previous corner-specific setting.");

        foreach (int scale in new[] { 1, 2 })
        {
            using var bitmap = new SKBitmap(width * scale, height * scale);
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(scale);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);

            SKColor Pixel(float x, float y) => bitmap.GetPixel((int)(x * scale), (int)(y * scale));
            Require(Pixel(asymmetric.X + 1, asymmetric.Y + 1).Alpha == 0 &&
                Pixel(asymmetric.Right - 2, asymmetric.Y + 2).Alpha == 255 &&
                Pixel(asymmetric.Right - 2, asymmetric.Bottom - 2).Alpha == 0 &&
                Pixel(asymmetric.X + 1, asymmetric.Bottom - 2).Alpha == 255,
                "The gradient and inset shadow use the same clockwise corner order.");
            Require(Pixel(custom.X + 1, custom.Y + 1) == SKColors.Yellow &&
                Pixel(custom.Right - 2, custom.Y + 2).Alpha == 0,
                "Custom drawing observes the corner-specific outline.");

            var dashProfile = ReadPattern(bitmap, dash, scale);
            var dotProfile = ReadPattern(bitmap, dot, scale);
            Require(dashProfile.Gaps >= 3 && dotProfile.Gaps > dashProfile.Gaps &&
                dashProfile.Longest >= 10 * scale && dotProfile.Longest <= 6 * scale,
                "Dashed and dotted strokes have distinct painted runs and transparent gaps.");

            byte red = 0, green = 0, blue = 0;
            for (int i = 2; i < gradient.Bounds.Width - 2; i++)
            {
                var color = Pixel(gradient.Bounds.X + i, gradient.Bounds.Y + 3);
                if (color.Alpha < 245)
                    continue;
                if (i < 22)
                    red = Math.Max(red, color.Red);
                if (Math.Abs(i - gradient.Bounds.Width / 2) < 12)
                    green = Math.Max(green, color.Green);
                if (i > gradient.Bounds.Width - 22)
                    blue = Math.Max(blue, color.Blue);
            }
            Require(red > 225 && green > 215 && blue > 225 &&
                Pixel(gradient.Bounds.X + 50, gradient.Bounds.Y + 13).Alpha == 0,
                "The patterned gradient stroke samples all stops and leaves the interior clear.");
            long allocated = MeasureWarmAllocations(renderer, canvas, scene);
            Require(allocated <= 1024, "Outline rendering exceeded the warm allocation budget.");
            Console.WriteLine($"Advanced outlines at {scale:P0}: {allocated} managed bytes / 256 draws (best of three).");
        }
    }

    private static (int Longest, int Gaps) ReadPattern(SKBitmap bitmap, UiRect bounds, int scale)
    {
        int longest = 0;
        int gaps = 0;
        int run = 0;
        int y = (int)((bounds.Y + 2) * scale);
        int right = (int)((bounds.Right - 20) * scale);
        for (int x = (int)((bounds.X + 20) * scale); x < right; x++)
        {
            if (bitmap.GetPixel(x, y).Alpha >= 230)
            {
                run++;
                longest = Math.Max(longest, run);
            }
            else if (run > 0)
            {
                gaps++;
                run = 0;
            }
        }
        return (longest, gaps);
    }
}
