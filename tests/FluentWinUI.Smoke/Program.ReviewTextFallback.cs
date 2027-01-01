using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckReviewTextFallback()
    {
        using var renderer = new SkiaRenderer();
        string invalid = Path.Combine(Path.GetTempPath(), $"fluent-unusable-font-{Guid.NewGuid():N}.ttf");
        File.WriteAllText(invalid,"not a font");
        try
        {
            var scene = new RenderScene();
            scene.Mount(VStack(gap: 4,
                Text("Default text",size:18,id:"default").Color("#FF0000"),
                Text("Unknown family",size:18,id:"unknown").Font("FluentWinUI Deliberately Missing Font").Color("#FF0000"),
                Text("Invalid font file",size:18,id:"invalid").FontFile(invalid).Color("#FF0000")));
            scene.Arrange(240,200,renderer);
            foreach (string id in new[] { "default", "unknown", "invalid" })
            {
                var box = FindBox(scene,id);
                Require(box.ContentBounds.Height > 0 && box.Bounds.Width > 0,
                    "Nonempty text must not silently get zero metrics when a font face is unusable.");
            }
            using var bitmap=new SKBitmap(240,200);
            using var canvas=new SKCanvas(bitmap);
            renderer.Draw(canvas,scene);
            Require(bitmap.Pixels.Count(c=>c.Red>220 && c.Green<50 && c.Blue<50)>100,
                "Fallback fonts must render actual ink.");
            // Fixed, bounded warmup covers delayed tiered runtime initialization.
            // Measure two consecutive windows with the same original byte limit;
            // record the cold/warmup allocation instead of hiding it or retrying.
            long warmTime=System.Diagnostics.Stopwatch.GetTimestamp();
            long warmStart=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<8192;i++) renderer.Draw(canvas,scene);
            long warmBytes=GC.GetAllocatedBytesForCurrentThread()-warmStart;
            double warmMs=System.Diagnostics.Stopwatch.GetElapsedTime(warmTime).TotalMilliseconds;
            long measureTime=System.Diagnostics.Stopwatch.GetTimestamp();
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++) renderer.Draw(canvas,scene);
            long first=GC.GetAllocatedBytesForCurrentThread()-start;
            start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++) renderer.Draw(canvas,scene);
            long second=GC.GetAllocatedBytesForCurrentThread()-start;
            double measureMs=System.Diagnostics.Stopwatch.GetElapsedTime(measureTime).TotalMilliseconds;
            long bytes=Math.Max(first,second);
            Console.WriteLine($"Font fallback diagnostic warmup: {warmBytes} B/8192 draws ({warmMs:F2} ms); measured: {first} and {second} B/128 consecutive draws ({measureMs:F2} ms total).");
            Require(bytes<=1024, $"Font fallback hot draw allocated {first} and {second} managed bytes in consecutive windows.");
            Console.WriteLine($"Default/missing family/invalid file text fallback real ink, {bytes} managed B/128 warm draws.");
        }
        finally { File.Delete(invalid); }
    }
}
