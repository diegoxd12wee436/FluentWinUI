using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckTextFitting()
    {
        using var renderer = new SkiaRenderer();
        using var actual = new SKBitmap(320, 180);
        using var expected = new SKBitmap(320, 180);
        using var canvas = new SKCanvas(actual);
        using var reference = new SKCanvas(expected);
        var sample = new RenderScene();
        Build("sample", 100).Apply(sample);
        sample.Arrange(320, 180, renderer);
        TextStyle style = FindBox(sample, "label").Node.Style.Typography;

        float wrapWidth = FitWidth("uno dos", "uno dos tres");
        const string paragraph = "uno dos tres";
        var wrapped = Compare(Build(paragraph, wrapWidth).WrapText(), Build("uno dos\ntres", wrapWidth),
            "Wrapping moves the whole next word to the second line.");
        RequireNear(FindBox(wrapped, "label").ContentHeight, renderer.MeasureText("uno dos\ntres", style).Height,
            "Two fitted lines increase the auto label height");
        Require(FindBox(wrapped, "label").Node.Text == paragraph, "Wrapping leaves the original label available.");
        Compare(Build("uno dos\r\n\r\ntres", wrapWidth).WrapText(), Build("uno dos\n\ntres", wrapWidth),
            "Wrapping preserves explicit and empty lines.");

        float ellipsisWidth = FitWidth("ABC…", "ABCD…");
        Compare(Build("ABCDEFGHIJKLMN", ellipsisWidth).TextEllipsis(), Build("ABC…", ellipsisWidth),
            "Horizontal ellipsis keeps only complete fitting characters.");
        Compare(Build("ABCDEFGHIJKLMN", ellipsisWidth).WrapText().WrapText(false).TextEllipsis().TextEllipsis(false),
            Build("ABCDEFGHIJKLMN", ellipsisWidth), "Disabling both options restores clipping.");
        float graphemeWidth = FitWidth("e\u0301…", "e\u0301e\u0301…");
        Compare(Build("e\u0301e\u0301mmmm", graphemeWidth).TextEllipsis(), Build("e\u0301…", graphemeWidth),
            "Ellipsis preserves a complete grapheme.");
        float breakWidth = FitWidth("e\u0301e\u0301", "e\u0301e\u0301e\u0301");
        Compare(Build("e\u0301e\u0301e\u0301", breakWidth).WrapText(), Build("e\u0301e\u0301\ne\u0301", breakWidth),
            "A long word wraps at grapheme boundaries.");
        float heightWidth = FitWidth("uno dos…", "uno dos tres");
        Compare(Build(paragraph, heightWidth).WrapText().TextEllipsis().Height(22), Build("uno dos…", heightWidth).Height(22),
            "Height overflow adds ellipsis to the last visible line.");
        Compare(Build("a long label", Width("…") / 2).TextEllipsis(), Build("", Width("…") / 2),
            "A width smaller than the marker draws no partial ellipsis.");
        Compare(ControlLabel(FluentElement.Checkbox("label"), paragraph, wrapWidth + 58).WrapText(),
            ControlLabel(FluentElement.Checkbox("label"), "uno dos\ntres", wrapWidth + 58),
            "Wrapping reserves room for the checkbox indicator.");
        Compare(ControlLabel(FluentElement.Toggle("label"), paragraph, wrapWidth + 83).WrapText(),
            ControlLabel(FluentElement.Toggle("label"), "uno dos\ntres", wrapWidth + 83),
            "Wrapping reserves room for the toggle track.");
        double sliderHeight = renderer.MeasureText("uno dos\ntres", style).Height + 17;
        Compare(ControlLabel(FluentElement.Slider("label", 0, 10, 1, 5), paragraph, wrapWidth + 24)
                .Height(sliderHeight).WrapText().TextEllipsis(),
            ControlLabel(FluentElement.Slider("label", 0, 10, 1, 5), "uno dos\ntres", wrapWidth + 24).Height(sliderHeight),
            "The slider track leaves room for both fitted lines.");

        var resizeScene = new RenderScene();
        FluentElement.Panel("label").Text("uno dos tres cuatro cinco seis siete ocho nueve")
            .LineHeight(22).FontSize(18).WrapText().TextEllipsis().Apply(resizeScene);
        resizeScene.Arrange(130, 150, renderer);
        float narrowHeight = FindBox(resizeScene, "label").ContentHeight;
        resizeScene.Arrange(265, 150, renderer);
        Require(FindBox(resizeScene, "label").ContentHeight < narrowHeight,
            "A width change recomputes the number of lines.");
        long redrawBytes = MeasureWarmAllocations(renderer, canvas, resizeScene);
        for (int i = 0; i < 128; i++)
            ResizeAndDraw(130 + i % 2 * 135);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 256; i++)
            ResizeAndDraw(130 + i % 2 * 135);
        long resizeBytes = GC.GetAllocatedBytesForCurrentThread() - start;

        start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 256; i++)
            ResizeAndDraw(131 + i * .25f);
        long newWidthBytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Require(redrawBytes <= 1024 && resizeBytes <= 1024,
            "Cached fitted runs keep warm draw and layout within their managed allocation budget.");
        for (int i = 0; i < 320; i++)
            ResizeAndDraw(195 + i * .25f);
        Require(renderer.CachedTextRunCount < 512, "Nearby widths reuse fitted lines across resize steps.");
        CheckFitIntervals();
        CheckDeferredText();
        for (int i = 0; i < 550; i++)
            renderer.MeasureText($"Distinct label {i}", style);
        Require(renderer.CachedTextRunCount == 512, "Distinct labels keep the text cache bounded.");
        ResizeAndDraw(274.8f);
        Console.WriteLine($"Text fitting, managed bytes / 256 frames: redraw {redrawBytes}, cached resize {resizeBytes}, new widths {newWidthBytes}.");

        static FluentElement Build(string text, float width) => ControlLabel(FluentElement.Panel("label"), text, width);

        void CheckDeferredText()
        {
            using var cached = new SkiaRenderer();
            using var fresh = new SkiaRenderer();
            const string text = "👩🏽‍💻 e\u0301 שלום مرحبا 🇨🇷 abcdefghijklmnopqrstuvwxyz";
            var scene = LayoutText(cached, text, e => e.Size(114, 44).FontSize(17).Bold().Italic()
                .LetterSpacing(.35).WrapText().TextEllipsis());
            var typography = FindBox(scene, "label").Node.Style.Typography;
            cached.MeasureText(text, typography, 114, 44);
            // Evict the font after measuring but before the first draw.
            for (int i = 0; i < 70; i++)
                Measure(cached, "abc", e => e.FontSize(10 + i));
            Require(cached.CachedFontCount == 64, "Font metrics and advances share the font budget.");
            SamePixels();
            for (int i = 0; i < 1100; i++)
                cached.MeasureText($"{i} {text}", typography, 114, 44);
            Require(cached.CachedTextRunCount == 512, "Evicted measurements release their line storage.");
            SamePixels();
            // A long tracked line exercises the non-stack path for both ellipsis and positions.
            scene = LayoutText(cached, new string('i', 700), e => e.Size(1500, 24).FontSize(14)
                .TextAlign(TextAlignment.Right).LetterSpacing(.5).TextEllipsis());
            scene.Arrange(1600, 60, cached);
            Require(FindBox(scene, "label").Bounds.Width == 1500, "Long ellipsis uses the requested width.");
            SamePixels();

            void SamePixels()
            {
                canvas.Clear(SKColors.Transparent);
                reference.Clear(SKColors.Transparent);
                cached.Draw(canvas, scene);
                fresh.Draw(reference, scene);
                Require(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),
                    "First and repeated draws after eviction agree with a fresh renderer.");
            }
        }

        void CheckFitIntervals()
        {
            var label = Build("e\u0301cho 1234 abc\r\nOtra línea con palabras", 120).WrapText().TextEllipsis();
            var probe = new RenderScene();
            label.Apply(probe);
            probe.Arrange(320, 180, renderer);
            var node = FindBox(probe, "label").Node;
            for (int i = 0; i < 80; i++)
            {
                using var fresh = new SkiaRenderer();
                float width = 8 + i * 1.75f;
                float height = i < 40 ? 22 : 44;
                Require(renderer.MeasureText(node.Text, node.Style.Typography, width, height) ==
                    fresh.MeasureText(node.Text, node.Style.Typography, width, height),
                    "Reused grapheme and ellipsis boundaries agree with fresh measurement.");
            }
        }

        static FluentElement ControlLabel(FluentElement element, string text, float width) =>
            element.Text(text).Width(width).FontSize(18).LineHeight(22).LetterSpacing(1);

        float Width(string text) => renderer.MeasureText(text, style).Width;
        float FitWidth(string fits, string overflows) => (Width(fits) + Width(overflows)) / 2;

        RenderScene Compare(FluentElement fitted, FluentElement plain, string message)
        {
            var scene = new RenderScene();
            var referenceScene = new RenderScene();
            fitted.Apply(scene);
            plain.Apply(referenceScene);
            scene.Arrange(actual.Width, actual.Height, renderer);
            referenceScene.Arrange(expected.Width, expected.Height, renderer);
            canvas.Clear(SKColors.Transparent);
            reference.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            renderer.Draw(reference, referenceScene);
            Require(actual.Pixels.AsSpan().SequenceEqual(expected.Pixels), message);
            return scene;
        }

        void ResizeAndDraw(float width)
        {
            resizeScene.Arrange(width, 150, renderer);
            renderer.Draw(canvas, resizeScene);
        }
    }
}
