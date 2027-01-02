using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int passed=0,failed=0;
void Need(bool ok,string name){if(!ok)throw new Exception(name);}
void Run(string name,Action action){try{action();passed++;Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+" "+e.Message+"\n"+e.StackTrace);}}
LayoutBox Find(RenderScene s,string id){foreach(var box in s.Boxes)if(box.Node.Id==id)return box;throw new Exception("no "+id);}
LayoutBox LinkOf(RenderScene s,string tile){
    var boxes=s.Boxes;for(int i=0;i<boxes.Length;i++)if(boxes[i].Node.Id==tile)
        for(int j=i+1;j<=boxes[i].LastDescendantIndex;j++)if(boxes[j].Node.Id.StartsWith("inline-link-",StringComparison.Ordinal))return boxes[j];
    throw new Exception("link not realized in "+tile);
}
void Click(RenderScene s,float x,float y){s.PressPointer(x,y);s.ReleasePointer(x,y)?.Invoke();}
using var renderer=new SkiaRenderer();
bool Red(SKColor c)=>c.Red>180&&c.Green<100&&c.Blue<100&&c.Alpha>100;

Run("rich link with state flat transform cannot paint away from its hit box",()=>{
    var s=new RenderScene();int clicked=0;var x=new State<double>(100);
    try{
        var label=RichText("label",Link("LINK",()=>clicked++,"#FF1111",size:24)).Size(180,42).AnimateOnChange(x,MotionProperty.TranslateX);
        s.Mount(Overlay(label.Place(left:10,top:10)).Size(250,100));
    }
    catch(InvalidOperationException){return;} // Explicit rejection is a documented safe contract.
    s.Arrange(250,100,renderer);
    using var image=new SKBitmap(250,100);using var canvas=new SKCanvas(image);
    canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);
    var link=LinkOf(s,"label");int outside=0,visibleClick=0;
    for(int y=0;y<image.Height;y++)for(int xx=0;xx<image.Width;xx++)if(Red(image.GetPixel(xx,y))){
        if(!link.ProjectedBounds.Contains(xx+.5f,y+.5f)){
            outside++;
            if(outside==1)Click(s,xx+.5f,y+.5f);
        }
    }
    visibleClick=clicked;
    if(outside>0)Click(s,link.ProjectedBounds.X+link.ProjectedBounds.Width/2,link.ProjectedBounds.Y+link.ProjectedBounds.Height/2);
    Need(outside==0 || (visibleClick==1 && clicked==1),$"paint-only link escaped hit box: {outside} red pixels outside; visible click={visibleClick}; after ghost click={clicked}");
});
Run("new flat motion effects use the same link-transform safety contract",()=>{
    foreach(var property in new[]{MotionProperty.TranslateY,MotionProperty.Rotate,MotionProperty.Scale}){
        var s=new RenderScene();bool rejected=false;
        try {
            s.Mount(RichText("link",Link("Tap",()=>{})).AnimateOnChange(new State<double>(2),property));
        } catch(InvalidOperationException){rejected=true;}
        Need(rejected,"unsafe paint-only track "+property);
    }
    foreach(var effect in new[]{Entrance.Pop,Entrance.Rise,Entrance.Bounce}){
        var s=new RenderScene();bool rejected=false;
        try{s.Mount(RichText("link",Link("Tap",()=>{})).Enter(effect,120));}
        catch(InvalidOperationException){rejected=true;}
        Need(rejected,"unsafe paint-only entrance "+effect);
    }
    var fade=new RenderScene();fade.Mount(RichText("link",Link("Tap",()=>{})).Enter(Entrance.Fade,120));
    fade.Arrange(150,80,renderer);Need(LinkOf(fade,"link").Node is not null,"fade remains supported");
});
Run("rich link supports inherited projected State rotation and opacity",()=>{
    var s=new RenderScene();int clicks=0;var turn=new State<double>(32);var opacity=new State<double>(1);
    var label=RichText("label",Link("PROJECTED",()=>clicks++,"#FF1111",size:22)).Size(185,45)
        .AnimateOnChange(turn,MotionProperty.RotateY).AnimateOnChange(opacity,MotionProperty.Opacity).Perspective(450);
    s.Mount(Overlay(label.Place(left:30,top:15)).Size(260,100));s.Arrange(260,100,renderer);
    using var img=new SKBitmap(260,100);using var canvas=new SKCanvas(img);canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);
    var link=LinkOf(s,"label");
    int pixels=0;for(int y=0;y<100;y++)for(int x=0;x<260;x++)if(Red(img.GetPixel(x,y))){pixels++;if(pixels==1)Click(s,x+.5f,y+.5f);}
    Need(pixels>15&&clicks==1&&s.IsFocusable(link),"painted projected link hit");
});
Run("State projected virtual viewport matches fixed projection at identical angle",()=>{
    foreach(var property in new[]{MotionProperty.RotateX,MotionProperty.RotateY}){
    int staticHit=-1,dynamicHit=-1;var angle=new State<double>(35);
    RenderScene Make(bool dynamic){
        var s=new RenderScene();
        var grid=VirtualGrid("grid",50,60,40,i=>Panel($"t{i}").Background("#DD2233").OnClick(()=>{
            if(dynamic)dynamicHit=i;else staticHit=i;
        }),10).Size(180,100).Perspective(320);
        if(dynamic)grid.AnimateOnChange(angle,property);
        else if(property==MotionProperty.RotateX)grid.Rotate(x:35);else grid.Rotate(y:35);
        s.Mount(VStack(0,Panel().Height(40),grid).Size(220,110));s.Arrange(220,110,renderer);return s;
    }
    var fixedScene=Make(false);var stateScene=Make(true);
    using var fixedImage=new SKBitmap(220,110);using var dynamicImage=new SKBitmap(220,110);
    using var fixedCanvas=new SKCanvas(fixedImage);using var dynamicCanvas=new SKCanvas(dynamicImage);
    void Draw(RenderScene s,SKCanvas c){c.Clear(SKColors.Transparent);renderer.Draw(c,s);}
    Draw(fixedScene,fixedCanvas);Draw(stateScene,dynamicCanvas);
    var beforeFixed=fixedScene.ScrollViewports[0];var beforeState=stateScene.ScrollViewports[0];
    fixedScene.ScrollTo(beforeFixed.Node,double.PositiveInfinity);stateScene.ScrollTo(beforeState.Node,double.PositiveInfinity);
    fixedScene.Arrange(220,110,renderer);stateScene.Arrange(220,110,renderer);
    Draw(fixedScene,fixedCanvas);Draw(stateScene,dynamicCanvas);
    int diff=0,red=0;
    for(int y=0;y<110;y++)for(int x=0;x<220;x++){
        var a=fixedImage.GetPixel(x,y);var b=dynamicImage.GetPixel(x,y);
        if(a!=b)diff++;
        if(Red(a)&&a.Alpha==255){
            red++;
            if(red==30){Click(fixedScene,x+.5f,y+.5f);Click(stateScene,x+.5f,y+.5f);}
        }
    }
    Console.WriteLine($"projection comparison {property}: fixed max={beforeFixed.MaximumOffset}, State max={beforeState.MaximumOffset}, raster difference={diff}, hits fixed={staticHit}, State={dynamicHit}, red pixels={red}");
    Need(beforeFixed.Bounds==beforeState.Bounds&&beforeFixed.MaximumOffset==beforeState.MaximumOffset&&diff==0&&red>=30&&staticHit>=0&&staticHit==dynamicHit,
        "state viewport/paint/hit disagrees with same static projected geometry");
    }
});
Run("paint-only state does not opt a plain clipped viewport into local projection",()=>{
    var a=new RenderScene();var b=new RenderScene();
    FluentElement Grid()=>VirtualGrid("plain",50,60,40,i=>Panel($"n{i}"),10).Size(180,100);
    a.Mount(VStack(0,Panel().Height(40),Grid()).Size(220,110));
    b.Mount(VStack(0,Panel().Height(40),Grid().AnimateOnChange(new State<double>(1),MotionProperty.Opacity)).Size(220,110));
    a.Arrange(220,110,renderer);b.Arrange(220,110,renderer);
    Need(a.ScrollViewports[0].Bounds==b.ScrollViewports[0].Bounds&&a.ScrollViewports[0].MaximumOffset==1170&&b.ScrollViewports[0].MaximumOffset==1170,"flat state remains on flat scroll geometry");
});
Run("animated ancestor retarget keeps local virtual scrolling and child alpha projection",()=>{
    var clock=new Clock();var angle=new State<double>(20);var alpha=GroupMask.Alpha(2,2,new byte[]{255,255,0,255});
    int dynamicHit=-1,staticHit=-1;
    RenderScene Make(bool dynamic,double value){
        var s=dynamic?new RenderScene(clock):new RenderScene();
        var grid=VirtualGrid("grid",200,60,40,i=>Panel($"t{i}").Background("#DD2233").Mask(alpha)
            .OnClick(()=>{if(dynamic)dynamicHit=i;else staticHit=i;})
            .Overlay().Child(Panel("face").Size(14,14).Place(left:14,top:8).Rotate(x:8).Background("#22CC33")),10).Size(180,100);
        var parent=Panel("tilt").Size(180,100).Perspective(320).Child(grid);
        if(dynamic)parent.AnimateOnChange(angle,MotionProperty.RotateY,ms:200,curve:AnimationCurve.Linear);
        else parent.Rotate(y:value);
        s.Mount(VStack(0,Panel().Height(40),parent).Size(220,110));s.Arrange(220,110,renderer);return s;
    }
    using var dynamicImage=new SKBitmap(220,110);using var dynamicCanvas=new SKCanvas(dynamicImage);
    using var staticImage=new SKBitmap(220,110);using var staticCanvas=new SKCanvas(staticImage);
    void Draw(RenderScene s,SKCanvas c){c.Clear(SKColors.Transparent);renderer.Draw(c,s);}
    var state=Make(true,20);Draw(state,dynamicCanvas);
    var node=state.ScrollViewports[0].Node;double max=state.ScrollViewports[0].MaximumOffset;
    Need(state.ScrollTo(node,700),"initial scroll");state.Arrange(220,110,renderer);Draw(state,dynamicCanvas);
    angle.Value=60;state.Arrange(220,110,renderer);Draw(state,dynamicCanvas);clock.Advance(100);Draw(state,dynamicCanvas);
    Need(state.HasActiveAnimations&&state.ScrollViewports[0].Offset==700,"mid-flight offset stable");
    void EqualAt(double value,double offset,bool exerciseWheel){
        var fixedScene=Make(false,value);var fixedNode=fixedScene.ScrollViewports[0].Node;
        fixedScene.ScrollTo(fixedNode,offset);fixedScene.Arrange(220,110,renderer);
        Draw(fixedScene,staticCanvas);Draw(state,dynamicCanvas);
        int diff=0,red=0;float px=0,py=0;
        for(int y=0;y<110;y++)for(int x=0;x<220;x++){
            var a=staticImage.GetPixel(x,y);var b=dynamicImage.GetPixel(x,y);
            if(a!=b)diff++;
            if(Red(a)&&a.Alpha==255){red++;if(red==40){px=x+.5f;py=y+.5f;}}
        }
        dynamicHit=staticHit=-1;
        Click(state,px,py);Click(fixedScene,px,py);
        Console.WriteLine($"retarget eq angle={value}, offset={offset}, diff={diff}, hits dynamic={dynamicHit}/static={staticHit}");
        Need(red>=40&&diff==0&&dynamicHit>=0&&dynamicHit==staticHit,"alpha child raster/picking at sample angle "+value);
        Need(state.ScrollViewports[0].MaximumOffset==max&&fixedScene.ScrollViewports[0].MaximumOffset==max&&state.ScrollViewports[0].Offset==offset,"stable max/offset");
        if(exerciseWheel){
            Need(state.ScrollBy(px,py,40)&&fixedScene.ScrollBy(px,py,40),"wheel through projected content");
            state.Arrange(220,110,renderer);fixedScene.Arrange(220,110,renderer);
            Need(state.ScrollViewports[0].Offset==offset+40&&fixedScene.ScrollViewports[0].Offset==offset+40,"both scroll locally");
        }
    }
    EqualAt(40,700,true);
    Draw(state,dynamicCanvas);
    angle.Value=-15;state.Arrange(220,110,renderer);Draw(state,dynamicCanvas);
    EqualAt(40,740,false); // Retarget begins from the visual sample, not the old endpoint.
    clock.Advance(100);Draw(state,dynamicCanvas);
    EqualAt(12.5,740,false);
    clock.Advance(100);Draw(state,dynamicCanvas);
    Need(!state.HasActiveAnimations,"retarget finishes without idle timestamp demand");
});
Run("virtual grid styled rich link + individual alpha masks reflow focus and eviction",()=>{
    var s=new RenderScene();int clicks=-1,invalidations=0;
    var tileStates=new Dictionary<int,State<double>>();
    var alpha=GroupMask.Alpha(4,1,new byte[]{255,255,255,0});
    var style=new FluentStyle { Bg=ThemeColor.SurfaceRaised,Padding=8 };
    s.Palette=FluentPalette.Light.With(ThemeColor.SurfaceRaised,"#336688");s.LayoutInvalidated+=()=>invalidations++;
    s.Mount(VirtualGrid("grid",500,90,50,i=>{
        var opacity=new State<double>(1);tileStates[i]=opacity;
        return Panel($"tile{i}").UseStyle(style).Mask(alpha).AnimateOnChange(opacity,MotionProperty.Opacity)
            .Child(RichText("rich",Link("Open",()=>clicks=i,"#FF1111",size:17)).Height(30));
    },10).Height(120));
    s.Arrange(500,120,renderer);
    var before=LinkOf(s,"tile4").Node;
    Need(s.FocusNode(before),"focus last column link");
    s.Arrange(95,120,renderer);
    var now=LinkOf(s,"tile4");Need(s.Focused==before&&now.Node==before&&s.IsFocusable(now),"rich child identity follows virtual tile reflow");
    var slot=Find(s,"tile4").Bounds;
    using var img=new SKBitmap(95,120);using var canvas=new SKCanvas(img);
    canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);
    var screenshotY=(int)Math.Clamp(slot.Y+slot.Height-3,0,119);
    Need(img.GetPixel(2,screenshotY).Alpha>0&&img.GetPixel(76,screenshotY).Alpha==0,"alpha clip inside actual virtual tile");
    Click(s,now.Bounds.X+now.Bounds.Width/2,now.Bounds.Y+now.Bounds.Height/2);Need(clicks==4,"visible link clicked");
    var prior=tileStates[4];s.Palette=FluentPalette.Light.With(ThemeColor.SurfaceRaised,"#AA5522");canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);
    Need(img.GetPixel(2,screenshotY).Red==0xaa&&img.GetPixel(76,screenshotY).Alpha==0,"style palette redraw preserves mask");
    var point=(now.Bounds.X+now.Bounds.Width/2,now.Bounds.Y+now.Bounds.Height/2);
    s.PressPointer(point.Item1,point.Item2);
    s.ScrollTo(s.ScrollViewports[0].Node,10000);s.Arrange(95,120,renderer);
    int saved=invalidations;prior.Value=.3;Need(invalidations==saved,"evicted state's listener detached");
    s.ReleasePointer(point.Item1,point.Item2)?.Invoke();Need(clicks==4,"evicted link cannot fire or rebind to new tile");
});
Run("alpha mask + themed cached rows never displays prior palette",()=>{
    var s=new RenderScene();
    var style=new FluentStyle{Bg=ThemeColor.SurfaceRaised,Color=ThemeColor.Text};
    var row=Text("",size:12,id:"text-template").UseStyle(style);
    s.Mount(FluentElement.VirtualTextList("cached",1000,24,i=>"Row "+i,row,cachePixels:true).Size(140,72)
        .Mask(GroupMask.Alpha(2,1,new byte[]{0,255})));
    s.Palette=FluentPalette.Light.With(ThemeColor.SurfaceRaised,"#2266CC");
    s.Arrange(140,72,renderer);
    using var image=new SKBitmap(140,72);using var canvas=new SKCanvas(image);
    void Paint(){canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);}
    Paint();Paint();
    Need(image.GetPixel(2,3).Alpha==0&&image.GetPixel(110,3).Blue==0xcc,"masked cached row blue");
    s.Palette=FluentPalette.Light.With(ThemeColor.SurfaceRaised,"#EE7733");Paint();
    Need(image.GetPixel(2,3).Alpha==0&&image.GetPixel(110,3).Red==0xee,"cache must not preserve prior palette");
});
Run("virtual uniform row entrances have independent clocks and no stale cache",()=>{
    var clock=new Clock();var s=new RenderScene(clock);
    var row=Text("",size:14,id:"entrance-template").UseStyle(new FluentStyle{Bg="#CC2222"}).Enter(Entrance.Fade,120);
    s.Mount(FluentElement.VirtualTextList("animated",1000,28,i=>"Item "+i,row,cachePixels:true).Size(180,60));
    using var img=new SKBitmap(180,60);using var canvas=new SKCanvas(img);
    void Draw(){canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,s);}
    s.Arrange(180,60,renderer);Draw();clock.Advance(140);Draw();
    Need(!s.HasActiveAnimations,"first window settled");
    var old=Find(s,"entrance-template-0").Node;
    s.ScrollTo(s.ScrollViewports[0].Node,2800);s.Arrange(180,60,renderer);Draw();
    Need(!s.IsAvailable(old)&&s.HasActiveAnimations,"newly realized entrance independent");
    clock.Advance(150);Draw();Need(!s.HasActiveAnimations,"new window settles");
    s.Unmount();Need(!s.HasActiveAnimations,"unmount no stale clocks");
});
Console.WriteLine($"R17 cross B: {passed} passed, {failed} failed.");return failed==0?0:1;
sealed class Clock:TimeProvider
{
    private long _at;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>_at;
    public void Advance(long ms)=>_at+=ms;
}
