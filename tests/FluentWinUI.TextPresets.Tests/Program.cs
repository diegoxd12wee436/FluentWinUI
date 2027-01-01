using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.TextPresets;
using SkiaSharp;

var look = new TextLook(32,TextWeight.Bold, Align:TextAlignment.Center);
int checks=0, endpoints=0, sequences=0;
var fx=Enum.GetValues<TextMotion>();
void Check(bool ok,string msg){ if(!ok)throw new Exception(msg); checks++; }
void Reject<T>(Action a,string why) where T:Exception {try{a();}catch(T){checks++;return;}throw new Exception(why);}
FluentElement Make(TextPresetStage s, TextMotion e, string value, TextLook l) => e switch {
    TextMotion.NumberCountUp=>s.Count(0,1200,1000,"id",l),
    TextMotion.RotatingWord or TextMotion.StrikeReplace=>s.Replace("ANTES",value,e,1000,"id",l),
    _=>s.Text(value,e,1000,"id",l)};
static FluentElement Plain(string value, TextLook l) => Fluent.Text(value,l.Size,l.Weight,l.Color,wrap:l.Wrap).TextAlign(l.Align);
static string Raster(FluentElement node,float dpi,int w,int h,FluentPalette palette,string? logical=null){
    using var renderer=new SkiaRenderer();var scene=new RenderScene{Palette=palette};scene.Mount(node.Size(w,h));
    scene.Arrange(w,h,renderer);
    if(logical is not null && (scene.Boxes.Length!=1 || scene.Boxes[0].Node.DisplayText!=logical || scene.Boxes[0].Node.AutomationName!=(string.IsNullOrWhiteSpace(logical)?null:logical)))
        throw new Exception("Semantic content changed: "+logical);
    using var surface=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(w*dpi),(int)Math.Ceiling(h*dpi)));
    surface.Canvas.Clear(SKColors.Transparent);surface.Canvas.Scale(dpi);renderer.Draw(surface.Canvas,scene);
    using var px=surface.PeekPixels();return Convert.ToHexString(SHA256.HashData(px.GetPixelSpan()));
}
var high=FluentPalette.CreateHighContrast(new(0,0,0),new(255,255,0),new(255,0,0),new(0,0,0),new(150,150,150));
var palettes=new[]{FluentPalette.Light,FluentPalette.Dark,high};
var names=new Dictionary<TextMotion,string>();
foreach(var e in fx){
    string label=e==TextMotion.NumberCountUp?"1200":"MAKE WAVES";
    foreach(float dpi in new[]{1f,1.25f,2f})foreach(var palette in palettes){
        using var s=new TextPresetStage();var n=Make(s,e,label,look);
        var expected=Raster(Plain(label,look),dpi,250,76,palette);
        string head=Raster(n,dpi,250,76,palette,label);
        s.Advance(TimeSpan.FromMilliseconds(310)); string mid=Raster(n,dpi,250,76,palette,label);
        if(palette==high){Check(head==expected&&mid==expected,$"contrast {e}");}
        else{
            Check(mid!=expected,$"mid indistinguishable {e} {dpi}");
            s.Replay("id"); s.Advance(TimeSpan.FromMilliseconds(110));s.Advance(TimeSpan.FromMilliseconds(200));
            Check(mid==Raster(n,dpi,250,76,palette,label),$"non-deterministic {e}");
            sequences++;if(dpi==1&&palette==FluentPalette.Dark)names[e]=mid;
        }
        s.Advance(TimeSpan.MaxValue); Check(Raster(n,dpi,250,76,palette,label)==expected,$"endpoint {e} {dpi}");endpoints++;
        Check(!s.IsActive,$"clock leaked {e}"); s.Replay("id"); s.ReducedMotion=true;
        Check(!s.IsActive && Raster(n,dpi,250,76,palette,label)==expected,$"reduce mid {e}");endpoints++;
    }
}
Check(names.Values.Distinct().Count()==20,"20 distinct midpoints on the common fixture");
// Whole native run fallback never fragments Unicode or wraps and still reaches exactly the native picture.
foreach(string text in new[]{"cafe\u0301","👩🏽‍💻👨‍👩‍👧‍👦","السلام عليكم","नमस्ते दुनिया","עברית text","one\ntwo",""})
foreach(var e in fx.Where(e=>e!=TextMotion.NumberCountUp))
foreach(float dpi in new[]{1f,1.25f,2f}){
    using var s=new TextPresetStage();var l=new TextLook(22,Wrap:true,Align:TextAlignment.Right);
    var n=s.Text(text,e,400,"unicode",l);var expected=Raster(Plain(text,l),dpi,108,72,FluentPalette.Dark);
    s.Advance(TimeSpan.FromMilliseconds(193));_ = Raster(n,dpi,108,72,FluentPalette.Dark,text);
    s.Advance(TimeSpan.FromMilliseconds(207));Check(Raster(n,dpi,108,72,FluentPalette.Dark,text)==expected,$"Unicode {e}, {text}");endpoints++;
}
using(var s=new TextPresetStage()){
    var events=new List<bool>();s.FrameDemand+=events.Add; s.Text("a",TextMotion.Wave,10,"a");s.Text("b",TextMotion.LetterBounce,20,"b");
    s.Advance(TimeSpan.FromMilliseconds(10));Check(s.IsActive,"2 clocks");s.Finish("b");Check(!s.IsActive,"finish");
    s.Replay("a");s.Remove("a");Check(events.SequenceEqual(new[]{true,false,true,false}),"demand edge sequence");
    s.Text("a",TextMotion.Wave,10,"one"); var updated=s.Text("b",TextMotion.Wave,10,"one");s.Advance(TimeSpan.MaxValue);
    Check(Raster(updated,1,100,50,FluentPalette.Light,"b")==Raster(Plain("b",new()),1,100,50,FluentPalette.Light),"retarget");
    Check(s.Remove("one")&&!s.Remove("one"),"remove twice");s.Clear();
    Reject<ArgumentNullException>(()=>s.Text(null!,TextMotion.Wave),"null"); Reject<ArgumentOutOfRangeException>(()=>s.Text("x",(TextMotion)555),"enum");
    Reject<ArgumentOutOfRangeException>(()=>s.Text("x",TextMotion.Wave,-1),"negative");
    Reject<ArgumentOutOfRangeException>(()=>s.Text("x",TextMotion.Wave,60001),"too long");
    Reject<ArgumentOutOfRangeException>(()=>s.Advance(TimeSpan.FromTicks(-1)),"negative delta");
    foreach(double size in new[]{double.NaN,double.PositiveInfinity,-1d,0d,9000d})Reject<ArgumentOutOfRangeException>(()=>s.Text("x",TextMotion.Wave,look:new(size)),"font");
    Reject<ArgumentException>(()=>s.Text("abc",TextMotion.NumberCountUp),"number");
    Reject<ArgumentOutOfRangeException>(()=>s.Replace("a","b",TextMotion.LetterFlip),"invalid swap");
    foreach(var (a,b) in new[]{(long.MinValue,long.MaxValue),(long.MaxValue,long.MinValue),(11L,11L),(0L,-300L)}){
        var n=s.Count(a,b,100,"n");s.Advance(TimeSpan.FromMilliseconds(50));
        long h=(long)decimal.Round(a+((decimal)b-a)/2,0,MidpointRounding.AwayFromZero);
        Check(Raster(n,1,500,50,FluentPalette.Light)==Raster(Plain(h.ToString(System.Globalization.CultureInfo.InvariantCulture),new()),1,500,50,FluentPalette.Light),"numeric midpoint");
    }
    s.Dispose();Reject<ObjectDisposedException>(()=>s.Advance(TimeSpan.Zero),"disposed");
}
// An owner can close synchronously from FrameDemand(false). Never invalidate its torn-down surface.
int stalePaints=0;using(var scope=new TextPresetStage(()=>stalePaints++)){
    scope.FrameDemand+=active=>{if(!active)scope.Dispose();};
    _=scope.Text("x",TextMotion.MaskRise,5,"bye");scope.Advance(TimeSpan.MaxValue);
    Check(stalePaints==0,"invalidate after dispose");
}
using(var scope=new TextPresetStage()){
    string huge=new('a',8192);scope.Text("brief",TextMotion.Wave,10,"hero");var native=scope.Text(huge,TextMotion.Wave,10,"hero");
    Check(!scope.IsActive&&!scope.Replay("hero"),"long text must take the bounded native fallback");
    Check(Raster(native,1,80,32,FluentPalette.Dark,huge)==Raster(Plain(huge,new()),1,80,32,FluentPalette.Dark),"long text fidelity");
    var rng=new Random(20270101);
    for(int i=0;i<96;i++){
        int w=rng.Next(1,261),h=rng.Next(1,85); var fx2=fx[rng.Next(fx.Length)]; string text=fx2==TextMotion.NumberCountUp?"1200":i%2==0?"Año cafe\u0301": "DJ / राग";
        var look2=new TextLook(rng.Next(6,65),(TextWeight)(100*(1+rng.Next(9))),Wrap:rng.Next(2)==1,Align:(TextAlignment)rng.Next(4));
        var node=Make(scope,fx2,text,look2);scope.Advance(TimeSpan.FromMilliseconds(rng.Next(1,999)));_=Raster(node,1.25f,w,h,FluentPalette.Dark,text);
        scope.Finish("id");Check(Raster(node,1.25f,w,h,FluentPalette.Dark,text)==Raster(Plain(text,look2),1.25f,w,h,FluentPalette.Dark),"random fits "+i);endpoints++;
    }
}
var measure=new Dictionary<string,object>();
foreach(var e in new[]{TextMotion.SplitHalves,TextMotion.Wave,TextMotion.NumberCountUp,TextMotion.ScrambleDecode}){
    using var s=new TextPresetStage();using var r=new SkiaRenderer();
    var scene=new RenderScene();scene.Mount(Make(s,e,e==TextMotion.NumberCountUp?"1200":"MAKE WAVES",look).Size(250,76));scene.Arrange(250,76,r);
    using var surface=SKSurface.Create(new SKImageInfo(250,76));var ms=TimeSpan.FromMilliseconds(3);
    void Frame(){s.Advance(ms);surface.Canvas.Clear(SKColors.Transparent);r.Draw(surface.Canvas,scene);}
    for(int i=0;i<20;++i)Frame();
    long t=Stopwatch.GetTimestamp(),b=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<160;++i)Frame();
    long alloc=GC.GetAllocatedBytesForCurrentThread()-b;
    measure[e.ToString()]=new{frames=160,managedBytes=alloc,cpuRasterWallMs=Stopwatch.GetElapsedTime(t).TotalMilliseconds};
}
var gl=args.Contains("--gl")?GlProof.Run():null;
Console.WriteLine(JsonSerializer.Serialize(new{gl,checks,endpoints,sequences,distinctMidframes=names.Values.Distinct().Count(),runtime=Environment.Version.ToString(),bench=measure},new JsonSerializerOptions{WriteIndented=true}));

