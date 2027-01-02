using FluentWinUI.Core;
using FluentWinUI.Presets;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

static class Program
{
    static int checks;
    static void Check(bool condition,string name){checks++;if(!condition)throw new Exception(name);}
    static void Throws<T>(Action a,string name) where T:Exception
    {try {a();} catch(T) {checks++;return;} throw new Exception(name);}

    static void Main(string[] args)
    {
        var v = new PresetViewport(240,120);
        var scene = new RenderScene();
        using var renderer = new SkiaRenderer();
        int starts=0,stops=0,clicks=0,calls=0,draws=0;bool failMount=false;
        void Mount(FluentElement view){if(failMount)throw new InvalidOperationException("transient mount");scene.Mount(view);scene.Arrange(v.Width,v.Height,renderer);}
        using var stage = new PresetStage(Mount,()=>{},()=>v) { SharedSourceScene=()=>scene };
        stage.FrameDemand+=state=>{if(state)starts++;else stops++;};
        FluentElement Page(bool detail) => Overlay(
            Panel("cover").Size(detail?60:20,detail?40:20).Place(left:detail?100:10,top:detail?50:10)
                .Bg(detail?"#0000FF":"#FF0000").OnClick(()=>clicks++),
            Panel("unchanged").Size(8).Bg("#00FF00").Place(right:4,top:4)
        ).Bg(detail?"#FFFFFF":"#000000");
        SKBitmap Frame()
        {
            using var s=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(v.Width*v.Scale),(int)Math.Ceiling(v.Height*v.Scale),
                SKColorType.Rgba8888,SKAlphaType.Premul));
            s.Canvas.Clear(SKColors.Transparent);s.Canvas.Scale(v.Scale);renderer.Draw(s.Canvas,scene);
            using var im=s.Snapshot();return SKBitmap.FromImage(im);
        }
        void Color(SKBitmap frame,int x,int y,SKColor c,string m)
        {var actual=frame.GetPixel(x,y);Check(actual==c,$"{m}: ({x},{y}) {actual} != {c}");}
        stage.Show(()=>Page(false));
        stage.TransitionShared(()=>{calls++;return Page(true);},"cover",200);
        Check(stage.IsTransitioning && stage.NeedsFrames && calls==1,"one destination factory");
        Check(stage.SharedPixelBytes==4*(20*20+60*40),"only two tight pixel buffers");
        Check(!scene.MoveFocus(false) && !scene.PressPointer(15,15),"overlay has no stale focus/click");
        using (var first=Frame()) {Color(first,15,15,SKColors.Red,"source at source bounds");Color(first,110,65,SKColors.White,"destination ghost hidden");Color(first,232,8,SKColors.Lime,"destination surroundings presented immediately");}
        stage.Advance(TimeSpan.FromMilliseconds(100));
        using (var mid=Frame())
        {
            var c=mid.GetPixel(65,40);Check(c.Red is 127 or 128 && c.Blue is 127 or 128 && c.Green==0 && c.Alpha==255,"one mixed hero at halfway geometry");
            Color(mid,15,15,SKColors.White,"no stale source ghost");Color(mid,110,65,SKColors.White,"no final-position ghost");
            if(args.Length>0){Directory.CreateDirectory(args[0]);using var p=mid.Encode(SKEncodedImageFormat.Png,100);using var file=File.Create(Path.Combine(args[0],"shared-mid.png"));p.SaveTo(file);}
        }
        failMount=true;
        Throws<InvalidOperationException>(()=>stage.Advance(TimeSpan.FromMilliseconds(100)),"failed shared live mount");
        Check(stage.IsTransitioning && stage.NeedsFrames && stage.SharedPixelBytes==4*(20*20+60*40),"shared failure preserves owned captures");
        using(var failed=Frame()) Color(failed,110,65,SKColors.Blue,"shared failed mount has terminal pixels");
        failMount=false;
        stage.Advance(TimeSpan.Zero);
        Check(!stage.IsTransitioning && !stage.NeedsFrames && stage.SharedPixelBytes==0,"settle releases resources/clock");
        using(var done=Frame()) Color(done,110,65,SKColors.Blue,"live destination");
        Check(scene.PressPointer(110,65),"landed target hit");scene.ReleasePointer(110,65)?.Invoke();Check(clicks==1,"click invokes once");

        // A cropped translucent asset must not carry its original background into the destination.
        stage.Show(()=>Overlay(Circle(20,"#80FF0000",id:"art").Place(left:10,top:10)).Bg("#000000"));
        stage.TransitionShared(()=>Overlay(Circle(20,"#800000FF",id:"art").Place(left:30,top:10)).Bg("#FFFFFF"),"art",200);
        stage.Advance(TimeSpan.FromMilliseconds(100));
        using(var alpha=Frame())
        {
            Color(alpha,20,10,SKColors.White,"rounded transparent corners preserve new page");
            var c=alpha.GetPixel(30,20);Check(c.Alpha==255 && c.Red is >=189 and <=193 && c.Green is >=125 and <=129 && c.Blue is >=189 and <=193,"translucent premul crossfade on white");
        }
        stage.ViewChanged();
        // A card carries its child drawing even if the parent has no paint of its own.
        FluentElement CardPage(bool detail)=>Overlay(Overlay("hero",Panel("fill").Bg("#123456").Size(9).Place(left:5,top:5))
            .Size(25).Place(left:detail?80:10,top:10));
        stage.Show(()=>CardPage(false));stage.TransitionShared(()=>CardPage(true),"hero",200);
        stage.Advance(TimeSpan.FromMilliseconds(100));using(var sub=Frame()) Color(sub,52,17,SKColor.Parse("123456"),"child moves with card");
        stage.ViewChanged();

        // Factory is never re-run; mounts and focus remain under a single navigation owner.
        stage.Show(()=>Page(false));stage.TransitionShared(()=>{stage.Show(()=>Text("newer"));return Page(true);},"cover",200);
        Check(scene.Boxes[0].Node.Text=="newer"&&!stage.NeedsFrames,"reentrant navigation wins");
        stage.Show(()=>Page(false));stage.TransitionShared(()=>Page(true),"cover");
        stage.TransitionShared(()=>Page(false),"cover");stage.Advance(TimeSpan.FromSeconds(1));
        Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0,"interruptions don't chain retained images");
        stage.Show(()=>Page(false));stage.TransitionShared(()=>Page(true),"cover");v=new(240,120,1.25f);stage.Advance(TimeSpan.FromMilliseconds(1));
        Check(!stage.NeedsFrames,"DPI change settles");
        stage.Show(()=>Page(false));stage.TransitionShared(()=>Page(true),"cover");stage.ReducedMotion=true;
        Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0,"mid-transition reduced motion releases surfaces");
        stage.Show(()=>Page(false));stage.TransitionShared(()=>Page(true),"cover");Check(!stage.NeedsFrames,"reduced-motion start");stage.ReducedMotion=false;

        void Fallback(Func<FluentElement> src,Func<FluentElement> dst,string reason)
        {stage.Show(src);stage.TransitionShared(dst,"cover");Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0&&stage.LastFallback==reason,"fallback "+reason+" got "+stage.LastFallback);}
        Fallback(()=>Page(false),()=>Text("missing"),"shared-missing-id");
        Fallback(()=>Page(false),()=>HStack(VStack(Panel("cover").Size(10)),VStack(Panel("cover").Size(15))),"shared-duplicate-id");
        Fallback(()=>Page(false),()=>VStack(Panel("cover").Size(20), TextBox("edit","name")),"native-editor-or-surface");
        Fallback(()=>Page(false),()=>VStack(Panel("cover").Size(20)).Opacity(.5),"shared-ancestor-effect");
        Fallback(()=>Page(false),()=>Panel("cover").Size(20).Blur(2),"shared-backdrop");
        Fallback(()=>Page(false),()=>Overlay(Panel("cover").Size(20),Panel("glass").Size(30).Blur(4)),"shared-backdrop");

        // The declarative tree has not scrolled. Only the arranged live source knows the offset.
        v=new(240,120);
        stage.Show(()=>VStack("scroll-page",0,Panel("spacer").Height(58),
            Panel("cover").Size(20).Bg("#FF0000"),Panel("more").Height(180)).Scroll());
        Check(scene.ScrollTo(scene.Boxes[0].Node,30),"live: source has a scroll offset");
        scene.Arrange(v.Width,v.Height,renderer);
        var scrolled=scene.Boxes.ToArray().Single(x=>x.Node.Id=="cover").Bounds;
        Check(scrolled.Y < 58 && scrolled.Y >= 0,"live: card arranged above declarative position");
        stage.TransitionShared(()=>Page(true),"cover",200);
        Check(stage.NeedsFrames,"live: scrolled source found, fallback="+stage.LastFallback);
        using(var frame=Frame())Color(frame,(int)(scrolled.X+scrolled.Width/2),(int)(scrolled.Y+scrolled.Height/2),SKColors.Red,"live: current rather than initial scroll position");
        stage.ViewChanged();

        v=new(3840,2160);stage.Show(()=>Page(false));stage.TransitionShared(()=>Page(true),"cover");
        Check(stage.NeedsFrames&&stage.SharedPixelBytes==11200,"4K small element does not allocate page-size images");stage.ViewChanged();
        Fallback(()=>Page(false),()=>Panel("cover").Size(1900,1400),"shared-element-budget");
        v=new(240,120);stage.Show(()=>Page(false));
        Throws<ArgumentException>(()=>stage.TransitionShared(()=>Page(true),"@auto:0"),"implicit ID");
        Throws<ArgumentException>(()=>stage.TransitionShared(()=>Page(true)," "),"empty ID");
        Throws<ArgumentOutOfRangeException>(()=>stage.TransitionShared(()=>Page(true),"cover",-1),"invalid duration");

        // Layout/paint callbacks can navigate synchronously during capture.
        stage.Show(()=>Overlay(Panel("cover").Size(30).Draw(_=>{if(++draws==1)stage.Show(()=>Text("paint winner"));})));
        stage.TransitionShared(()=>Page(true),"cover");
        Check(scene.Boxes[0].Node.Text=="paint winner"&&!stage.NeedsFrames,"paint-time replacement wins");
        // Exercise the publicly browsable sample via its real button, not by calling the stage directly.
        v=new(340,320);
        var atlas=new PresetGallery.AtlasGallery(stage);
        stage.Show(()=>atlas.SharedCover(false));
        var button=scene.Boxes.ToArray().Single(b=>b.Node.Id=="atlas-shared-toggle").Bounds;
        float bx=button.X+button.Width/2,by=button.Y+button.Height/2;
        Check(scene.PressPointer(bx,by),"sample: tap the cover button");
        scene.ReleasePointer(bx,by)?.Invoke();
        Check(stage.IsTransitioning,"sample: shared flight starts, fallback="+stage.LastFallback);
        using(var frames=SKSurface.Create(new SKImageInfo(3*340+2*4,320)))
        {
            var canvas=frames.Canvas;canvas.Clear(SKColor.Parse("CFBB91"));
            for(int i=0;i<3;i++)
            {
                if(i>0)stage.Advance(TimeSpan.FromMilliseconds(190));
                using var frame=Frame(); using var image=SKImage.FromBitmap(frame); canvas.DrawImage(image,344*i,0,new SKSamplingOptions());
            }
            if(args.Length>0)
            {
                using var film=frames.Snapshot();using var png=film.Encode(SKEncodedImageFormat.Png,100);
                using var f=File.Create(Path.Combine(args[0],"atlas-shared-strip.png"));png.SaveTo(f);
            }
        }
        Check(!stage.NeedsFrames&&scene.Boxes.ToArray().Any(b=>b.Node.Text=="El Pacífico"),"sample: final live title and idle");
        v=new(240,120);stage.Show(()=>Page(false));
        stage.TransitionShared(()=>Page(true),"cover");stage.Dispose();
        Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0&&starts==stops,"dispose and balanced demand");
        scene.Unmount();
        Console.WriteLine($"PASS {checks} checks; one 240×120 and 3840×2160 flight held 11,200 RGBA bytes, 0 at idle; active clock edges {starts}/{stops}.");
    }
}
