using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Diagnostics;
using System.Security.Cryptography;

bool baseline=args.Contains("--baseline",StringComparer.Ordinal);
int cases=0,failed=0,differences=0;
string folder=Directory.CreateTempSubdirectory("FW-image-render").FullName;
try
{
    string png=Path.Combine(folder,"panorama.png"),svg=Path.Combine(folder,"panorama.svg"),
        jpeg=Path.Combine(folder,"portrait-exif.jpg"),square=Path.Combine(folder,"square.png");
    using(var fixture=new SKBitmap(997,37))
    {
        fixture.Erase(SKColors.White);
        using var p=fixture.Encode(SKEncodedImageFormat.Png,100);
        using var j=fixture.Encode(SKEncodedImageFormat.Jpeg,100);
        File.WriteAllBytes(png,p.ToArray());
        // Insert a minimal EXIF orientation-6 tag (source is a synthetic image).
        byte[] raw=j.ToArray();
        byte[] exif=[0xff,0xe1,0,0x22,(byte)'E',(byte)'x',(byte)'i',(byte)'f',0,0,
            (byte)'I',(byte)'I',0x2a,0,8,0,0,0,1,0,0x12,1,3,0,1,0,0,0,6,0,0,0,0,0,0,0];
        File.WriteAllBytes(jpeg,[..raw.AsSpan(0,2),..exif,..raw.AsSpan(2)]);
        using var c=SKCodec.Create(jpeg);
        if(c is null || c.EncodedOrigin!=SKEncodedOrigin.RightTop)throw new InvalidOperationException("Bad synthetic EXIF fixture.");
    }
    File.WriteAllText(svg,"""<svg xmlns="http://www.w3.org/2000/svg" width="997" height="37" viewBox="0 0 997 37"><rect width="997" height="37" fill="white"/></svg>""");
    using(var b=new SKBitmap(16,16))
    {
        for(int y=0;y<16;y++)for(int x=0;x<16;x++)b.SetPixel(x,y,new SKColor((byte)(x*16),(byte)(y*16),128,(byte)(80+5*x)));
        using var d=b.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(square,d.ToArray());
    }
    using var whiteBitmap=new SKBitmap(8,8);whiteBitmap.Erase(SKColors.White);
    using var white=SKImage.FromBitmap(whiteBitmap);
    // Pixel-accurate alpha coverage of the authored aspect ratio, independently of
    // cached texture size. EXIF orientation swaps natural width/height.
    foreach(var (path,w,h) in new[]{(png,997,37),(svg,997,37),(jpeg,37,997)})
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
    foreach(int extent in new[]{94,113,126,129,193,257})
    {
        using var renderer=new SkiaRenderer();var scene=new RenderScene();
        var image=FluentElement.Panel("image").Size(extent,extent).Image(path,ImageFit.Contain);
        scene.Mount(image);scene.Arrange(extent+12,extent+12,renderer);
        var box=scene.Boxes[0].Bounds;
        var info=new SKImageInfo((int)Math.Ceiling((extent+12)*dpi),(int)Math.Ceiling((extent+12)*dpi));
        using var actual=SKSurface.Create(info);using var expected=SKSurface.Create(info);
        actual.Canvas.Scale(dpi);expected.Canvas.Scale(dpi);
        actual.Canvas.Clear(SKColors.Transparent);expected.Canvas.Clear(SKColors.Transparent);
        renderer.Draw(actual.Canvas,scene);
        float k=Math.Min(box.Width/w,box.Height/h);
        var rect=SKRect.Create(box.X+(box.Width-w*k)/2,box.Y+(box.Height-h*k)/2,w*k,h*k);
        expected.Canvas.DrawImage(white,rect,new SKSamplingOptions(SKFilterMode.Linear));
        using var a=actual.PeekPixels();using var b=expected.PeekPixels();
        var ax=a.GetPixelSpan<SKColor>();var bx=b.GetPixelSpan<SKColor>();
        int d=0;for(int i=0;i<ax.Length;i++)if(ax[i].Alpha!=bx[i].Alpha)d++;
        cases++;if(d!=0){failed++;differences+=d;}
        Console.WriteLine($"Aspect {Path.GetExtension(path)} {dpi}x {extent}: alphaPixelsDifferent={d}");
    }
    Console.WriteLine($"Aspect: {failed}/{cases} frames, {differences} divergent alpha pixel observations.");
    if(!baseline && failed!=0)throw new InvalidOperationException("Authored aspect differs from reference.");
    if(baseline && failed==0)throw new InvalidOperationException("The baseline did not reproduce.");
    // Pixel hashes for unaffected square-image cases. Includes asymmetric corners,
    // clip parent, rotation, fractional position, opacity, and all image fit modes.
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
    foreach(var fit in Enum.GetValues<ImageFit>())
    foreach(int variant in Enumerable.Range(0,6))
    {
        var scene=new RenderScene();using var renderer=new SkiaRenderer();
        var panel=FluentElement.Panel("image").Size(48,40).Margin(12).Background("#445566").Image(square,fit);
        switch(variant)
        {
            case 1:panel.BorderRadius(0,10,4,8);break;
            case 2:panel.Translate(.375,1.625);break;
            case 3:panel.Rotate(12);break;
            case 4:panel.Opacity(.6);break;
            case 5:var parent=FluentElement.Panel("clip").Size(38,28).Child(panel);scene.Mount(parent);break;
        }
        if(variant!=5)scene.Mount(panel);
        scene.Arrange(92,82,renderer);
        using var surface=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(92*dpi),(int)Math.Ceiling(82*dpi)));
        surface.Canvas.Scale(dpi);surface.Canvas.Clear(SKColors.White);renderer.Draw(surface.Canvas,scene);
        using var pix=surface.PeekPixels();
        Console.WriteLine($"Hash {dpi} {fit} {variant} {Convert.ToHexString(SHA256.HashData(pix.GetPixelSpan()))}");
    }
    if(args.Contains("--benchmark",StringComparer.Ordinal))
    foreach(float dpi in new[]{1f,1.25f,2f})
    {
        using var renderer=new SkiaRenderer();var scene=new RenderScene();
        var root=FluentElement.Panel("grid").Size(400,400).Overlay();
        for(int i=0;i<400;i++)
        {
            var image=FluentElement.Panel("tile"+i).Size(12,12).Margin(i%20*20,i/20*20,0,0)
                .HAlign(Align.Start).VAlign(Align.Start).Image(square,ImageFit.Stretch);
            root.Child(image);
        }
        scene.Mount(root);scene.Arrange(400,400,renderer);
        using var surface=SKSurface.Create(new SKImageInfo((int)(400*dpi),(int)(400*dpi)));
        surface.Canvas.Scale(dpi);
        void Draw(){surface.Canvas.Clear(SKColors.White);renderer.Draw(surface.Canvas,scene);}
        for(int i=0;i<20;i++)Draw();
        long bytes=0;double[] samples=new double[5],cpuSamples=new double[5];
        using var process=Process.GetCurrentProcess();
        for(int run=0;run<samples.Length;run++)
        {
            process.Refresh();TimeSpan cpuStart=process.TotalProcessorTime;
            long g=GC.GetAllocatedBytesForCurrentThread();long start=Stopwatch.GetTimestamp();
            for(int frame=0;frame<100;frame++)Draw();
            samples[run]=Stopwatch.GetElapsedTime(start).TotalMilliseconds/100;
            bytes+=GC.GetAllocatedBytesForCurrentThread()-g;
            process.Refresh();cpuSamples[run]=(process.TotalProcessorTime-cpuStart).TotalMilliseconds/100;
        }
        Array.Sort(samples);Array.Sort(cpuSamples);
        using var pix=surface.PeekPixels();
        Console.WriteLine($"Bench {dpi}x median={samples[2]:F6} ms (range {samples[0]:F6}-{samples[^1]:F6}) cpuMedian={cpuSamples[2]:F6} ms (CPU range {cpuSamples[0]:F6}-{cpuSamples[^1]:F6}) managed={bytes} cache={renderer.RasterImageCacheBytes} hash={Convert.ToHexString(SHA256.HashData(pix.GetPixelSpan()))}");
    }
}
finally {Directory.Delete(folder,true);}
