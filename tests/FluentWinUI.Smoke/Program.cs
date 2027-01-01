using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static int Main(string[] args)
    {
        try
        {
            CheckGlobalValidation();
            CheckGlobalVisibility();
            CheckGlobalLayoutChart();
            CheckReviewInternationalText();
            if (args.Contains("--bench-global-visibility", StringComparer.Ordinal))
            {
                BenchmarkGlobalVisibility();
                return 0;
            }
            if (args.Contains("--global-properties", StringComparer.Ordinal))
            {
                GlobalPropertyProbe.Run(0x6D2B79F5u, 192);
                GlobalPropertyProbe.Run(0xA5C31E27u, 128);
                return 0;
            }
            CheckReviewBackIdentity();
            CheckReviewLayoutChart();
            CheckReviewProjectedPopups();
            CheckReviewTextFallback();
            if (args.Contains("--review-popups", StringComparer.Ordinal)) return 0;
            CheckCompactChart();
            if (args.Contains("--compact-chart", StringComparer.Ordinal)) return 0;
            CheckCompactRegressions();
            if (args.Contains("--compact-extra", StringComparer.Ordinal)) return 0;
            CheckCompactLayout();
            if (args.Contains("--compact-layout", StringComparer.Ordinal)) return 0;
            CheckCompactText();
            if (args.Contains("--compact-text", StringComparer.Ordinal)) return 0;
            CheckRootClient();
            CheckFocusVisibleModality();
            CheckContainerFocusOverlay();
            CheckReviewOcclusion();
            if (args.Contains("--review-occlusion", StringComparer.Ordinal)) return 0;
            CheckPlanes();
            if (args.Contains("--planes", StringComparer.Ordinal)) return 0;
            if (args.Contains("--benchmark-input", StringComparer.Ordinal))
            {
                BenchmarkInput();
                return 0;
            }
            if (args.Contains("--benchmark-text", StringComparer.Ordinal))
            {
                BenchmarkText();
                return 0;
            }
            if (args.Contains("--benchmark-images", StringComparer.Ordinal))
            {
                BenchmarkImages();
                return 0;
            }
            if (args.Contains("--benchmark-layout", StringComparer.Ordinal))
            {
                BenchmarkLayout();
                return 0;
            }
            if (args.Contains("--audit-regressions", StringComparer.Ordinal))
            {
                CheckAuditRegressions();
                CheckAdversarialRegressions();
                return 0;
            }
            CheckAuditRegressions();
            CheckAdversarialRegressions();
            CheckPointerAndRaster();
            CheckFluentApi();
            CheckModernApi();
            CheckFluentDesign();
            CheckThemeColors();
            CheckDpiScales();
            CheckCustomDrawing();
            CheckVisualLayers();
            CheckInputReuse();
            CheckTransitions();
            CheckTypography();
            CheckTextFitting();
            CheckTextTrace();
            CheckEffects();
            CheckGradientFills();
            CheckShadows();
            CheckOutlines();
            CheckLayout();
            CheckPaintValues();
            CheckPaintMotion();
            CheckVirtualLists();
            CheckScrollContent();
            CheckLayoutReuse();
            CheckRecomposition();
            CheckGpuCardsAndControls();
            CheckImageFiles();
            if (args.Contains("--benchmark", StringComparer.Ordinal))
            {
                BenchmarkUpdates();
                BenchmarkEffects();
            }
            Console.WriteLine("All FluentWinUI smoke checks passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void CheckPointerAndRaster()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(320, 180);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        var panel = FluentElement.Design("panel");
        int clicks = 0;
        FluentElement.Design("save").AsButton().Text("Guardar").OnClick(() => clicks++).Apply(panel);
        panel.Apply(scene);
        scene.Arrange(320, 180, renderer);

        Require(scene.Boxes.Length == 2, "Mounting a panel also mounts its child.");
        var box = FindBox(scene, "save");
        var (x, y) = Center(box);
        Require(scene.MovePointer(x, y), "Entering a button changes its hover state.");
        Require(scene.Hovered == box.Node, "Hit testing locates the child button.");
        Require(!scene.MovePointer(x + 1, y), "Moving within a button does not change its hover state.");
        Require(scene.PressPointer(x, y), "A button can be pressed.");
        scene.ReleasePointer(x, y)?.Invoke();
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1, "A press activates its callback exactly once.");

        scene.PressPointer(x, y);
        Require(scene.ReleasePointer(-1, y) is null, "Releasing outside cancels a press.");
        scene.PressPointer(x, y);
        Require(scene.CancelPointer(), "Canceling a captured pointer resets its state.");
        Require(scene.ReleasePointer(x, y) is null, "A canceled press cannot activate on release.");

        scene.MovePointer(x, y);
        scene.Arrange(320, y - 1, renderer);
        Require(scene.Hovered is null, "Resizing clears hover outside the visible viewport.");
        Require(!scene.PressPointer(x, y), "Clipped content cannot receive a press.");
        scene.Arrange(320, 180, renderer);
        scene.MovePointer(-1, -1);

        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        var fill = bitmap.GetPixel((int)box.Bounds.X + 10, (int)y);
        var background = scene.Palette[ThemeColor.Button];
        Require(fill == new SKColor(background.Red, background.Green, background.Blue, background.Alpha),
            "The raster contains the themed button fill.");
        Require(bitmap.GetPixel(0, 0).Alpha == 0, "Pixels outside the button stay transparent.");
        var foreground = scene.Palette[ThemeColor.Text];
        Require(ContainsPixel(bitmap, box.Bounds, new SKColor(foreground.Red, foreground.Green, foreground.Blue, foreground.Alpha)),
            "The raster contains the themed button label.");

        long allocatedBytes = MeasureWarmAllocations(renderer, canvas, scene);
        Console.WriteLine($"Raster and pointer passed. Warm draw: {allocatedBytes} managed bytes / 256 draws (best of three).");
        Require(allocatedBytes <= 1024, "Warm drawing exceeded the managed allocation budget.");
    }

    private static void CheckTransitions()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        FluentElement.Design("save").AsButton().Text("Guardar")
            .Animate(AnimationCurve.Linear, 100).Apply(scene);
        scene.Arrange(320, 180);
        var button = FindBox(scene, "save");
        var (x, y) = Center(button);

        scene.MovePointer(x, y);
        Require(scene.HasActiveAnimations, "The hover starts a transition.");
        clock.Advance(40);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(button.Node).Hover, .4f, "Linear hover after 40 ms");

        scene.MovePointer(-1, y);
        RequireNear(scene.GetVisualState(button.Node).Hover, .4f, "Reversing hover starts at the displayed value");
        clock.Advance(50);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(button.Node).Hover, .2f, "Reversed hover after 50 ms");

        scene.MovePointer(x, y);
        RequireNear(scene.GetVisualState(button.Node).Hover, .2f, "Reentering does not jump");
        clock.Advance(100);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(button.Node).Hover, 1, "Hover reaches its target");
        Require(!scene.HasActiveAnimations, "Settled hover stops the animation clock.");

        scene.PressPointer(x, y);
        clock.Advance(50);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(button.Node).Press, .5f, "Press progresses independently of hover");
        scene.ReleasePointer(x, y);
        RequireNear(scene.GetVisualState(button.Node).Press, .5f, "Releasing reverses the press from its current value");
        clock.Advance(100);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(button.Node).Press, 0, "Press returns to zero");
        Require(!scene.HasActiveAnimations, "Settled press stops the animation clock.");

        RequireNear(SampleCurve(AnimationCurve.EaseIn, 50), .3154f, "EaseIn midpoint");
        RequireNear(SampleCurve(AnimationCurve.EaseOut, 50), .6846f, "EaseOut midpoint");
        RequireNear(SampleCurve(AnimationCurve.CubicBezier(0, 0, 1, 1), 50), .5f, "Linear Bézier midpoint");
        Require(SampleCurve(AnimationCurve.Spring, 32) > 1, "Spring overshoots.");
        RequireNear(SampleCurve(AnimationCurve.Spring, 100), 1, "Spring ends exactly at the target");
        Console.WriteLine("Animation passed.");
    }

    private static float SampleCurve(AnimationCurve curve, int elapsedMilliseconds)
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        FluentElement.Design("target").AsButton().Animate(curve, 100).Apply(scene);
        scene.Arrange(320, 180);
        var target = FindBox(scene, "target");
        var (x, y) = Center(target);
        scene.MovePointer(x, y);
        clock.Advance(elapsedMilliseconds);
        scene.AdvanceAnimations();
        return scene.GetVisualState(target.Node).Hover;
    }

    private static void CheckTypography()
    {
        using var renderer = new SkiaRenderer();
        const string sample = "Fluent 123";
        var normal = Measure(renderer, sample, element => element.FontSize(20));
        var large = Measure(renderer, sample, element => element.FontSize(45));
        Require(normal.Width > 0 && normal.Height > 0, "Text has measurable advances and height.");
        Require(large.Width > normal.Width && large.Height > normal.Height, "Larger fonts change both metrics.");

        var singleLine = Measure(renderer, "First", element => element.FontSize(20).LineHeight(35));
        var twoLines = Measure(renderer, "First\r\nSecond", element => element.FontSize(20).LineHeight(35));
        RequireNear(twoLines.Height - singleLine.Height, 35, "CRLF advances exactly one line");

        const string combinedText = "a\u0301b";
        var untracked = Measure(renderer, combinedText, element => element.FontSize(20));
        var tracked = Measure(renderer, combinedText, element => element.FontSize(20).LetterSpacing(5));
        RequireNear(tracked.Width - untracked.Width, 5, "Tracking separates grapheme clusters once");

        string fontsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string fontFile = Path.Combine(fontsDirectory, "consola.ttf");
        if (!OperatingSystem.IsWindows() || !File.Exists(fontFile))
        {
            Console.WriteLine("Font file check skipped because the Windows Consolas font is unavailable.");
        }
        else
        {
            var installed = Measure(renderer, sample, element => element.Font("Consolas", 24));
            var fromFile = LayoutText(renderer, sample, element => element.FontFile(fontFile, 24));
            var fromFileStyle = FindBox(fromFile, "label").Node.Style.Typography;
            var fromFileMeasurement = renderer.MeasureText(sample, fromFileStyle);
            RequireNear(fromFileMeasurement.Width, installed.Width, "The font file renders the explicitly selected family");

            var boldFile = LayoutText(renderer, sample, element => element.FontFile(fontFile, 24).Bold());
            Require(CountInkPixels(renderer, boldFile) > CountInkPixels(renderer, fromFile),
                "Bold increases the visible pixel coverage of the regular font file.");
        }

        Console.WriteLine("Typography passed.");
    }

    private static TextMeasurement Measure(SkiaRenderer renderer, string text, Action<FluentElement> configure)
    {
        var scene = LayoutText(renderer, text, configure);
        return renderer.MeasureText(text, FindBox(scene, "label").Node.Style.Typography);
    }

    private static RenderScene LayoutText(SkiaRenderer renderer, string text, Action<FluentElement> configure)
    {
        var scene = new RenderScene();
        var label = FluentElement.Design("label").Text(text);
        configure(label);
        label.Apply(scene);
        scene.Arrange(400, 160, renderer);
        return scene;
    }

    private static int CountInkPixels(SkiaRenderer renderer, RenderScene scene)
    {
        using var bitmap = new SKBitmap(400, 160);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);

        int ink = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 0)
                    ink++;
            }
        }

        return ink;
    }

    private static bool ContainsPixel(SKBitmap bitmap, UiRect bounds, SKColor color)
    {
        int left = Math.Max(0, (int)bounds.X);
        int top = Math.Max(0, (int)bounds.Y);
        int right = Math.Min(bitmap.Width, (int)(bounds.X + bounds.Width));
        int bottom = Math.Min(bitmap.Height, (int)(bounds.Y + bounds.Height));
        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++)
            {
                if (bitmap.GetPixel(x, y) == color)
                    return true;
            }
        }

        return false;
    }

    private static long MeasureWarmAllocations(SkiaRenderer renderer, SKCanvas canvas, RenderScene scene)
    {
        for (int i = 0; i < 128; i++)
            renderer.Draw(canvas, scene);

        long lowest = long.MaxValue;
        for (int sample = 0; sample < 3; sample++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 256; i++)
                renderer.Draw(canvas, scene);

            lowest = Math.Min(lowest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return lowest;
    }

    private static LayoutBox FindBox(RenderScene scene, string id)
    {
        foreach (var box in scene.Boxes)
        {
            if (box.Node.Id == id)
                return box;
        }

        throw new InvalidOperationException($"No layout box found for '{id}'.");
    }

    private static (float X, float Y) Center(LayoutBox box) =>
        (box.Bounds.X + box.Bounds.Width / 2, box.Bounds.Y + box.Bounds.Height / 2);

    private static void RequireNear(float actual, float expected, string description) =>
        Require(Math.Abs(actual - expected) <= .005f, $"{description} expected {expected}, got {actual}.");

    private static void Require(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException(description);
    }

    private sealed class TestClock : TimeProvider
    {
        private long _milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _milliseconds;
        public void Advance(int milliseconds) => _milliseconds += milliseconds;
    }
}
