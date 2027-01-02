using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Presets;
using FluentWinUI.Skia;
using PresetGallery;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

internal static class Program
{
    static int checks;
    static void Ok(bool b,string what){ if(!b)throw new InvalidOperationException(what);checks++; }
    static void Throws<T>(Action a) where T:Exception {try{a();throw new ApplicationException("Expected "+typeof(T).Name);}catch(T){checks++;}}
    static int Main(string[] args)
    {
        try {Run(args.Length>0?Path.GetFullPath(args[0]):"");Console.WriteLine($"PASS: {checks} assertions.");return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static SKImage Capture(RenderScene scene,SkiaRenderer renderer,PresetViewport vp)
    {
        using var surf=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(vp.Width*vp.Scale),(int)Math.Ceiling(vp.Height*vp.Scale),SKColorType.Rgba8888,SKAlphaType.Premul));
        surf.Canvas.Clear(SKColors.Transparent);surf.Canvas.Scale(vp.Scale);scene.Arrange(vp.Width,vp.Height,renderer);
        renderer.Draw(surf.Canvas,scene);return surf.Snapshot();
    }
    static string Hash(SKImage im){using var d=im.Encode(SKEncodedImageFormat.Png,85);return Convert.ToHexString(SHA256.HashData(d.AsSpan()));}
    static void Write(SKImage im,string file){using var d=im.Encode(SKEncodedImageFormat.Png,90);using var f=File.Create(file);d.SaveTo(f);}
    static void Run(string output)
    {
        if(output!="")Directory.CreateDirectory(output);
        var vp=new PresetViewport(640,420);var scene=new RenderScene{Palette=FluentPalette.Dark};using var renderer=new SkiaRenderer();
        int mounts=0,invalidations=0,starts=0,stops=0,callbacks=0;
        void Mount(FluentElement root){scene.Mount(root);scene.Arrange(vp.Width,vp.Height,renderer);mounts++;}
        using var stage=new PresetStage(Mount,()=>invalidations++,()=>vp,()=>scene.Palette);
        stage.FrameDemand+=on=>{if(on)starts++;else stops++;};
        RenderNode? Find(string id){foreach(var b in scene.Boxes)if(b.Node.Id==id&&!b.IsHidden)return b.Node;return null;}
        void Arrange()=>scene.Arrange(vp.Width,vp.Height,renderer);
        stage.FocusRequested+=id=>{Arrange();var node=Find(id);if(node!=null)scene.FocusNode(node);};
        void Click(string id)
        {
            Arrange();var node=Find(id);Ok(node!=null,"visible native node "+id);
            Ok(scene.TryGetButtonBox(node!,out var box),"enabled native hit box "+id);
            var b=box.Bounds;float x=b.X+b.Width/2,y=b.Y+b.Height/2;
            scene.MovePointer(x,y);Ok(scene.PressPointer(x,y),"pointer press "+id);
            var act=scene.ReleasePointer(x,y);Ok(act!=null,"pointer release "+id);act!();Arrange();
        }
        var gallery=new AtlasGallery(stage);gallery.Start();
        Ok(Find("atlas-go")!=null,"gallery made a real button");Click("atlas-go");
        Ok(stage.IsTransitioning,"UI click entered stage");Ok(!scene.MoveFocus(false),"no hidden target during page move");stage.Advance(TimeSpan.FromMilliseconds(500));
        Ok(Find("atlas-go")!=null&&!stage.NeedsFrames,"live destination and idle clock");
        scene.LeavePointer();scene.ClearFocus();
        var mid=new HashSet<string>();
        using var sheet=SKSurface.Create(new SKImageInfo(1020,1572));sheet.Canvas.Clear(new SKColor(20,30,39));
        using var face=SKTypeface.FromFamilyName("DejaVu Sans");using var font=new SKFont(face,16);using var pen=new SKPaint{Color=SKColors.White,IsAntialias=true};
        void Caption(SKCanvas c,string text,float x,float y,float size=16){font.Size=size;c.DrawText(text,x,y,SKTextAlign.Left,font,pen);}
        Caption(sheet.Canvas,"ATLAS   /   Diez transiciones de página",18,31,21);
        Caption(sheet.Canvas,"Mismo par de páginas Fluent. Tres instantes por fila: 25%, 50% y 75%.",18,56);
        int row=0;
        foreach(PageMotion motion in Enum.GetValues<PageMotion>())
        {
            stage.Show(gallery.Home);using var home=Capture(scene,renderer,vp);string initial=Hash(home);
            stage.Transition(gallery.Coast,motion,400,label:"COSTA");
            Ok(stage.IsTransitioning,"active "+motion);using(var first=Capture(scene,renderer,vp)){if(Hash(first)!=initial&&output!=""){Write(first,Path.Combine(output,"mismatch-first.png"));Write(home,Path.Combine(output,"mismatch-original.png"));} Ok(Hash(first)==initial,"first frame "+motion);}
            if(output!=""&&row==0)Write(home,Path.Combine(output,"atlas-bosque.png"));
            Caption(sheet.Canvas,motion.ToString(),12,150+row*149);
            for(int n=1;n<=3;n++){stage.Advance(TimeSpan.FromMilliseconds(100));using var frame=Capture(scene,renderer,vp);
                if(n==2)Ok(mid.Add(Hash(frame)),"unique output "+motion);
                sheet.Canvas.DrawImage(frame,new SKRect(183+(n-1)*278,68+row*149,410+(n-1)*278,216+row*149),new SKSamplingOptions(SKFilterMode.Linear));}
            stage.Advance(TimeSpan.FromMilliseconds(100));using var done=Capture(scene,renderer,vp);string final=Hash(done);
            stage.Show(gallery.Coast);using var expected=Capture(scene,renderer,vp);Ok(final==Hash(expected)&&final!=initial,"final live pixels "+motion);
            Ok(!stage.NeedsFrames,"no idle clock "+motion);row++;
        }
        if(output!=""){using var image=sheet.Snapshot();Write(image,Path.Combine(output,"atlas-transiciones.png"));}
        Console.WriteLine($"navigation: {row} effects, {mid.Count} distinct midpoints; both endpoints, focus isolation, idle stop and pointer entry verified.");
        stage.Show(gallery.Home);stage.Transition(gallery.Coast,PageMotion.PanelSlide);stage.Advance(TimeSpan.FromMilliseconds(35));
        stage.Transition(gallery.Home,PageMotion.SoftWipe);stage.Advance(TimeSpan.FromSeconds(1));Ok(!stage.NeedsFrames,"latest wins");
        stage.Transition(gallery.Coast,PageMotion.LiquidType);vp=new(512,320,1.5f);stage.Advance(TimeSpan.FromMilliseconds(1));Ok(!stage.NeedsFrames,"resize/DPI restores layout");
        stage.Transition(gallery.Home,PageMotion.TornPaper);stage.ReducedMotion=true;Ok(!stage.IsTransitioning,"reduce during playback");stage.Transition(gallery.Coast,PageMotion.BlockWipe);Ok(!stage.IsTransitioning,"reduce at start");stage.ReducedMotion=false;
        stage.Show(()=>VStack(TextBox("native","Editor")));stage.Transition(gallery.Home,PageMotion.GradientMelt);Ok(stage.LastFallback=="native-editor-or-surface" && !stage.NeedsFrames,"native edit fallback");
        vp=new(10000,10000,2);stage.Transition(gallery.Coast,PageMotion.LabelCurtain);Ok(stage.LastFallback=="viewport-budget" && !stage.NeedsFrames,"memory budget fallback");
        vp=new(620,440);stage.Show(gallery.Home);Throws<ArgumentOutOfRangeException>(()=>stage.Transition(gallery.Coast,PageMotion.SoftWipe,-1));Throws<ArgumentOutOfRangeException>(()=>stage.Advance(TimeSpan.FromMilliseconds(-1)));
        using var menusSheet=SKSurface.Create(new SKImageInfo(1160,1310));menusSheet.Canvas.Clear(new SKColor(23,36,45));
        Caption(menusSheet.Canvas,"ATLAS   /   Veinte patrones de menú",16,34,22);
        int patternIndex=0;var menuHashes=new HashSet<string>();
        foreach(var kind in Enum.GetValues<MenuMotion>())
        {
            string id="qa-"+kind;
            using var sim=new MenuOwner(stage,id,kind);var m=sim.Menu;
            int notified=0;m.OnSelect((i,s)=>{notified++;callbacks++;});
            stage.Show(m.Build);
            if(!m.IsOpen) {Click(id+"-toggle");stage.Advance(TimeSpan.FromMilliseconds(300));}
            Arrange();
            var opt=Find(id+"-option-0");Ok(opt!=null && opt.AutomationName!=null,"accessible option "+kind);
            if(kind==MenuMotion.CommandPalette)
            {
                var box=Find(id+"-query")?.TextBox;Ok(box!=null,"native editor");box!.Text="bas";Arrange();
                Ok(Find(id+"-option-0")==null&&Find(id+"-option-1")!=null,"filter only matching entries");box.Text="";Arrange();
            }
            if(kind==MenuMotion.DrillDownMenu){Click(id+"-option-0");Ok(notified==0,"branch not action");Arrange();
                Ok(Find(id+"-option-1")!=null,"drill parent->child");m.Back();Arrange();Ok(Find(id+"-option-0")!=null,"drill back");}
            if(kind==MenuMotion.ChipScroller){Ok(Find(id+"-option-3")==null,"chip offscreen not hit");Click(id+"-next");Ok(Find(id+"-option-3")!=null&&Find(id+"-option-0")==null,"chip viewport moved");Click(id+"-prev");}
            if(kind==MenuMotion.HideOnScrollBar){m.ScrollTo(24);stage.Advance(TimeSpan.FromMilliseconds(300));Arrange();Ok(Find(id+"-option-0")==null,"scroll down hides");m.ScrollTo(0);stage.Advance(TimeSpan.FromMilliseconds(300));Arrange();Ok(Find(id+"-option-0")!=null,"scroll up shows");}
            if(kind==MenuMotion.SwipeTabs)
            {
                scene.TryGetButtonBox(Find(id+"-option-0")!,out var sb);var b=sb.Bounds;float y=b.Y+b.Height/2,x=b.X+b.Width*.7f;
                scene.PressPointer(x,y);scene.MovePointer(x-60,y);scene.ReleasePointer(x-60,y)?.Invoke();Arrange();
                Ok(notified==1&&m.SelectedIndex==1,"physical swipe: one callback, no click-through");Click(id+"-prev");
            }
            if(kind==MenuMotion.DockMagnify)
            {
                var dock=Find(id+"-option-1");Ok(dock!=null&&scene.TryGetButtonBox(dock,out _),"hover optic");
                scene.TryGetButtonBox(dock!,out var db);scene.MovePointer(db.Bounds.X+db.Bounds.Width/2,db.Bounds.Y+10);
            }
            if(kind!=MenuMotion.DrillDownMenu && kind!=MenuMotion.SwipeTabs)
            {int n=notified;Click(id+"-option-1");Ok(notified==n+1,"one user callback "+kind);}
            else if(kind==MenuMotion.DrillDownMenu){Click(id+"-option-3");Ok(notified==1,"drill leaf callback");}
            if(!m.IsOpen)m.Open();stage.Advance(TimeSpan.FromMilliseconds(140));Arrange();
            using var frame=Capture(scene,renderer,vp);menuHashes.Add(Hash(frame));
            int col=patternIndex%4,r=patternIndex/4;float ox=col*290,oy=52+r*250;Caption(menusSheet.Canvas,kind.ToString(),ox+6,oy+17,14);
            // Capture top 260 DIPs of the real equivalent control, preserving the aspect ratio.
            menusSheet.Canvas.DrawImage(frame,new SKRect(0,0,vp.Width,vp.Height),new SKRect(ox+5,oy+23,ox+285,oy+23+280*vp.Height/vp.Width),new SKSamplingOptions(SKFilterMode.Linear));
            stage.Advance(TimeSpan.FromMilliseconds(300));Ok(!m.IsAnimating,"menu clock stops "+kind);patternIndex++;
        }
        if(output!=""){using var image=menusSheet.Snapshot();Write(image,Path.Combine(output,"atlas-menus.png"));}
        Console.WriteLine($"menus: {patternIndex} public patterns, {menuHashes.Count} distinct screenshots; {callbacks} observed selection callbacks; checked actual mounted controls.");
        var m2=stage.Menu("key-test",MenuMotion.BubbleTabBar,"One","Two","Three");stage.Show(m2.Build);
        Ok(scene.FocusNode(Find("key-test-option-0")!),"focus first");Ok(scene.HandleKey(FluentKey.Right),"arrow handler");Ok(scene.Focused?.Id=="key-test-option-1","Arrow focus forwarded");
        scene.ActivateFocused(FluentKey.Enter);Ok(m2.SelectedIndex==1,"Enter selected correct item");
        var rnd=new Random(41027);int rounds=0;
        for(int i=0;i<160;i++)
        {
            var kind=(PageMotion)rnd.Next(10);stage.Transition(gallery.Home,kind,rnd.Next(0,950));
            stage.Advance(TimeSpan.FromMilliseconds(rnd.Next(0,600)));if(rnd.Next(7)==0){vp=new(rnd.Next(180,650),rnd.Next(160,475),rnd.Next(1,4)*.5f);stage.ViewChanged();}
            if(rnd.Next(11)==0){stage.ReducedMotion=true;stage.ReducedMotion=false;}
            using var image=Capture(scene,renderer,vp);Ok(image.Width>0,"fuzz rendered");rounds++;
        }
        stage.Advance(TimeSpan.FromSeconds(2));Ok(!stage.NeedsFrames && starts==stops,"balanced frame demand after interruptions");
        Console.WriteLine($"seeded lifecycle: {rounds} interruptions, viewport/reduced-motion changes; starts={starts} stops={stops} mounts={mounts} redraws={invalidations}.");
        MenuLanding();
        LifecycleCallbacks();
        TransparentPages();
        RecoverFailedSettlement();
        Bench(scene,renderer,vp,gallery,stage);
        if(output!="")MovieFrames(scene,renderer,gallery,stage,output);
        stage.Dispose();Throws<ObjectDisposedException>(()=>stage.Show(gallery.Home));scene.Unmount();
    }
    sealed class MenuOwner:IDisposable
    {
        readonly PresetStage s;public readonly PresetMenu Menu;
        public MenuOwner(PresetStage s,string id,MenuMotion p)
        {this.s=s;Menu=p==MenuMotion.DrillDownMenu?s.MenuItems(id,p,new PresetItem("Sierra",new PresetItem("Cerro"),new PresetItem("Río")),new PresetItem("Mapa")):s.Menu(id,p,"Selva","Basalto","Gruta","Lago");}
        public void Dispose()=>s.Remove(Menu);
    }
    static void MenuLanding()
    {
        using var renderer=new SkiaRenderer();var scene=new RenderScene();
        using var stage=new PresetStage(scene.Mount,()=>{},()=>new(640,480));
        void Arrange()=>scene.Arrange(640,480,renderer);
        RenderNode Find(string key)=>scene.Boxes.ToArray().Single(b=>b.Node.Id==key).Node;
        string? requested=null;
        stage.FocusRequested+=id=>{requested=id;Arrange();scene.FocusNode(Find(id));};
        foreach(var kind in new[]{MenuMotion.FlipMenu3D,MenuMotion.CascadeDropdown,MenuMotion.RadialMenu,MenuMotion.BottomSheetMenu,MenuMotion.KebabPop,MenuMotion.SidebarCollapse,MenuMotion.BreadcrumbExpand})
        {
            var m=stage.Menu("landing",kind,"One","Two");int calls=0;
            m.OnSelect((i,s)=>calls++);
            stage.Show(m.Build);Arrange();
            Ok(scene.FocusNode(Find("landing-toggle")),"toggle focus "+kind);
            requested=null;scene.HandleKey(FluentKey.Down);Arrange();
            Ok(m.IsOpen && m.IsAnimating && requested==null,"opening defers keyboard focus "+kind);
            var option=Find("landing-option-0");
            var box=scene.Boxes.ToArray().Single(b=>b.Node==option);
            var bounds=box.Bounds;float x=bounds.X+bounds.Width/2,y=bounds.Y+bounds.Height/2;
            var press=scene.PressPointer(x,y);var action=scene.ReleasePointer(x,y);
            action?.Invoke();
            Ok(!box.IsEnabled && !scene.FocusNode(option) && action==null && calls==0,"moving option neither pointer nor keyboard activate "+kind);
            Ok(!m.Choose(0) && calls==0,"direct Choose rejects invisible/unlanded option "+kind);
            stage.Advance(TimeSpan.FromMilliseconds(300));Arrange();
            Ok(requested=="landing-option-0" && scene.Focused?.Id=="landing-option-0","keyboard focus lands with menu "+kind);
            Ok(scene.TryGetButtonBox(option,out _) && m.Choose(0) && calls==1,"landed option interactive exactly once "+kind);
            stage.Remove(m);
        }
        var closing=stage.Menu("landing",MenuMotion.FlipMenu3D,"A","B");stage.Show(closing.Build);Arrange();
        scene.FocusNode(Find("landing-toggle"));scene.HandleKey(FluentKey.Down);closing.Close();requested=null;
        stage.Advance(TimeSpan.FromMilliseconds(300));Ok(requested==null,"no deferred focus after close");
        stage.Remove(closing);
        var removable=stage.Menu("landing",MenuMotion.FlipMenu3D,"A","B");stage.Show(removable.Build);Arrange();
        scene.FocusNode(Find("landing-toggle"));scene.HandleKey(FluentKey.Down);
        stage.FocusRequested+=id=>{if(id=="landing-option-0")stage.Remove(removable);};
        stage.Advance(TimeSpan.FromMilliseconds(300));Ok(!stage.Owns(removable)&&!stage.NeedsFrames,"remove from deferred focus callback");
        scene.Unmount();
    }
    static void LifecycleCallbacks()
    {
        int produced=0,mounted=0;using var reentrant=new PresetStage(_=>mounted++,()=>{},()=>new(80,40));
        FluentElement A(){produced++;return Text("A");}
        reentrant.Show(A);reentrant.Transition(()=>Text("B"),PageMotion.CurvedWipe);
        Ok(produced==1 && mounted==2,"snapshot never reruns the authored outgoing page factory");
        reentrant.Settled+=reentrant.Dispose;int late=0;
        reentrant.Transition(()=>{late++;return Text("C");},PageMotion.SoftWipe);
        Ok(late==0 && mounted==3 && !reentrant.NeedsFrames,"dispose from Settled wins over interrupted navigation");
        using var latest=new PresetStage(_=>{},()=>{},()=>new(80,40));
        latest.Show(A);latest.Transition(()=>Text("B"),PageMotion.BlockWipe);bool once=false;
        latest.Settled+=()=>{if(once)return;once=true;latest.Show(()=>Text("D"));};
        latest.Transition(()=>{late++;return Text("C");},PageMotion.SoftWipe);
        Ok(once && !latest.NeedsFrames && late==0,"nested latest request wins without resurrecting a transition");
    }
    static void RecoverFailedSettlement()
    {
        using var renderer=new SkiaRenderer();var scene=new RenderScene();var vp=new PresetViewport(64,48);
        bool fail=false;int attempts=0,starts=0,stops=0,settled=0,factories=0;
        using var stage=new PresetStage(root=>
        {
            if(fail) {attempts++;throw new InvalidOperationException("transient mount");}
            scene.Mount(root);scene.Arrange(vp.Width,vp.Height,renderer);
        },()=>{},()=>vp);
        stage.FrameDemand+=on=>{if(on)starts++;else stops++;};
        stage.Settled+=()=>settled++;
        stage.Show(()=>Panel("a").Bg("#FF0000"));int before=settled;
        stage.Transition(()=>{factories++;return Panel("b").Bg("#0000FF");},PageMotion.PanelSlide,200);
        fail=true;Throws<InvalidOperationException>(()=>stage.Advance(TimeSpan.FromMilliseconds(200)));
        Ok(stage.IsTransitioning && stage.NeedsFrames && settled==before && starts==1 && stops==0,
            "failed live mount remains retryable, without false settlement");
        using(var image=Capture(scene,renderer,vp)) using(var pixels=SKBitmap.FromImage(image))
            Ok(pixels.GetPixel(20,20)==SKColors.Blue,"failed mount retains terminal snapshot instead of a blank scene");
        fail=false;stage.Advance(TimeSpan.Zero);
        Ok(!stage.IsTransitioning && !stage.NeedsFrames && attempts==1 && factories==1 &&
            settled==before+1 && starts==stops,"next tick retries live mount once and releases demand");
        Ok(scene.Boxes[0].Node.Id=="b","retry mounts real destination");
        // Test immediate settlement as well, including a reduced-motion interruption.
        stage.Transition(()=>Panel("c").Bg("#00FF00"),PageMotion.CurvedWipe);
        fail=true;Throws<InvalidOperationException>(()=>stage.ReducedMotion=true);
        Ok(stage.IsTransitioning && stage.NeedsFrames,"reduced-motion settlement failure remains recoverable");
        fail=false;stage.Advance(TimeSpan.Zero);
        Ok(scene.Boxes[0].Node.Id=="c" && !stage.NeedsFrames && starts==stops,"reduced transition retries destination");
        scene.Unmount();
    }
    static void TransparentPages()
    {
        using var s1=SKSurface.Create(new SKImageInfo(48,48));s1.Canvas.Clear(SKColors.Red);using var before=s1.Snapshot();
        using var s2=SKSurface.Create(new SKImageInfo(48,48));s2.Canvas.Clear(SKColors.Transparent);using var after=s2.Snapshot();
        using var target=SKSurface.Create(new SKImageInfo(48,48));target.Canvas.Clear(SKColors.Blue);using var painter=new PagePainter();
        int count=target.Canvas.SaveCount;painter.Draw(target.Canvas,before,after,48,48,PageMotion.CurvedWipe,.5f);
        using var shot=target.Snapshot();using var pixels=SKBitmap.FromImage(shot);
        Ok(pixels.GetPixel(2,20)==SKColors.Blue,"transparent new page shows host backdrop rather than stale outgoing page");
        Ok(pixels.GetPixel(46,20)==SKColors.Red&&target.Canvas.SaveCount==count,"outside mask preserved and canvas state balanced");
    }
    static void MovieFrames(RenderScene scene,SkiaRenderer r,AtlasGallery g,PresetStage stage,string output)
    {
        var folder=Path.Combine(output,"movie-frames");Directory.CreateDirectory(folder);int i=0;
        var vp=new PresetViewport(640,420);stage.Show(g.Home);using var a=Capture(scene,r,vp);stage.Show(g.Coast);using var b=Capture(scene,r,vp);
        using var painter=new PagePainter();using var face=SKTypeface.FromFamilyName("DejaVu Sans");using var font=new SKFont(face,20);
        using var label=new SKPaint{Color=SKColors.White,IsAntialias=true};using var surf=SKSurface.Create(new SKImageInfo(640,466));
        foreach(var kind in Enum.GetValues<PageMotion>())for(int n=0;n<24;n++)
        {
            surf.Canvas.Clear(new SKColor(21,32,39));surf.Canvas.DrawText(kind.ToString(),16,30,SKTextAlign.Left,font,label);
            int save=surf.Canvas.Save();surf.Canvas.Translate(0,46);painter.Draw(surf.Canvas,a,b,640,420,kind,Math.Clamp((n-3)/16f,0,1),"COSTA");surf.Canvas.RestoreToCount(save);
            using var frame=surf.Snapshot();Write(frame,Path.Combine(folder,$"{i++:D3}.png"));
        }
    }
    static void Bench(RenderScene scene,SkiaRenderer renderer,PresetViewport vp,AtlasGallery gallery,PresetStage stage)
    {
        vp=new(640,420);stage.Show(gallery.Home);using var a=Capture(scene,renderer,vp);stage.Show(gallery.Coast);using var b=Capture(scene,renderer,vp);
        using var surface=SKSurface.Create(new SKImageInfo(640,420));using var painter=new PagePainter();
        var timings=new List<double>();var sw=new Stopwatch();
        foreach(var kind in Enum.GetValues<PageMotion>())
        {
            for(int i=0;i<8;i++)painter.Draw(surface.Canvas,a,b,640,420,kind,.3f);
            long allocation=GC.GetAllocatedBytesForCurrentThread();sw.Restart();
            for(int i=0;i<32;i++)painter.Draw(surface.Canvas,a,b,640,420,kind,(i+.5f)/32);surface.Canvas.Flush();sw.Stop();
            double mean=sw.Elapsed.TotalMilliseconds/32;long per=(GC.GetAllocatedBytesForCurrentThread()-allocation)/32;
            Console.WriteLine($"Raster compositor {kind}: {mean:F3} ms/frame, managed {per} B/frame (warm 640x420, n=32, excludes capture).");timings.Add(mean);
        }
    }
}
