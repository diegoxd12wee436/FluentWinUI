using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Security.Cryptography;

internal static class Program
{
    static int checks;
    static void Check(bool ok,string name) {if(!ok)throw new Exception(name);checks++;}
    static void Main(string[] args)
    {
        var output=Path.GetFullPath(args.FirstOrDefault(x=>x!="--gl")??"evidence");
        Directory.CreateDirectory(output);string atlas=Atlas.Generate(Path.Combine(output,"lagrange-atlas.png"));
        var info=new SKImageInfo(Lagrange.Width,Lagrange.Height,SKColorType.Rgba8888,SKAlphaType.Premul);
        using(var raster=SKSurface.Create(info))Run(raster,atlas,output,false);
        if(args.Contains("--gl"))GlProof.Run(gr=>{
            using var surface=SKSurface.Create(gr,false,info)??throw new Exception("Skia Ganesh surface");Run(surface,atlas,output,true);
        });
        Console.WriteLine($"PASS {checks} assertions. PNGs are engine renders from public Fluent API, not external mockups.");
    }
    static void Run(SKSurface surface,string atlas,string output,bool gl)
    {
        string prefix=gl?"gles":"raster";
        using var renderer=new SkiaRenderer{AllowGpuParticles=gl};var clock=new Clock();
        var scene=new RenderScene(clock);
        var demo=new Lagrange(atlas);
        bool dirty=false;scene.LayoutInvalidated+=()=>dirty=true;
        scene.Mount(demo.Build());scene.Arrange(Lagrange.Width,Lagrange.Height,renderer);
        LayoutBox Find(string id)=>scene.Boxes.ToArray().Single(b=>b.Node.Id==id);
        (float X,float Y) Center(string id){var b=Find(id).Bounds;return(b.X+b.Width/2,b.Y+b.Height/2);}
        string Frame(string? filename=null)
        {
            if(scene.RefreshBindings()||dirty){dirty=false;scene.Arrange(Lagrange.Width,Lagrange.Height,renderer);}
            var canvas=surface.Canvas;canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);
            using var image=surface.Snapshot();using var data=image.Encode(SKEncodedImageFormat.Png,100);
            if(filename!=null)File.WriteAllBytes(Path.Combine(output,filename),data.ToArray());
            return Convert.ToHexString(SHA256.HashData(data.AsSpan()));
        }
        void Start(string id)
        {
            var c=Center(id);Check(scene.PressPointer(c.X,c.Y),"source press "+id);
            scene.MovePointer(c.X+12,c.Y);
            Check(scene.IsDragging,"typed drag starts "+id);
        }
        void Go(string target,bool accepted,string? file=null)
        {
            var c=Center(target);scene.MovePointer(c.X,c.Y);
            Check(scene.DragPreview is { } preview && preview.Accepted==accepted,"preview predicate "+target);
            Check((scene.AcceptedDropTarget?.Id==target)==accepted,"target identity "+target);
            if(file!=null)Frame(file);
            scene.ReleasePointer(c.X,c.Y)?.Invoke();
            Check(!scene.IsDragging&&scene.DragPreview is null,"release clears preview");
        }
        string first=Frame($"lagrange-{prefix}-before.png");
        Check(renderer.ParticleLayersDrawn==(gl?1:0),"GPU-only decoration: "+renderer.ParticleShaderError);
        Check(scene.HasActiveAnimations==gl,"initial only GPU field asks for frames");
        Start("prism");Go("aux",false,$"lagrange-{prefix}-rejected.png");
        Check(demo.Cancelled==1&&demo.Accepted==0,"reject no change");
        Start("prism");Go("spectral",true,$"lagrange-{prefix}-drag.png");
        Check(demo.Accepted==1 && !demo.PrismAvailable.Value && demo.Spectral.Value=="PRISM-07","installed exactly once");
        clock.Tick(200);Frame();
        clock.Tick(180);Frame($"lagrange-{prefix}-trail.png");
        clock.Tick(600);string after=Frame($"lagrange-{prefix}-after.png");
        Check(first!=after,"pixels reflect valid transfer");
        Check(!scene.Boxes.ToArray().Any(b=>b.Node.Id=="prism"&&!b.IsHidden),"source removed from cargo");
        Check(Find("energy").Node.Control!.ProgressValue==.48 && Find("charge").Node.Control!.ProgressValue==.92,"real sampled HUD binding");
        Check(scene.HasActiveAnimations==gl,"finite trail stops; only GPU particle demand remains");
        Start("relay");Go("aux",true);
        Check(demo.Accepted==2&&demo.Aux.Value=="RELAY-12","independent payload installed");
        clock.Tick(900);Frame();
        renderer.AllowGpuParticles=false;Frame();
        Check(renderer.ParticleLayersDrawn==0&&renderer.ParticleShadersCached==0&&!scene.HasActiveAnimations,"fallback releases resources and clocks");
        scene.Unmount();
        Console.WriteLine($"{prefix}: real 900x560 render + rejected preview, accepted transfer, HUD change, stop. sha first={first} after={after}");
    }
    private sealed class Clock:TimeProvider
    {private long value;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>value;public void Tick(int ms)=>value+=ms;}
}
