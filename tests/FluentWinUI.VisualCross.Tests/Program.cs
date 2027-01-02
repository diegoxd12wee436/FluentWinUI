using FluentWinUI.Core;
using FluentWinUI.Presets;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks=0, errors=0, samples=0;
void Check(bool ok,string what) { checks++; if(!ok) { if(errors++<20)Console.WriteLine("FAIL "+what); } }
using var r=new SkiaRenderer();
SKBitmap Frame(RenderScene s,float dpi=1,int w=180,int h=120) {
    var b=new SKBitmap((int)Math.Ceiling(w*dpi),(int)Math.Ceiling(h*dpi));
    using var c=new SKCanvas(b); c.Clear(SKColors.Transparent);c.Scale(dpi);r.Draw(c,s);return b;
}
byte[] Digest(SKBitmap b)=>System.Security.Cryptography.SHA256.HashData(b.Bytes);
foreach(float dpi in new[]{1f,1.25f,1.5f})
{
    var clock=new Clock();var s=new RenderScene(clock);
    s.Mount(Overlay(Overlay("mask",Panel("ink").Bg("#FF0000").Size(100,70).OnClick(()=>{}))
        .Size(100,70).Place(left:40,top:20).Mask(GroupMask.Diamond)
        .Rotate(y:Motion.Keyframes((0,-55),(50,0),(100,47))).Perspective(260)));
    s.Arrange(180,120,r);
    int previous=-1;
    foreach(int delta in new[]{0,28,22,25,25})
    {
        clock.Tick(delta);using var b=Frame(s,dpi);int ink=0,bad=0;
        for(int y=4;y<b.Height-3;y+=3) for(int x=4;x<b.Width-3;x+=3)
        {
            var pixel=b.GetPixel(x,y);bool red=pixel==SKColors.Red;
            if(!red && pixel.Alpha!=0 || b.GetPixel(x-2,y)!=pixel || b.GetPixel(x+2,y)!=pixel ||
                b.GetPixel(x,y-2)!=pixel || b.GetPixel(x,y+2)!=pixel)continue;
            s.MovePointer((x+.5f)/dpi,(y+.5f)/dpi,false);
            if(red)ink++; if(red!=(s.Hovered?.Id=="ink"))bad++;samples++;
        }
        Check(ink>70 && bad==0,$"keyframe masked child raster vs hit dpi {dpi}, t={clock.GetTimestamp()}, divergent={bad}, ink={ink}");
        if(clock.GetTimestamp()==50)Check(ink>previous,"rotating mask widens at zero angle");
        previous=ink;
    }
    using var end=Frame(s,dpi);s.PaintMotionEnabled=false;clock.Tick(1000);using var reduced=Frame(s,dpi);
    Check(Digest(end).SequenceEqual(Digest(reduced))&&!s.HasActiveAnimations,"static terminal face, no animation demand");
}
{
    var s=new RenderScene();int a=0,b=0;var pos=new ScrollPosition();var outer=new ScrollPosition();
    s.Mount(VStack("outer",0,Overlay("ellipse",HStack("rail",0,
        Panel("first").Size(100,70).Bg("#FF0000").OnClick(()=>a++),
        Panel("second").Size(140,70).Bg("#0000FF").OnClick(()=>b++))
        .Size(100,70).Scroll(ScrollAxis.Horizontal,pos)).Size(100,70).Mask(GroupMask.Ellipse),
        Panel("tall").Height(400)).Size(120,90).Scroll(outer));
    s.Arrange(180,120,r);
    Check(!s.ScrollBy(3,3,100,ScrollAxis.Horizontal)&&pos.Offset==0,"masked corner rejects horizontal wheel");
    Check(s.ScrollBy(50,30,100,ScrollAxis.Horizontal)&&pos.Offset==100,"middle horizontal wheel");
    s.Arrange(180,120,r);using var f=Frame(s);
    Check(f.GetPixel(50,30)==SKColors.Blue&&f.GetPixel(3,3).Alpha==0,"horizontal scroll affects drawn masked child");
    s.PressPointer(3,3);s.ReleasePointer(3,3)?.Invoke();s.PressPointer(50,30);s.ReleasePointer(50,30)?.Invoke();
    Check(a==0&&b==1,"masked ghost no action, live child exactly once");
    Check(s.ScrollBy(3,3,20)&&outer.Offset==20&&pos.Offset==100,"ordinary vertical ancestor still accepts wheel");
}
{
    var s=new RenderScene();var vp=new PresetViewport(180,120);int src=0,dst=0,calls=0;
    void Mount(FluentElement e){s.Mount(e);s.Arrange(vp.Width,vp.Height,r);}
    using var stage=new PresetStage(Mount,()=>{},()=>vp){SharedSourceScene=()=>s};
    FluentElement Page(bool target,bool mask=false,bool blur=false)
    {
        var hero=Panel("hero").Size(40).Bg(target?"#0000FF":"#FF0000").OnClick(()=>{if(target)dst++;else src++;});
        var wrapper=Overlay("wrapper",hero).Size(40).Place(left:target?100:15,top:15);
        if(mask)wrapper.Mask(GroupMask.Diamond);if(blur)wrapper.GroupBlur(2);
        return Overlay(wrapper);
    }
    foreach(var mode in new[]{"src-mask","dst-mask","src-blur","dst-blur"})
    {
        stage.Show(()=>Page(false,mode=="src-mask",mode=="src-blur"));
        stage.TransitionShared(()=>{calls++;return Page(true,mode=="dst-mask",mode=="dst-blur");},"hero",240);
        Check(stage.LastFallback=="shared-compositing-group"&&!stage.NeedsFrames&&stage.SharedPixelBytes==0,"immediate safe fallback "+mode);
        using var f=Frame(s);
        Check(f.GetPixel(120,35)==SKColors.Blue&&f.GetPixel(35,35).Alpha==0,"no ghost fallback "+mode);
        s.PressPointer(35,35);s.ReleasePointer(35,35)?.Invoke();s.PressPointer(120,35);s.ReleasePointer(120,35)?.Invoke();
    }
    Check(calls==4&&dst==4&&src==0,"one factory and one destination click per fallback");
    var pos=new ScrollPosition(65);
    stage.Show(()=>HStack("source-rail",0,Panel("leading").Size(80,30),Panel("hero").Size(30).Bg("#FF0000"),
        Panel("tail").Size(220,30)).Size(100,40).Scroll(ScrollAxis.Horizontal,pos));
    var box=s.Boxes.ToArray().Single(b=>b.Node.Id=="hero");
    Check(pos.Offset==65&&box.Bounds.X==15,"horizontal arranged source rect");
    stage.TransitionShared(()=>Page(true),"hero",200);
    Check(stage.NeedsFrames&&stage.SharedPixelBytes>0,"flight recovers and captures live scrolled source "+stage.LastFallback);
    using(var f=Frame(s))Check(f.GetPixel(25,15)==SKColors.Red&&f.GetPixel(86,15).Alpha==0,"captured horizontal source at live coords");
    stage.Advance(TimeSpan.FromMilliseconds(73));vp=new(180,120,1.5f);stage.ViewChanged();
    Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0,"dpi cancellation releases endpoints");
    using(var f=Frame(s,1.5f))Check(f.GetPixel(180,52)==SKColors.Blue&&f.GetPixel(39,23).Alpha==0,"resolved destination after resize");
}
{
    // Capturing one hero must not mutate the unrelated running clock in the still-live
    // source if the next page factory cannot open. No host invalidation/animation is guessed.
    var clock=new Clock();var s=new RenderScene(clock);
    void Mount(FluentElement e){s.Mount(e);s.Arrange(180,120,r);}
    using var stage=new PresetStage(Mount,()=>{},()=>new(180,120)){SharedSourceScene=()=>s};
    stage.Show(()=>Overlay(Panel("hero").Size(20).Bg("#FF0000"),
        Panel("notice").Place(left:80,top:20).Size(40).Bg("#0000FF").Opacity(Motion.Keyframes((0,0),(100,1)))));
    using(var start=Frame(s)){} clock.Tick(50);
    using var before=Frame(s);byte alpha=before.GetPixel(90,30).Alpha;
    Check(alpha is >=125 and <=130&&s.HasActiveAnimations,"live sibling midway before failed navigation");
    try{stage.TransitionShared(()=>throw new FormatException("next page rejected"),"hero",200);Check(false,"exception contract");}
    catch(FormatException){Check(true,"exception contract");}
    Check(!stage.NeedsFrames&&stage.SharedPixelBytes==0,"failed navigation does not retain endpoints");
    bool demand=s.HasActiveAnimations;
    using var after=Frame(s);
    Check(demand&&after.GetPixel(90,30).Alpha==alpha,"failed navigation preserves sibling keyframe phase and frame demand; before="+alpha+" after="+after.GetPixel(90,30).Alpha+" demand="+demand);
    clock.Tick(50);using var final=Frame(s);
    Check(final.GetPixel(90,30).Alpha==255&&!s.HasActiveAnimations,"finite sibling ends on original deadline; normal full frame goes idle");
    stage.Show(()=>Panel("plain").Size(120,80).Bg("#00FF00"));
    using var replaced=Frame(s);Check(!s.HasActiveAnimations&&replaced.GetPixel(90,30)==SKColors.Lime,"remount discards old clock");
}
{
    var clock=new Clock();var s=new RenderScene(clock); bool arm=false;int nested=0;
    void Mount(FluentElement e){s.Mount(e);s.Arrange(180,120,r);}
    using var stage=new PresetStage(Mount,()=>{},()=>new(180,120)){SharedSourceScene=()=>s};
    stage.Show(()=>Overlay(
        Panel("notice").Place(left:80,top:20).Size(40).Bg("#0000FF").Opacity(Motion.Keyframes((0,0),(100,1))),
        Panel("hero").Size(20).Bg("#FF0000"),Panel("dynamic").Size(8).Place(left:140,top:15).Draw(_=>{
            if(!arm)return;arm=false;
            try{stage.TransitionShared(()=>throw new FormatException("rejected"),"hero",200);}
            catch(FormatException){nested++;}
        })));
    using(var zero=Frame(s)){}clock.Tick(50);arm=true;using(var mid=Frame(s)){}
    clock.Tick(25);using var after=Frame(s);
    Check(nested==1&&after.GetPixel(90,30).Alpha is >=190 and <=193,"a nested shared capture leaves outer full-frame samples alive; alpha="+after.GetPixel(90,30).Alpha);
}
Console.WriteLine($"Cross-R15: {checks-errors}/{checks} checks, {samples} unambiguous animation pixel/hit comparisons.");return errors>0?1:0;
sealed class Clock:TimeProvider { long now;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>now;public void Tick(int n)=>now+=n; }
