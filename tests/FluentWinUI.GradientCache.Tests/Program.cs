using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

// Distinct fixed-size cards: 16 styles recur and the remaining four change
// with state. Construct all scenes outside the measured interval.
const int Width=260, Height=104, Frames=360, Warm=60;
var proc=Process.GetCurrentProcess();
string mode=args.Length>0?args[0]:"oracle";
if(mode is not ("oracle" or "bench"))throw new ArgumentException("Expected oracle or bench.");
var output=new List<object>();
var hashes=new List<string>();
foreach (float dpi in new[]{1f,1.25f,1.5f,2f})
{
    using var bitmap=new SKBitmap((int)(Width*dpi),(int)(Height*dpi), SKColorType.Bgra8888,SKAlphaType.Premul);
    using var canvas=new SKCanvas(bitmap);
    canvas.Scale(dpi);
    foreach(string kind in mode=="oracle"?new[]{"stable","churn","clip","projection"}:new[]{"stable","churn","clip"})
    {
        using var renderer=new SkiaRenderer();
        int count=kind=="stable"?1:mode=="oracle"?24:Frames+Warm;
        var scenes=Enumerable.Range(0,count).Select(i=>Create(i,kind,renderer)).ToArray();
        void Paint(int i, SkiaRenderer painter) {
            canvas.Clear(SKColors.Transparent);
            int saved=canvas.Save();
            if(kind=="clip") canvas.ClipRect(new SKRect(0.3f,0.4f,Width*0.49f,Height*0.55f));
            try {painter.Draw(canvas,scenes[i%count]);} finally{canvas.RestoreToCount(saved);}
        }
        if(mode=="oracle")
        {
            for(int i=0;i<24;i++)
            {
                Paint(i,renderer);byte[] a=SHA256.HashData(bitmap.GetPixelSpan());
                using var cold=new SkiaRenderer();
                Paint(i,cold);byte[] b=SHA256.HashData(bitmap.GetPixelSpan());
                if(!a.AsSpan().SequenceEqual(b))throw new InvalidOperationException($"Warm/cold pixels differ {dpi} {kind} {i}");
                hashes.Add(Convert.ToHexString(a));
            }
            continue;
        }
        for(int i=0;i<Warm;i++)Paint(i,renderer);
        long[] ticks=new long[Frames];
        long[] mem=new long[Frames];
        proc.Refresh();long initial=proc.PrivateMemorySize64;
        long allocated=0;
        TimeSpan cpu=proc.TotalProcessorTime;
        long start=Stopwatch.GetTimestamp();
        for(int i=0;i<Frames;i++) {
            long before=GC.GetAllocatedBytesForCurrentThread();long at=Stopwatch.GetTimestamp();Paint(Warm+i,renderer);ticks[i]=Stopwatch.GetTimestamp()-at;allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
            if(i%60==59){proc.Refresh();mem[i]=proc.PrivateMemorySize64;}
        }
        double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        double cpuMs=(proc.TotalProcessorTime-cpu).TotalMilliseconds;

        Array.Sort(ticks);
        double ms(long t)=>1000d*t/Stopwatch.Frequency;
        output.Add(new{dpi,kind,frames=Frames,elapsed,cpuMs,allocated,p50=ms(ticks[179]),p95=ms(ticks[341]),p99=ms(ticks[356]),initial,peak=Math.Max(initial,mem.Max())});
    }
}
if(mode=="oracle")
{
    CheckOwnership();
    Console.WriteLine(JsonSerializer.Serialize(new{assertions=hashes.Count,cacheContract=true,hashes},new JsonSerializerOptions{WriteIndented=true}));
}
if(mode!="oracle") Console.WriteLine(JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=false}));

static RenderScene Create(int frame,string kind,SkiaRenderer renderer)
{
    FluentElement root=FluentElement.Panel("root").Size(Width,Height).VStack(0).Background("#101820");
    for(int r=0;r<4;r++)
    {
        FluentElement row=FluentElement.Panel($"row-{r}").Size(Width,26).HStack(0);
        for(int col=0;col<10;col++)
        {
            int id=r*10+col;
            int colorIndex=kind=="stable"||id%10<8?id%16:16+frame*8+r*2+col%2;
            uint rgb=(uint)((colorIndex*65793+0x17578E)&0xffffff);
            string from=$"#{rgb:X6}",to=$"#{(rgb^0xAC8596):X6}";
            var tile=FluentElement.Panel($"tile-{id}").Size(26,26).BorderRadius(id%4+2)
              .Gradient(from,to,(colorIndex%8)*45);
            if(kind=="projection" && id%3==0)tile.BorderRadius(1,9,4,7).Rotate(x:15+frame%3,y:-22).Rotate(id%2==0?15:-12);
            row.Child(tile);
        }
        root.Child(row);
    }
    var scene=new RenderScene();scene.Mount(root);scene.Arrange(Width,Height,renderer);
    return scene;
}
static void CheckOwnership()
{
    SKShader? retained=null;
    // Inspect the private renderer-local cache without enlarging the public API.
    using(var renderer=new SkiaRenderer())
    {
        using var bitmap=new SKBitmap(64,32);
        using var canvas=new SKCanvas(bitmap);
        var cache=typeof(SkiaRenderer).GetField("_gradients",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(renderer)!;
        var lookup=cache.GetType().GetMethod("TryGetValue")!;
        var count=cache.GetType().GetProperty("Count")!;
        var hot=new LinearGradient(UiColor.Parse("#224466"),UiColor.Parse("#88BBCC"),24);
        SKShader? Read(LinearGradient key)
        {
            object?[] parameters=[key,null];
            return (bool)lookup.Invoke(cache,parameters)! ? (SKShader)parameters[1]! : null;
        }
        for(int i=0;i<80;i++)
        {
            string cold=$"#{i+0x440000:X6}";
            var scene=new RenderScene();
            scene.Mount(FluentElement.Panel("owner").Size(64,32).HStack(0).Child(
                FluentElement.Panel("hot").Size(32,32).Gradient("#224466","#88BBCC",24),
                FluentElement.Panel("cold").Size(32,32).Gradient(cold,"#112233",0)));
            scene.Arrange(64,32,renderer);
            canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);

            if((int)count.GetValue(cache)!>32)throw new InvalidOperationException("Exceeded 32 shader slots.");
        }
        var last=new RenderScene();
        last.Mount(FluentElement.Panel("visible").Size(32,32).Gradient("#224466","#88BBCC",24));
        last.Arrange(64,32,renderer);renderer.Draw(canvas,last);
        retained=Read(hot)??throw new InvalidOperationException("Missing visible gradient.");
        var clipped=new LinearGradient(UiColor.Parse("#FEAB12"),UiColor.Parse("#534321"),75);
        var offscreen=new RenderScene();
        offscreen.Mount(FluentElement.Panel("offscreen").Size(64,32).HStack(0).Child(
            FluentElement.Panel("spacer").Size(48,32),
            FluentElement.Panel("gradient").Size(16,32).Gradient("#FEAB12","#534321",75)));
        offscreen.Arrange(64,32,renderer);
        canvas.Save();canvas.ClipRect(new SKRect(0,0,32,32));renderer.Draw(canvas,offscreen);canvas.Restore();
        if(Read(clipped) is not null)throw new InvalidOperationException("Completely clipped gradient consumed a shader slot.");
        // Disposal is verified through the actual owned wrapper, not a separate test counter.
    }
    if(retained!.Handle!=IntPtr.Zero)throw new InvalidOperationException("Retained gradient shader was not disposed.");
}
