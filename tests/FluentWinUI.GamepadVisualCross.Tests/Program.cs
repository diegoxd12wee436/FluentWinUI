using FluentWinUI.Core;
using FluentWinUI.Gamepad;
using FluentWinUI.Skia;
using FluentWinUI.Presets;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks=0,failed=0;
void Check(bool value,string label){checks++;if(!value){failed++;Console.WriteLine("FAIL "+label);}}
void Case(string label,Action verify){try{verify();}catch(Exception e){failed++;Console.WriteLine("FAIL "+label+": "+e);}}
RenderNode Node(RenderScene s,string id)=>s.Boxes.ToArray().Single(b=>b.Node.Id==id).Node;

Case("gamepad + inventory drag and modal lifecycle",()=>{
    var scene=new RenderScene();var clock=new Clock();int dropped=0,canceled=0,clicked=0,modalClicked=0;
    var nav=new GamepadNavigator((key,repeat)=>{scene.Navigate(key,repeat,selectInitial:true);scene.Arrange(220,160);},clock){Enabled=true};
    void Send(GamepadButton b,int ms=0){clock.Tick(ms);nav.Update(new(b));}
    void Tap(GamepadButton b){Send(GamepadButton.None);Send(b);Send(GamepadButton.None);}
    void Mount(FluentElement e){scene.Mount(e);scene.Arrange(220,160);}
    FluentElement Deck(Action<int>? onDrop=null,Func<int,bool>? accept=null)
        => HStack("inventory",0,Button("item",id:"item").Size(75,50).OnClick(()=>clicked++).DragSource(7,onCancel:()=>canceled++),
            Panel("slot").Size(75,50).DropTarget<int>(onDrop??(x=>dropped+=x),accept).OnClick(()=>clicked++));
    void Begin(){scene.FocusNode(Node(scene,"item"));scene.Navigate(FluentKey.Space);Check(scene.IsDragging,"Space begins one drag");}

    Mount(Deck());Begin();Tap(GamepadButton.Right);
    Check(scene.Focused?.Id=="slot","gamepad spatial navigation moves carried item to slot");
    Send(GamepadButton.Accept);Send(GamepadButton.Accept,2000);
    Check(dropped==7&&canceled==0&&clicked==0&&!scene.IsDragging,"A confirms once; held A never clicks slot afterwards");
    Send(GamepadButton.None);
    Begin();Tap(GamepadButton.Right);Send(GamepadButton.Back);Send(GamepadButton.Back,2000);
    Check(dropped==7&&canceled==1&&clicked==0&&!scene.IsDragging&&scene.Focused?.Id=="item","B cancels drag once and restores source");
    Send(GamepadButton.None);

    // Back uses the same semantic Escape as keyboard navigation: first cancel
    // the innermost interaction, then dismiss the modal on a separate press.
    scene.FocusNode(Node(scene,"slot"));scene.ShowPopup(Deck());scene.Arrange(220,160);
    var modalSource=scene.Boxes.ToArray().Last(b=>b.Node.Id=="item").Node;
    scene.FocusNode(modalSource);scene.Navigate(FluentKey.Space);Check(scene.IsDragging,"drag within modal");
    Tap(GamepadButton.Right);Send(GamepadButton.Back);Send(GamepadButton.Back,1500);
    Check(canceled==2&&dropped==7&&clicked==0&&!scene.IsDragging&&scene.IsPopupOpen&&scene.Focused==modalSource,
        "modal B cancels drag once and restores modal source; held B leaves modal open");
    Send(GamepadButton.None);Send(GamepadButton.Back);Send(GamepadButton.Back,1500);
    Check(canceled==2&&dropped==7&&clicked==0&&!scene.IsDragging&&!scene.IsPopupOpen&&scene.Focused?.Id=="slot",
        "separate modal B closes once and restores underlying focus");
    Send(GamepadButton.None);

    // An on-drop callback replaces the page with a modal. The held A button may
    // neither invoke the newly mounted modal nor hit its background.
    Mount(Deck(x=>{dropped+=x;Mount(Overlay(Button("Continue",()=>clicked++,id:"new")));
        scene.ShowPopup(Button("Confirm",()=>modalClicked++,id:"modal"));scene.Arrange(220,160);}));
    Begin();Tap(GamepadButton.Right);Send(GamepadButton.Accept);Send(GamepadButton.Accept,2000);
    Check(dropped==14&&canceled==2&&modalClicked==0&&clicked==0&&!scene.IsDragging&&scene.IsPopupOpen,"drop remount cannot click its new modal");
    bool modalHadFocus=scene.Focused?.Id=="modal";
    Send(GamepadButton.None);Tap(GamepadButton.Accept);
    Check(scene.Focused?.Id=="modal"&&modalClicked==(modalHadFocus?1:0),"first independent A selects or activates only existing modal focus");
    if(!modalHadFocus)Tap(GamepadButton.Accept);
    Check(modalClicked==1&&clicked==0,"independent button reaches only the new dialog");
    Tap(GamepadButton.Back);

    Mount(Deck(accept:_=>{Mount(Button("Only new",()=>clicked++,id:"replacement"));return true;}));
    Begin();Tap(GamepadButton.Right);Send(GamepadButton.Accept);Send(GamepadButton.Accept,2000);
    Check(dropped==14&&canceled==3&&!scene.IsDragging&&clicked==0,"acceptance remount cancels once and no ghost activation");
    Check(scene.Focused?.Id!="item"&&scene.Focused?.Id!="slot","stale focus cannot survive remount");
    Send(GamepadButton.None);nav.Enabled=false;Send(GamepadButton.Accept,500);
    Check(clicked==0&&!scene.IsDragging,"deactivated device cannot interact with replacement");

    nav.Enabled=true;Send(GamepadButton.None);
    Mount(Deck(accept:_=>throw new FormatException("predicate failure")));
    Begin();Tap(GamepadButton.Right);
    try{Send(GamepadButton.Accept);Check(false,"predicate failure is surfaced");}
    catch(FormatException){Check(true,"predicate failure is surfaced");}
    Check(!scene.IsDragging&&canceled==4&&dropped==14&&scene.Focused?.Id=="item","throwing predicate cleans drag and restores source");
    Send(GamepadButton.Accept,5000);
    Check(clicked==0,"held A after failed predicate cannot replay input");
    Send(GamepadButton.None);Tap(GamepadButton.Accept);
    Check(clicked==1,"next independent A operates ordinary focused control");
});

string folder=Directory.CreateTempSubdirectory("FW-R16-Cross-").FullName;
try{
    string atlas=Path.Combine(folder,"atlas.png");
    using(var image=new SKBitmap(12,12))
    {
        image.Erase(SKColors.Magenta);
        for(int y=4;y<8;y++)for(int x=4;x<8;x++)image.SetPixel(x,y,SKColors.Lime);
        using var encoded=image.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(atlas,encoded.ToArray());
    }
    void Visual(GRContext? gpu,float dpi)
    {
        bool hardware=gpu!=null;
        using var renderer=new SkiaRenderer{AllowGpuParticles=true};
        var clock=new Clock();var s=new RenderScene(clock);var state=new State<double>(.85);
        var info=new SKImageInfo((int)Math.Ceiling(220*dpi),(int)Math.Ceiling(160*dpi),SKColorType.Rgba8888,SKAlphaType.Premul);
        using var surface=hardware?SKSurface.Create(gpu!,false,info):SKSurface.Create(info);
        FluentElement Page(bool field=true,bool mask=true)
        {
            var background=Panel("field").Size(160,100).Bg("#102030");
            if(field)background.Particles("#CCFFFFFF",spacing:24,speed:24);
            var group=Overlay("hud",background,
                Image(atlas,ImageFit.Stretch,id:"icon").Atlas(4,4,4,4).Size(22,18).Place(left:69,top:11),
                ProgressBar("life").Size(100,12).Place(left:30,top:44).Progress(state)
                    .ProgressColors("#00FF00","#404040").Trail("#FF0000",300,100))
                .Size(160,100).Place(left:20,top:20);
            if(mask)group.Mask(GroupMask.Diamond);
            return Overlay(group);
        }
        void Mount(FluentElement e){s.Mount(e);s.Arrange(220,160,renderer);}
        SKBitmap Draw()
        {
            var c=surface.Canvas;
            c.Clear(SKColors.Transparent);int count=c.SaveCount;
            c.Save();c.Scale(dpi);renderer.Draw(c,s);c.Restore();
            Check(c.SaveCount==count,"mask+HUD+particles balanced canvas");
            var b=new SKBitmap(info);if(!surface.ReadPixels(info,b.GetPixels(),b.RowBytes,0,0))throw new Exception("readback");
            return b;
        }
        SKColor At(SKBitmap b,float x,float y)=>b.GetPixel((int)(x*dpi),(int)(y*dpi));
        Mount(Page());using(var first=Draw())
        {
            Check(At(first,22,22).Alpha==0,"nested field cannot paint outside mask");
            Check(At(first,100,38)==SKColors.Lime,"atlas icon inside mask excludes hostile neighbors");
            Check(s.HasActiveAnimations==hardware,"only accepted hardware particles own clock at idle");
            Check(renderer.ParticleLayersDrawn==(hardware?1:0),"GPU field/raster fallback");
        }
        state.Value=.25;s.Arrange(220,160,renderer);using(var damage=Draw())
        {
            Check(At(damage,68,70)==SKColors.Lime&&At(damage,120,70)==SKColors.Red,"Trail current and delayed life under shared mask");
            Check(s.HasActiveAnimations,"damage trail requests frames");
        }
        // GPU fallback/battery policy must drop only the field clock, retaining a
        // finite damage trail until its deadline and never spend a ghost frame afterwards.
        renderer.AllowGpuParticles=false;clock.Tick(150);using(var still=Draw())
        {
            Check(renderer.ParticleLayersDrawn==0&&renderer.ParticleShadersCached==0,"particle resources released");
            Check(s.HasActiveAnimations&&At(still,100,70)==SKColors.Red,"trail survives field disable");
        }
        clock.Tick(300);using(var done=Draw())
        {
            Check(!s.HasActiveAnimations&&At(done,120,70)==SKColor.Parse("404040"),"no ghost clock after trail deadline");
            Check(At(done,22,22).Alpha==0&&At(done,100,38)==SKColors.Lime,"mask+atlas stable after GPU fallback");
        }
        renderer.AllowGpuParticles=true;state.Value=.9;s.Arrange(220,160,renderer);using(var healed=Draw()){}
        state.Value=.2;s.Arrange(220,160,renderer);using(var start=Draw()){}
        s.PaintMotionEnabled=false;using(var reduced=Draw())
        {
            Check(!s.HasActiveAnimations&&renderer.ParticleLayersDrawn==0,"reduce motion disables both field and trail");
            Check(At(reduced,120,70)==SKColor.Parse("404040")&&At(reduced,100,38)==SKColors.Lime,"reduced motion snaps life and preserves icon");
        }

        // Reentrant fallback navigation should mount only the destination, then
        // discard all clocks from a masked GPU/HUD scene even if the new page is static.
        s.PaintMotionEnabled=true;renderer.AllowGpuParticles=true;
        using var stage=new PresetStage(Mount,()=>{},()=>new(220,160,dpi)){SharedSourceScene=()=>s};
        stage.Show(()=>Page());
        using(var start=Draw()){}
        int factories=0;
        stage.TransitionShared(()=>{factories++;return Overlay(Panel("icon").Size(28).Bg("#0000FF").Place(left:160,top:20));},"icon",300);
        using(var settled=Draw())
        {
            Check(factories==1&&!stage.NeedsFrames&&stage.SharedPixelBytes==0,"compositing/procedural fallback immediately mounts one page");
            Check(!s.HasActiveAnimations&&renderer.ParticleLayersDrawn==0,"no previous HUD or particle clock after nav");
            Check(At(settled,100,38).Alpha==0&&At(settled,172,32)==SKColors.Blue,"new page alone visible");
        }
        // Whole mask outside both effect and trail: hidden content must not
        // request GPU selection or draw/animate its clipped HUD.
        Mount(Overlay(Overlay("covered",
            Panel("off-field").Size(10).Particles(),
            ProgressBar("off-life").Size(10,6).Progress(state).Trail("#FF0000",300,100))
            .Size(160,100).Place(left:20,top:20).Mask(GroupMask.Diamond)));
        state.Value=.05;s.Arrange(220,160,renderer);
        using(var hidden=Draw())
        {
            Check(!s.HasVisibleParticles(dpi)&&!s.HasActiveAnimations&&renderer.ParticleLayersDrawn==0,"fully masked content owns neither GPU request nor clock");
            Check(At(hidden,24,24).Alpha==0,"fully masked pixels remain transparent");
        }

        // A crop snapshot of an unrelated hero is not a host frame. A failed
        // navigation must not interrupt the customer's finite HUD damage trail.
        renderer.AllowGpuParticles=false;
        state.Value=.85;
        stage.Show(()=>Overlay(Panel("hero").Size(20).Place(left:5,top:5).Bg("#0000FF"),
            ProgressBar("finite").Size(100,12).Place(left:50,top:44).Progress(state)
                .ProgressColors("#00FF00","#404040").Trail("#FF0000",300,100)));
        using(var full=Draw()){}
        state.Value=.25;s.Arrange(220,160,renderer);using(var start=Draw()){}
        clock.Tick(150);using var before=Draw();
        Check(s.HasActiveAnimations&&At(before,95,50)==SKColors.Red,"live finite trail before failed capture");
        try{stage.TransitionShared(()=>throw new FormatException("destination failed"),"hero",200);Check(false,"factory failure propagated");}
        catch(FormatException){Check(true,"factory failure propagated");}
        Check(s.HasActiveAnimations&&!stage.NeedsFrames&&stage.SharedPixelBytes==0,"snapshot exception preserves independent trail demand");
        using(var after=Draw())Check(before.Bytes.AsSpan().SequenceEqual(after.Bytes),"same timestamp identical raster/GL after failed snapshot");
        clock.Tick(250);using(var finished=Draw())
            Check(!s.HasActiveAnimations&&At(finished,95,50)==SKColor.Parse("404040"),"finite trail ends on original deadline");
        Console.WriteLine($"cross visual {(hardware?"Mesa GPU":"raster")} DPI {dpi:0.##}");
    }
    foreach(var scale in new[]{1f,1.5f})Case("CPU visual "+scale,()=>Visual(null,scale));
    if(args.Contains("--gl"))GlProof.Run(g=>{foreach(var scale in new[]{1f,1.5f})Case("GPU visual "+scale,()=>Visual(g,scale));});
}
finally{Directory.Delete(folder,recursive:true);}
Console.WriteLine($"R16 cross: {checks-failed}/{checks}, {failed} failures.");return failed>0?1:0;
sealed class Clock:TimeProvider{long now;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>now;public void Tick(int ms)=>now+=ms;}
