using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.Presets;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

static class Program
{
    static int n;
    static void Check(bool ok,string name) { if(!ok)throw new Exception(name);n++; }
    static void Throws<T>(Action a) where T:Exception
    {try{a();}catch(T){n++;return;}throw new Exception("validation "+typeof(T).Name);}
    static readonly SKImageInfo Info = new(360,216,SKColorType.Rgba8888,SKAlphaType.Premul);
    static void Main(string[] args)
    {
        using var renderer=new SkiaRenderer { AllowGpuParticles=true };
        var clock=new Clock();var scene=new RenderScene(clock);
        FluentElement Field(float speed=24)=>Panel("lights").Size(180,120).Round(12).Bg("#19374B")
            .Particles("#D5A9EAFF",spacing:24,speed:speed);
        void Mount(FluentElement root) {scene.Mount(root); scene.Arrange(360,216,renderer);}
        byte[] Pixels(SKSurface surface)
        {
            surface.Canvas.Clear(SKColors.Transparent);
            renderer.Draw(surface.Canvas,scene);
            return Read(surface);
        }
        using(var cpu=SKSurface.Create(Info))
        {
            Mount(Field());
            var a=Pixels(cpu);clock.Tick(1000);var b=Pixels(cpu);
            Check(a.AsSpan().SequenceEqual(b)&&!scene.HasActiveAnimations&&renderer.ParticleLayersDrawn==0
                &&renderer.ParticleShadersCached==0,"raster must neither compile shader nor start clock");
            Mount(Panel("lights").Size(180,120).Round(12).Bg("#19374B"));
            Check(!scene.HasVisibleParticles(),"no effect, no Auto GPU request");
            Check(a.AsSpan().SequenceEqual(Pixels(cpu)),"raster equals authored background");
            Throws<ArgumentOutOfRangeException>(()=>Panel().Particles(spacing:double.NaN));
            Throws<ArgumentOutOfRangeException>(()=>Panel().Particles(spacing:15));
            Throws<ArgumentOutOfRangeException>(()=>Panel().Particles(speed:double.PositiveInfinity));
            Throws<ArgumentOutOfRangeException>(()=>Panel().Particles(speed:-1));
            Throws<FormatException>(()=>Panel().Particles("pink"));
            Mount(Field().Visibility(ElementVisibility.Collapsed));
            Check(!scene.HasVisibleParticles(),"collapsed not selected for GPU");
            Mount(Panel().Particles("#00123456"));
            Check(!scene.HasVisibleParticles(),"zero alpha decoration disabled");
            using(var stage=new PresetStage(Mount,()=>{},()=>new(360,216)) {SharedSourceScene=()=>scene})
            {
                stage.Show(()=>Panel("shared").Size(100).Particles());
                stage.TransitionShared(()=>Panel("shared").Size(160),"shared");
                Check(stage.LastFallback=="shared-procedural"&&!stage.IsTransitioning,"shared navigation doesn't capture omitted GPU field");
            }
        }
        scene.Unmount();
        if(args.Contains("--gl"))
        {
            var output=args.FirstOrDefault(x=>x!="--gl");
            GlProof.Run(gr=>TestGl(gr,output));
        }
        Console.WriteLine($"PASS {n} assertions.");
    }

    static byte[] Read(SKSurface s)
    {
        using var bitmap=new SKBitmap(new SKImageInfo(s.Canvas.DeviceClipBounds.Width,s.Canvas.DeviceClipBounds.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
        if(!s.ReadPixels(bitmap.Info,bitmap.GetPixels(),bitmap.RowBytes,0,0))throw new Exception("Test readback failed");
        return bitmap.Bytes;
    }

    static void TestGl(GRContext gr,string? output)
    {
        using var r=new SkiaRenderer{AllowGpuParticles=true};
        var clock=new Clock();var scene=new RenderScene(clock);
        using var gpu=SKSurface.Create(gr,false,Info)??throw new Exception("GL test surface");
        void Mount(FluentElement root) {scene.Mount(root);scene.Arrange(360,216,r);}
        void Draw(SKSurface s)
        {s.Canvas.Clear(SKColors.Transparent);r.Draw(s.Canvas,scene);}
        FluentElement Page(bool effects=true,float speed=24)
        {
            var card=Overlay("card",Text("A U R O R A",17,TextWeight.Bold,"#EFF9FF").Place(left:18,top:18),
                Text("Drifting lights",11,TextWeight.Normal,"#B7D7EE").Place(left:18,bottom:16))
                .Size(180,120).Round(14).Bg("#19374B").Place(left:60,top:30);
            if(effects)card.Particles("#F6C1E9FF",spacing:24,speed:speed);
            return Overlay(card).Bg("#101C2C");
        }
        Mount(Page());Draw(gpu);
        Check(r.ParticleLayersDrawn==1&&r.ParticleShadersCached==1&&scene.HasActiveAnimations,"Ganesh runtime shader available: "+r.ParticleShaderError);
        var first=Read(gpu);Draw(gpu);Check(first.AsSpan().SequenceEqual(Read(gpu)),"same timestamp deterministic pixels");
        clock.Tick(500);Draw(gpu);var second=Read(gpu);Check(!first.AsSpan().SequenceEqual(second),"elapsed time moves field");
        Check(r.ParticleLayersDrawn==1&&r.ParticlePixelsDrawn<24000,"actual device-pixel bound");
        byte[] before=second;
        if(output!=null){Directory.CreateDirectory(output);using var image=gpu.Snapshot();using var png=image.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(output,"particles-gl.png"),png.ToArray());}
        r.AllowGpuParticles=false;Draw(gpu);byte[] disabled=Read(gpu);
        Check(!scene.HasActiveAnimations&&r.ParticleLayersDrawn==0&&r.ParticleShadersCached==0,"battery/software policy releases decoration");
        Mount(Page(false));Draw(gpu);
        Check(disabled.AsSpan().SequenceEqual(Read(gpu)),"fallback exact base pixels");
        Check(!disabled.AsSpan().SequenceEqual(before),"real decoration, not a no-op");
        r.AllowGpuParticles=true;Mount(Page());scene.PaintMotionEnabled=false;Draw(gpu);
        Check(disabled.AsSpan().SequenceEqual(Read(gpu))&&!scene.HasActiveAnimations&&r.ParticleShadersCached==0,"reduced motion exact base");
        scene.PaintMotionEnabled=true;Mount(Page(speed:0));Draw(gpu);
        Check(r.ParticleLayersDrawn==1&&!scene.HasActiveAnimations,"zero speed static GPU field");

        Mount(Overlay(Panel("off").Size(40).Particles().Place(left:800,top:0)));
        Draw(gpu);Check(!scene.HasVisibleParticles()&&r.ParticleLayersDrawn==0&&!scene.HasActiveAnimations,"offscreen no Auto request/no clock");

        // Mask clips a child field; 2.5D and DPI follow the existing shape/hit transform.
        FluentElement Masked(bool part,float degrees) => Overlay(Overlay(
            (part?Panel("field").Particles("#FFFFFFFF",16,12):Panel("field")).Size(100,80))
            .Size(100,80).Mask(GroupMask.Diamond).Rotate(y:degrees).Perspective(300).Place(left:45,top:24));
        foreach(float dpi in new[]{1f,1.5f,2f})
        {
            int side=(int)(180*dpi);using var g=SKSurface.Create(gr,false,new SKImageInfo(side,side,SKColorType.Rgba8888,SKAlphaType.Premul));
            // Opaque solid mask control independently defines legitimate pixels.
            var shape=Overlay(Overlay(Panel().Size(100,80).Bg("#FFFFFFFF"))
                .Size(100,80).Mask(GroupMask.Diamond).Rotate(y:28).Perspective(300).Place(left:45,top:24));
            scene.Mount(shape);scene.Arrange(180,180,r);g.Canvas.Scale(dpi);Draw(g);g.Canvas.ResetMatrix();var cover=Read(g);
            scene.Mount(Masked(true,28));scene.Arrange(180,180,r);g.Canvas.Scale(dpi);Draw(g);g.Canvas.ResetMatrix();var field=Read(g);
            int colored=0,escaped=0;
            for(int i=3;i<field.Length;i+=4){if(field[i]>4)colored++;if(field[i]>8&&cover[i]==0)escaped++;}
            Check(r.ParticleLayersDrawn==1&&colored>5&&escaped==0,$"masked 2.5D particle clip at {dpi}: inside={colored} escaped={escaped}");
        }

        // Entirely outside the known ellipse: no shader, Auto request or active clock.
        Mount(Overlay(Panel("outside").Particles().Size(5).Place(top:0,left:0))
            .Size(120,100).Mask(GroupMask.Ellipse));
        Draw(gpu);Check(!scene.HasVisibleParticles() && r.ParticleLayersDrawn==0 &&
            r.ParticleShadersCached==0 && !scene.HasActiveAnimations,"mask excludes entire particle layer");

        // Four layers per frame, one bounded cache entry per tint. No CPU particle data.
        Mount(HStack(4,Enumerable.Range(0,8).Select(i=>Panel().Size(40).Particles("#FFABCDEF")).ToArray()));
        Draw(gpu);Check(r.ParticleLayersDrawn==4&&r.ParticleShadersCached<=4,$"active layer bound: {r.ParticleLayersDrawn}/{r.ParticleShadersCached}");
        for(int k=0;k<16;k++)
        {
            Mount(HStack(2,Enumerable.Range(0,4).Select(i=>Panel().Size(40).Particles($"#FF{(k*4+i):X2}FFCD")).ToArray()));
            Draw(gpu);
            Check(r.ParticleLayersDrawn==4 && r.ParticleShadersCached==4,"LRU bounded while colors change");
        }
        r.AllowGpuParticles=false;
        Check(r.ParticleShadersCached==0,"host hide releases cache before next frame");
        r.AllowGpuParticles=true;
        using(var large=SKSurface.Create(gr,false,new SKImageInfo(1200,1200,SKColorType.Rgba8888,SKAlphaType.Premul)))
        {
            scene.Mount(Panel("big").Size(1200).Particles());scene.Arrange(1200,1200,r);
            Check(!scene.HasVisibleParticles(),"Auto skips oversized area");
            Draw(large);Check(r.ParticleLayersDrawn==0&&!scene.HasActiveAnimations,"megapixel budget");
        }

        // Replace the scene from an unrelated custom paint callback; stale clocks must die.
        Mount(Overlay(Panel().Size(80).Particles(),Panel().Size(30).Draw(_=>Mount(Panel().Bg("#182732")))));
        Draw(gpu);Draw(gpu);
        Check(r.ParticleLayersDrawn==0&&!scene.HasActiveAnimations&&r.ParticleShadersCached==0,"reentry cleanup");

        Mount(Page());
        (double Us,long Bytes) Measure(bool enabled)
        {
            r.AllowGpuParticles=enabled;
            for(int i=0;i<30;i++){clock.Tick(16);Draw(gpu);gr.Flush();}
            long bytes=GC.GetAllocatedBytesForCurrentThread();long stamp=Stopwatch.GetTimestamp();
            const int frames=128;
            for(int i=0;i<frames;i++){clock.Tick(16);Draw(gpu);gr.Flush();}
            return (Stopwatch.GetElapsedTime(stamp).TotalMicroseconds/frames,(GC.GetAllocatedBytesForCurrentThread()-bytes)/frames);
        }
        var off=Measure(false);var on=Measure(true);
        Console.WriteLine($"Warm GL CPU draw+submit: base {off.Us:F2} us/frame, {off.Bytes} managed B/frame; field {on.Us:F2} us/frame, {on.Bytes} managed B/frame. No readback in timing. Mesa is software; not real GPU frame time.");
        Check(on.Bytes==off.Bytes,$"no extra steady managed allocation: {off.Bytes}->{on.Bytes}");
        scene.Unmount();Draw(gpu);Check(r.ParticleShadersCached==0&&!scene.HasActiveAnimations,"unmount releases demand and shaders");
    }

    sealed class Clock:TimeProvider
    { long now;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>now;public void Tick(int ms)=>now+=ms; }
}
