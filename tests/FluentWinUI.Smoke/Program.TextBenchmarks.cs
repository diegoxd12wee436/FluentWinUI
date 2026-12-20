using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static readonly string[] TextSamples = [
        "Detalle del pedido y próxima entrega con varias palabras para ajustar",
        "e\u0301cho 👩🏽‍💻 👨‍👩‍👧‍👦 🇨🇷 ☕️ 1️⃣ emoji y caracteres combinados",
        "مرحبا بالعالم שלום עולם 123 \u200fالنص العربي مع الأرقام",
        "uno\u00a0dos  tres\u2007cuatro\u202fcinco\r\n\r\nseis\u2028siete\n",
        "東京 北京 한글 हिन्दी क्‍ष mañana " + new string('W', 256)
    ];

    private static void BenchmarkText()
    {
        const int warm = 640, steps = 2048;
        using var bitmap = new SKBitmap(336, 60);
        using var canvas = new SKCanvas(bitmap);
        Run("plain", 0);
        Run("ellipsis", 0, ellipsis: true);
        Run("wrap", 0, wrap: true);
        Run("emoji", 1, wrap: true, ellipsis: true, spacing: .75);
        Run("rtl", 2, wrap: true, ellipsis: true);
        Run("long", 4, wrap: true);
        Run("resize", 1, wrap: true, ellipsis: true, reuse: true);
        Run("hit", 1, wrap: true, ellipsis: true, reuse: true);
        Run("dynamic", 1, wrap: true, ellipsis: true, spacing: .75, draw: true);
        Console.WriteLine($"M5 trace={CheckTextTrace()}");

        void Run(string name, int sample, bool wrap = false, bool ellipsis = false,
            double spacing = 0, bool reuse = false, bool draw = false)
        {
            using var renderer = new SkiaRenderer();
            var values = Enumerable.Range(0, steps + warm).Select(i => $"{i:D5} {TextSamples[sample]}").ToArray();
            var scene = LayoutText(renderer, "initial", e => e.Size(184, 42).WrapText(wrap)
                .TextEllipsis(ellipsis).LetterSpacing(spacing));
            var style = FindBox(scene, "label").Node.Style.Typography;
            long[] ticks = new long[steps];
            for (int i = 0; i < warm; i++) Step(i);
            long initial = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steps; i++)
            {
                long start = Stopwatch.GetTimestamp();
                Step(i + warm);
                ticks[i] = Stopwatch.GetTimestamp() - start;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - initial;
            Array.Sort(ticks);
            double us = 1_000_000d / Stopwatch.Frequency;
            Console.WriteLine(FormattableString.Invariant(
                $"{name} mean={ticks.Average()*us:F3} p95={ticks[(int)Math.Ceiling(.95*steps)-1]*us:F3} bytes={(double)bytes/steps:F2} fonts={renderer.CachedFontCount} runs={renderer.CachedTextRunCount}"));

            void Step(int i)
            {
                string value = values[reuse ? 0 : i];
                float width = name == "resize" ? 90 + i * .0625f : 184;
                renderer.MeasureText(value, style, width, ellipsis ? 42 : float.PositiveInfinity);
                if (!draw) return;
                var update = scene.UpdateText("label", value, renderer);
                if (update.Damage is null) scene.Arrange(336, 60, renderer);
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas, scene);
            }
        }
    }

    private static string CheckTextTrace()
    {
        using var renderer = new SkiaRenderer();
        using var actual = new SKBitmap(600, 180);
        using var expected = new SKBitmap(600, 180);
        using var canvas = new SKCanvas(actual);
        using var reference = new SKCanvas(expected);
        using var trace = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var text in TextSamples)
        for (int i = 0; i < 48; i++)
        {
            float width = i < 4 ? 1 + i * 5 : 71 + (i / 4) * 14 + (i % 4) * .25f;
            float height = i < 24 ? 22 : 66;
            float scale = (i % 4) switch { 0 => 1, 1 => 1.25f, 2 => 1.5f, _ => 2 };
            using var fresh = new SkiaRenderer();
            var measured = Draw(renderer, canvas);
            Require(Draw(fresh, reference) == measured && actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),
                $"Text changed with a warm renderer at {width} x {height}, scale {scale}, sample {text}.");
            trace.AppendData(BitConverter.GetBytes(measured.Width));
            trace.AppendData(BitConverter.GetBytes(measured.Height));
            trace.AppendData(actual.GetPixelSpan());

            TextMeasurement Draw(SkiaRenderer target, SKCanvas destination)
            {
                var scene = LayoutText(target, text, e => e.Size(width, height).FontSize(16).LineHeight(21)
                    .WrapText(i >= 12).TextEllipsis(i < 36).LetterSpacing(i < 16 ? 0 : i < 32 ? .7 : -.25));
                var style = FindBox(scene, "label").Node.Style.Typography;
                var size = target.MeasureText(text, style, width, height);
                destination.Clear(SKColors.Transparent);
                destination.Save();
                destination.Scale(scale);
                target.Draw(destination, scene);
                destination.Restore();
                return size;
            }
        }
        return Convert.ToHexString(trace.GetHashAndReset());
    }
}
