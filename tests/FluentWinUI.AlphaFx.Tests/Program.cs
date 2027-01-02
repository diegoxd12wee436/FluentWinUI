using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.Presets;
using SkiaSharp;
using System.Diagnostics;
using static FluentWinUI.Core.Fluent;

static class Program
{
    static int n;
    static void Need(bool ok,string m){if(!ok)throw new Exception(m);n++;}
    static void Throws<T>(Action f) where T:Exception {try{f();}catch(T){n++;return;}throw new Exception("Expected "+typeof(T).Name);}
    static string? output;
    static void Main(string[] args)
    {
        output=args.FirstOrDefault(x=>x!="--gl");if(output!=null){output=Path.GetFullPath(output);Directory.CreateDirectory(output);}
        Throws<ArgumentException>(()=>GroupMask.Alpha(2,3,[0,255]));
        Throws<ArgumentOutOfRangeException>(()=>GroupMask.Alpha(257,1,new byte[257]));
        Throws<ArgumentOutOfRangeException>(()=>GroupMask.Alpha(1,1,[255],0));
        var noisy=new byte[256*256];for(int i=0;i<noisy.Length;i++)noisy[i]=(byte)(i%2*255);
        Throws<ArgumentException>(()=>GroupMask.Alpha(256,256,noisy));
        Run(null);
        if(args.Contains("--gl"))GlProof.Run(Run);
        Console.WriteLine($"PASS {n} checks.");
    }

    static void Run(GRContext? gr)
    {
        string backend=gr==null?"raster":"gles";
        SKSurface Surface(int w,int h)
        {
            var i=new SKImageInfo(w,h,SKColorType.Rgba8888,SKAlphaType.Premul);
            return gr==null?SKSurface.Create(i):SKSurface.Create(gr,false,i)??throw new Exception("GL surface");
        }
        using var r=new SkiaRenderer{AllowGpuParticles=gr!=null};
        var clock=new Clock();var scene=new RenderScene(clock);
        using var s=Surface(240,160);
        byte[] data=[0,64,128,255,255,128,64,0];
        var mask=GroupMask.Alpha(4,2,data,hitThreshold:128);data[0]=255; // original mask immutable
        int clicks=0;
        FluentElement Tile(GroupMask m)=>Overlay(
            Panel("tile").Size(160,100).Mask(m).Bg("#FFFF3366").Place(left:20,top:20).OnClick(()=>clicks++)
        );
        void Mount(FluentElement root,float w=240,float h=160){scene.Mount(root);scene.Arrange(w,h,r);}
        void Draw(SKSurface surf){surf.Canvas.Clear(SKColors.Transparent);r.Draw(surf.Canvas,scene);}
        SKBitmap Pixels(SKSurface surf,int w,int h)
        {
            var bm=new SKBitmap(new SKImageInfo(w,h,SKColorType.Rgba8888,SKAlphaType.Premul));
            if(!surf.ReadPixels(bm.Info,bm.GetPixels(),bm.RowBytes,0,0))throw new Exception("test readback");
            return bm;
        }
        void Write(SKSurface surf,string name)
        {
            if(output==null)return;using var image=surf.Snapshot();using var png=image.Encode(SKEncodedImageFormat.Png,100);
            File.WriteAllBytes(Path.Combine(output,name),png.ToArray());
        }
        Mount(Tile(mask));Draw(s);
        using(var b=Pixels(s,240,160))
        {
            for(int i=0;i<4;i++)
            {
                byte alpha=(byte)(i switch{0=>0,1=>64,2=>128,_=>255});
                var px=b.GetPixel(40+i*40,45);
                Need(Math.Abs(px.Alpha-alpha)<=1,$"{backend} nearest alpha {i} actual {px}");
                scene.MovePointer(40+i*40,45,false);
                Need((scene.Hovered?.Id=="tile")==(i>=2),"hit threshold follows same sample "+i);
                if(scene.PressPointer(40+i*40,45))scene.ReleasePointer(40+i*40,45)?.Invoke();
            }
        }
        Need(clicks==2&&r.AlphaMasksCached==1,"threshold count and one texture");
        Need(!scene.CanRedrawRegion && !r.TryDrawUpdated(s.Canvas,scene,new(20,20,4,4),SKColors.Transparent,out _),"retained redraw declines group");
        var opaqueHalf=GroupMask.Alpha(1,1,[128]);
        Mount(Overlay(Overlay(Panel().Size(50).Bg("#FFFFFFFF").Mask(opaqueHalf)).Size(50).Mask(opaqueHalf)));
        Draw(s);using(var b=Pixels(s,240,160))Need(b.GetPixel(25,25).Alpha is >=63 and <=65,"nested alpha layers multiply");
        // A fully transparent mask reveals the background and cannot capture input.
        Mount(Overlay(Panel("behind").Size(100).Bg("#FF0033AA").OnClick(()=>clicks++),
            Panel("hidden-ink").Size(100).Bg("#FFFF2222").Mask(GroupMask.Alpha(1,1,[0])).OnClick(()=>clicks++),
            Panel("sibling").Size(40).Bg("#FF44AA33").Place(left:120,top:10)));
        Draw(s);using(var b=Pixels(s,240,160))
        {
            Need(b.GetPixel(50,50)==SKColor.Parse("0033AA"),"alpha zero preserves backdrop");
            Need(b.GetPixel(136,26)==SKColor.Parse("44AA33"),"sibling is not filtered");
        }
        scene.MovePointer(50,50,false);Need(scene.Hovered?.Id=="behind","transparent mask no input");
        Mount(Overlay(Panel().Size(50).Bg("#FF334455"), TextBox("edit","Native editor")).Size(120,80).Mask(mask));
        Draw(s);Need(scene.FlattenedEditorCompositions==1 && r.AlphaMasksCached==0,"native editor fallback unchanged");
        Mount(Overlay(Panel().Size(160,100).Bg("#FFB0E0A0").Place(left:20,top:20),
            Panel().Size(160,100).Bg("#FFC07090").Mask(mask).Blend(GroupBlend.Multiply).Opacity(.5).Place(left:20,top:20)));
        Draw(s);using(var b=Pixels(s,240,160))
        {
            Need(b.GetPixel(40,45)==SKColor.Parse("B0E0A0"),"alpha zero preserves blend backdrop");
            var low=b.GetPixel(80,45);var high=b.GetPixel(160,45);
            Need(low.Green>high.Green&&high.Green<224&&high.Alpha==255,"alpha and opacity compose before blend");
        }
        // Projected masks and physical scale: sample at projected centers, away from row boundaries.
        foreach(float dpi in new[]{1f,1.25f,2f})
        {
            using var ds=Surface((int)(240*dpi),(int)(160*dpi));
            Mount(Overlay(Panel("plane").Size(160,100).Mask(mask).Bg("#FFFFFFFF").OnClick(()=>clicks++)
                .Rotate(y:31).Perspective(420).Place(left:20,top:20)));
            ds.Canvas.Scale(dpi);Draw(ds);ds.Canvas.ResetMatrix();
            using var b=Pixels(ds,(int)(240*dpi),(int)(160*dpi));
            var node=scene.Boxes.ToArray().Single(x=>x.Node.Id=="plane").Node;
            for(int i=0;i<4;i++)
            {
                Need(node.TryProject(40+i*40,45,out float x,out float y),"plane projects");
                byte alpha=(byte)(i switch{0=>0,1=>64,2=>128,_=>255});
                Need(Math.Abs(b.GetPixel((int)(x*dpi),(int)(y*dpi)).Alpha-alpha)<=2,$"projected alpha {dpi}/{i} actual {b.GetPixel((int)(x*dpi),(int)(y*dpi))}");
                scene.MovePointer(x,y,false);Need((scene.Hovered?.Id=="plane")==(i>=2),"projected mask hit "+i);
            }
        }
        // PNG factory: bounded one-time CPU decode; not a GPU texture download.
        string folder=output??Path.GetTempPath();string file=Path.Combine(folder,$"r17-alpha-fixture-{backend}.png");
        using(var tiny=SurfaceCpu(4,1))
        {
            using var paint=new SKPaint();
            for(int x=0;x<4;x++){paint.Color=SKColors.White.WithAlpha((byte)(x*85));tiny.Canvas.DrawRect(x,0,1,1,paint);}
            using var im=tiny.Snapshot();using var png=im.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(file,png.ToArray());
        }
        var loaded=ImageMask.Load(file);Mount(Tile(loaded));Draw(s);
        using(var b=Pixels(s,240,160))for(int i=0;i<4;i++)Need(Math.Abs(b.GetPixel(40+i*40,45).Alpha-i*85)<=1,"decoded alpha "+i);
        if(output==null)File.Delete(file);
        string invalid=Path.Combine(folder,$"r17-invalid-{backend}.png");
        File.WriteAllBytes(invalid,[1,2,3,4]);Throws<ArgumentException>(()=>ImageMask.Load(invalid));
        File.Delete(invalid);
        // When full group exceeds live layer budget, preserve binary hit coverage rather than draw unmasked.
        using(var big=Surface(2112,2112))
        {
            Mount(Panel("big").Size(2112).Bg("#FFFFFFFF").Mask(GroupMask.Alpha(2,1,[127,128],128)).OnClick(()=>clicks++),2112,2112);
            Draw(big);Need(r.AlphaMaskFallbacks==1,"layer budget fallback");
            using var b=Pixels(big,2112,2112);
            Need(b.GetPixel(500,1000).Alpha==0&&b.GetPixel(1600,1000).Alpha==255,"binary fallback accurate");
            scene.MovePointer(500,1000,false);Need(scene.Hovered?.Id!="big","binary excluded hit");
            scene.MovePointer(1600,1000,false);Need(scene.Hovered?.Id=="big","binary included hit");
        }
        // Parent reserves 3.24M pixels; child's 1.44M would overflow. After parent
        // restores, a third group can use the soft mask again (no leaked budget).
        using(var combined=Surface(1900,1900))
        {
            var binary=GroupMask.Alpha(2,1,[127,128],128);
            Mount(Overlay(Overlay(Panel().Size(1200).Bg("#FFFFFFFF").Mask(binary).Place(left:0,top:0))
                .Size(1800).Mask(opaqueHalf).Place(left:0,top:0),
                Panel().Size(60).Bg("#FFFFFFFF").Mask(opaqueHalf).Place(left:1820,top:10)),1900,1900);
            Draw(combined);Need(r.AlphaMaskFallbacks==1,"nested budget only child falls back");
            using var b=Pixels(combined,1900,1900);
            Need(b.GetPixel(100,100).Alpha==0&&b.GetPixel(930,100).Alpha is >=127 and <=129,"child binary inside parent soft alpha");
            Need(b.GetPixel(1840,30).Alpha is >=127 and <=129,"sibling recovers layer budget after parent");
        }
        // Let reentrant paint replace the tree while a layer remains open.
        Mount(Panel("masked").Size(160,100).Mask(mask).Bg("#FFFFFFFF").Overlay().Child(Panel().Size(10)
            .Draw(_=>Mount(Panel().Bg("#122334")))));
        Draw(s);using(var b=Pixels(s,240,160))Need(b.GetPixel(20,25).Alpha==0,"partial frame still masks excluded pixels");
        Draw(s);Need(r.AlphaMasksCached==0,"normal scene releases masks");
        using(var stage=new PresetStage(x=>Mount(x),()=>{},()=>new(240,160)){SharedSourceScene=()=>scene})
        {
            stage.Show(()=>Panel("shared").Size(30).Mask(mask));stage.TransitionShared(()=>Panel("shared").Size(40),"shared");
            Need(!stage.IsTransitioning&&stage.LastFallback=="shared-compositing-group","shared transition conservative fallback");
        }

        for(int i=0;i<12;i++)
        {
            Mount(Panel().Size(30).Bg("#FFFFFF").Mask(GroupMask.Alpha(1,1,[(byte)(70+i)])));
            Draw(s);Need(r.AlphaMasksCached<=8,"alpha image LRU bound with changing masks");
        }
        scene.Unmount();Draw(s);Need(r.AlphaMasksCached==0,"removed mask LRU releases all");

        // New decorations reuse the single R16 clock/budget. One scene presents all three kinds.
        FluentElement Effects(bool enabled=true)
        {
            var a=Panel("p").Size(72,134).Bg("#172C36").Round(10);
            var b=Panel("w").Size(72,134).Bg("#172C36").Round(10);
            var c=Panel("s").Size(72,134).Bg("#172C36").Round(10);
            if(enabled){a.Particles("#A9D3FFF0",24,18);b.AuroraWaves("#9054D8CD",32,18);c.LightSweep("#B9DF9F6A",32,18);}
            return Overlay(HStack(6,a,b,c).Size(228,134).Place(left:6,top:12));
        }
        Mount(Effects());Draw(s);byte[] first;
        using(var b=Pixels(s,240,160))first=b.Bytes;
        clock.Tick(500);Draw(s);byte[] second;
        using(var b=Pixels(s,240,160))second=b.Bytes;
        if(gr!=null)
        {
            Need(r.ParticleLayersDrawn==3&&r.ParticleShadersCached==3&&scene.HasActiveAnimations,"3 shader kinds actual GPU: "+r.ParticleShaderError);
            using(var b=Pixels(s,240,160))
            {
                Need(!first.AsSpan().SequenceEqual(second),"time changes new shaders");
                Need(b.GetPixel(17,55)!=b.GetPixel(89,55)||b.GetPixel(89,55)!=b.GetPixel(167,55),"decorations visually distinct");
            }
            Write(s,"procedural-gles.png");
            for(int i=0;i<12;i++){clock.Tick(16);Draw(s);gr.Flush();}
            long bytes=GC.GetAllocatedBytesForCurrentThread();var stamp=Stopwatch.GetTimestamp();
            for(int i=0;i<128;i++){clock.Tick(16);Draw(s);gr.Flush();}
            long alloc=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Console.WriteLine($"Mesa three effects, 240x160 (3×72×134), 128 warm draw+submit frames: {Stopwatch.GetElapsedTime(stamp).TotalMicroseconds/128:F2} us/f, {alloc} total managed B. No readback, not physical GPU completion.");
            Need(alloc==0,"steady three effect allocations");
        }
        else Need(first.AsSpan().SequenceEqual(second)&&!scene.HasActiveAnimations&&r.ParticleShadersCached==0,"raster omitted all");
        r.AllowGpuParticles=false;Draw(s);byte[] fallback;using(var b=Pixels(s,240,160))fallback=b.Bytes;
        Need(!scene.HasActiveAnimations&&r.ParticleShadersCached==0,"saver fallback releases clock/cache");
        Mount(Effects(false));Draw(s);using(var b=Pixels(s,240,160))Need(fallback.AsSpan().SequenceEqual(b.Bytes),"exact authored base");
        r.AllowGpuParticles=true;Mount(Effects());scene.PaintMotionEnabled=false;Draw(s);
        using(var b=Pixels(s,240,160))Need(fallback.AsSpan().SequenceEqual(b.Bytes)&&!scene.HasActiveAnimations,"reduced motion base");
        scene.PaintMotionEnabled=true;scene.Unmount();
        // Actual alpha mask + waves compose; even with opt-in GL absent, mask must keep ordinary paint.
        Mount(Overlay(Panel("composite").Size(180,140).Bg("#284C67").AuroraWaves("#A8FFFFFF",32,12).Mask(mask).Place(left:30,top:10)));
        Draw(s);using(var b=Pixels(s,240,160))Need(b.GetPixel(49,35).Alpha==0,"procedural alpha mask contains decoration");
        Write(s,"alpha-fx-"+backend+".png");
        for(int i=0;i<48;i++){clock.Tick(16);Draw(s);gr?.Flush();}
        // Multiple whole samples, not a rounded per-frame average. Skia may occasionally
        // recreate a managed wrapper; disclose every measured byte rather than omit it.
        long totalDraw=0,totalFlush=0,last=0;
        for(int sample=0;sample<4;sample++)
        {
            long drawAlloc=0,flushAlloc=0;
            for(int i=0;i<128;i++)
            {
                clock.Tick(16);long a=GC.GetAllocatedBytesForCurrentThread();Draw(s);long b=GC.GetAllocatedBytesForCurrentThread();
                gr?.Flush();long c=GC.GetAllocatedBytesForCurrentThread();drawAlloc+=b-a;flushAlloc+=c-b;
            }
            Console.WriteLine($"{backend} alpha+FX warm 128-frame sample {sample+1}: draw {drawAlloc}, flush {flushAlloc} managed B");
            last=drawAlloc+flushAlloc;totalDraw+=drawAlloc;totalFlush+=flushAlloc;
        }
        Console.WriteLine($"{backend} alpha+FX total 512 warm frames: draw {totalDraw}, flush {totalFlush} managed B; terminal sample {last}");
        Need(last==0,"steady terminal alpha+FX sample must allocate zero managed bytes");
        scene.Unmount();Draw(s);Need(r.AlphaMasksCached==0&&r.ParticleShadersCached==0&&!scene.HasActiveAnimations,"unmount release");
        if(output!=null)
        {
            // A single authored gradient-alpha asset and a real composition, no generated mockup.
            var radial=new byte[64*64];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                double dx=(x+.5-32)/32,dy=(y+.5-32)/32,d=Math.Sqrt(dx*dx+dy*dy);
                radial[y*64+x]=(byte)Math.Round(255*Math.Clamp((1-d)/.48,0,1));
            }
            var soft=GroupMask.Alpha(64,64,radial,32);
            using var art=Surface(420,220);
            Mount(Overlay(
                Text("A U R O R A   /   M A T E R I A L   L A B",17,TextWeight.Bold,"#E1E7D5").Place(left:14,top:13),
                Text("ALPHA COVERAGE   +   PROCEDURAL LIGHT",10,TextWeight.Bold,"#9BB4B8").Place(left:15,top:39),
                Overlay(
                    Panel().Size(128).Gradient("#46405A","#183C42",45),
                    Panel().Size(114).Bg("#27506B").AuroraWaves("#E8B9ECE2",28,12).Mask(soft).Place(left:7,top:7)
                ).Size(128).Round(10).Place(left:14,top:60),
                Panel().Size(128).Round(10).Bg("#22343F").LightSweep("#E0E5B277",40,18).Place(left:147,top:60),
                Panel().Size(128).Round(10).Bg("#22343F").Particles("#C7B9EBDD",26,16).Place(left:280,top:60),
                Text("SOFT IMAGE ALPHA",10,TextWeight.Bold,"#C4D7D6").Place(left:14,top:195),
                Text("SWEEP / LIGHT",10,TextWeight.Bold,"#C4D7D6").Place(left:147,top:195),
                Text("PARTICLES",10,TextWeight.Bold,"#C4D7D6").Place(left:280,top:195)
            ).Bg("#101D27"),420,220);
            Draw(art);
            Need(r.ParticleLayersDrawn==(gr==null?0:3)&&r.AlphaMasksCached==1,"visual proof uses real mask and capped shader family");
            Write(art,"aurora-material-"+backend+".png");
            scene.Unmount();Draw(s);
        }
        Console.WriteLine($"{backend} alpha + FX PASS.");
    }
    static SKSurface SurfaceCpu(int w,int h)=>SKSurface.Create(new SKImageInfo(w,h,SKColorType.Rgba8888,SKAlphaType.Premul));
    sealed class Clock:TimeProvider{long now;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>now;public void Tick(int ms)=>now+=ms;}
}
