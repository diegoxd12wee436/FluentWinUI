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
            for(int i=0;i<32;i++) renderer.Draw(canvas,scene);
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++) renderer.Draw(canvas,scene);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
            Require(bytes<=1024, $"Font fallback hot draw allocated {bytes} managed bytes.");
            Console.WriteLine($"Default/missing family/invalid file text fallback real ink, {bytes} managed B/128 warm draws.");
        }
        finally { File.Delete(invalid); }
    }
}
