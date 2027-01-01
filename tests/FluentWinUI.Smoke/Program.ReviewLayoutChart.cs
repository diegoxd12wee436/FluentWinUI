using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckReviewLayoutChart()
    {
        int failures = 0;
        void Check(string name, Action test)
        {
            try { test(); Console.WriteLine("Review layout/chart: PASS " + name); }
            catch(Exception error) { failures++; Console.WriteLine("Review layout/chart: FAIL " + name + ": " + error); }
        }
        Check("placed UpdateText fallback, geometry, image and input", ReviewPlacedUpdates);
        Check("bounded vertical Circle, clipping, scroll and siblings", ReviewVerticalCircle);
        Check("responsive anchored child validation", ReviewResponsivePlace);
        Check("singleton chart color/width, marks, themes, dpi and hot frames", ReviewSingletonChart);
        Require(failures == 0, $"Review layout/chart: {failures} group(s) failed");
    }

    private static void ReviewPlacedUpdates()
    {
        foreach(float dpi in new[]{1f,1.25f,2f})
        foreach(bool nested in new[]{false,true})
        {
            using var retained=new SkiaRenderer();
            using var full=new SkiaRenderer();
            using var a=SKSurface.Create(new SKImageInfo((int)(300*dpi),(int)(200*dpi)));
            using var b=SKSurface.Create(new SKImageInfo((int)(300*dpi),(int)(200*dpi)));
            a.Canvas.Scale(dpi);b.Canvas.Scale(dpi);
            int clicks=0;
            FluentElement Root(string text) => Overlay("overlay",nested ?
                Panel("box").Size(100,80).Place(right:10,bottom:10).Child(Text(text,id:"caption").OnClick(()=>clicks++)) :
                Text(text,id:"caption").Size(100,28).Place(left:20,top:15).OnClick(()=>clicks++)).Size(300,200);
            var scene=new RenderScene();scene.Mount(Root("Old"));scene.Arrange(300,200,retained);
            Require(retained.TryDrawUpdated(a.Canvas,scene,default,SKColors.Transparent,out _),"initial retained");
            var old=FindBox(scene,"caption").Bounds;
            var u=scene.UpdateText("caption","New",retained);
            Require(u.Changed && u.Damage is null,"Place must skip isolated subtree arrangement");
            scene.Arrange(300,200,retained);
            var next=FindBox(scene,"caption");
            Require(next.Node.Text=="New"&&next.Bounds==old,"placed geometry remains fixed");
            var expected=new RenderScene();expected.Mount(Root("New"));expected.Arrange(300,200,full);
            Require(retained.TryDrawUpdated(a.Canvas,scene,default,SKColors.Transparent,out _),"retained after fallback");
            b.Canvas.Clear(SKColors.Transparent);full.Draw(b.Canvas,expected);
            EqualPixels(a,b,$"placed text after fallback/{nested}/{dpi}");
            var (x,y)=Center(next);
            Require(scene.PressPointer(x,y),"placed label pointer capture");
            scene.ReleasePointer(x,y)?.Invoke();Require(clicks==1,"placed label pointer hit");
        }
        // Non-placed fixed panel remains eligible for the established optimization.
        var control=new RenderScene();
        control.Mount(Overlay(Panel("ordinary").Size(100,80).Child(Text("Old",id:"caption"))));
        control.Arrange(300,200);
        var update=control.UpdateText("caption","New");
        Require(update.Changed && update.Damage is not null && update.ArrangedBoxes>0,"ordinary fixed panel fast path regressed");
    }

    private static void ReviewVerticalCircle()
    {
        var scene = new RenderScene();
        foreach(var justify in new Justify?[]{null,Justify.Between,Justify.Center,Justify.Evenly})
        {
            var stage=VStack(Circle(80,"#FF0000","c")).Size(100,30);
            if(justify is { } mode) stage.Distribute(mode);
            scene.Mount(stage);scene.Arrange(100,30);
            var c=FindBox(scene,"c").Bounds;
            RequireNear(c.Width,30,"Circle in bounded vertical stack width");
            RequireNear(c.Height,30,"Circle in bounded vertical stack height");
        }
        scene.Mount(VStack(gap:5,Panel("head").Height(10),Circle(80,"#FF0000","c").Margin(2,3,2,4)).Size(100,40));
        scene.Arrange(100,40);
        var box=FindBox(scene,"c").Bounds;
        Require(box==new UiRect(2,18,18,18),$"Circle fits remaining space after preceding row/gap/margins: {box}");
        // Scroll content is intentionally unbounded on scroll axis.
        scene.Mount(VStack(Circle(80,"#FF0000","c")).Size(100,30).Scroll());
        scene.Arrange(100,30);RequireNear(FindBox(scene,"c").Bounds.Height,80,"Scroll keeps full circle extent");
        scene.Mount(VStack(VStack(Circle(80,"#FF0000","c"))).Scroll().Size(100,30));
        scene.Arrange(100,30);RequireNear(FindBox(scene,"c").Bounds.Height,80,"Unbounded nested auto height keeps intrinsic extent");
        foreach(var mode in new[]{ "horizontal","overlay","grid" })
        {
            var stage=Panel().Size(100,30);
            if(mode=="horizontal")stage.HStack();
            if(mode=="overlay")stage.Overlay();
            if(mode=="grid")stage.Grid("1*",rows:"1*");
            stage.Child(Circle(80,"#FF0000","c"));
            scene.Mount(stage);scene.Arrange(100,30);
            box=FindBox(scene,"c").Bounds;
            Require(box.Width==30&&box.Height==30,$"other bounded layout/{mode}: {box}");
        }
        // Reuse the same mounted tree across physical resizes. Compare incremental
        // Raster paint to a full replay at three DPI scales, including a tiny slot.
        foreach(float dpi in new[]{1f,1.25f,2f})
        {
            using var retained=new SkiaRenderer();
            using var replay=new SkiaRenderer();
            using var a=SKSurface.Create(new SKImageInfo((int)(100*dpi),(int)(90*dpi)));
            using var b=SKSurface.Create(new SKImageInfo((int)(100*dpi),(int)(90*dpi)));
            a.Canvas.Scale(dpi);b.Canvas.Scale(dpi);
            var resize=new RenderScene();
            resize.Mount(VStack(Circle(80,"#FF0000","circle").HAlign(Align.End)));
            foreach(var (w,h,side) in new[]{(100,90,80),(50,20,20),(2,1,1),(100,90,80)})
            {
                resize.Arrange(w,h,retained);
                var bounds=FindBox(resize,"circle").Bounds;
                Require(bounds==new UiRect(w-side,0,side,side),$"Circle resize geometry: {bounds}");
                Require(retained.TryDrawUpdated(a.Canvas,resize,default,SKColors.Transparent,out _),"Circle resize retained");
                b.Canvas.Clear(SKColors.Transparent);replay.Draw(b.Canvas,resize);
                EqualPixels(a,b,$"Circle resize retained/full/{dpi}/{w}/{h}");
            }
        }
        // In-place repeated hit test.
        int clicked=0;
        scene.Mount(VStack(Circle(80,"#FF0000","c").OnClick(()=>clicked++).HAlign(Align.End)).Size(100,30));
        scene.Arrange(100,30);box=FindBox(scene,"c").Bounds;
        Require(box==new UiRect(70,0,30,30),"fixed Circle keeps horizontal end anchor after shrink");
        var (x,y)=Center(FindBox(scene,"c"));
        Require(scene.PressPointer(x,y),"circle center hit");
        scene.ReleasePointer(x,y)?.Invoke();Require(clicked==1,"circle click");
        Require(!scene.PressPointer(70,0),"circle corner does not hit");
        scene.LeavePointer();scene.FinishAnimations();
        for(int i=0;i<32;i++)scene.Arrange(100,30);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<128;i++)scene.Arrange(100,30);
        Require(GC.GetAllocatedBytesForCurrentThread()-before==0,"circle warm layout allocation");
    }

    private static void ReviewResponsivePlace()
    {
        var scene=new RenderScene();
        bool denied=false;
        try { scene.Mount(Overlay(Panel("a").Size(20).Place(left:10,top:10)).When(w=>w<200,r=>r.VStack(3))); }
        catch(InvalidOperationException error) { denied=error.Message.Contains("Place",StringComparison.Ordinal)&&error.Message.Contains("Overlay",StringComparison.Ordinal); }
        Require(denied,"unconditionally placed child must reject non-overlay breakpoint at composition");
        // Width-conditional child is allowed when collapsed in its incompatible branch.
        scene.Mount(Overlay(Panel("a").Size(20).Place(left:10,top:10).VisibleWhen(w=>w>=200),
                Panel("b").Size(20).VisibleWhen(w=>w<200)).When(w=>w<200,r=>r.VStack(3)));
        scene.Arrange(300,100);Require(FindBox(scene,"a").Bounds.X==10,"overlay anchor");
        scene.Arrange(150,100);Require(FindBox(scene,"b").Bounds.Y==0,"non-overlay branch valid collapsed placement");
        scene.Arrange(300,100);Require(FindBox(scene,"a").Bounds.X==10,"resize back");
    }

    private static void ReviewSingletonChart()
    {
        foreach(float dpi in new[]{1f,1.25f,2f})
        foreach(var palette in new[]{FluentPalette.Light,FluentPalette.Dark,FluentPalette.CreateHighContrast(
            new(0,0,0),new(255,255,255),new(255,255,0),new(0,0,0),new(160,160,160))})
        {
            using var renderer=new SkiaRenderer();
            using var surf=SKSurface.Create(new SKImageInfo((int)(200*dpi),(int)(100*dpi)));
            surf.Canvas.Scale(dpi);
            var scene=new RenderScene{Palette=palette};
            int Pixels(FluentElement chart,SKColor color)
            {
                scene.Mount(chart.Size(200,100).GridLines(0).Axes(false));scene.Arrange(200,100,renderer);
                surf.Canvas.Clear(SKColors.Transparent);renderer.Draw(surf.Canvas,scene);
                using var image=surf.Snapshot();using var bmp=SKBitmap.FromImage(image);
                return bmp.Pixels.Count(p=>p.Red==color.Red&&p.Green==color.Green&&p.Blue==color.Blue&&p.Alpha>0);
            }
            int thin=Pixels(Chart(30).Line("#FF0000",2),SKColors.Red);
            int thick=Pixels(Chart(30).Line("#FF0000",8),SKColors.Red);
            Require(thin>0&&thick>thin,$"singleton uses Line color/width, thin={thin}, thick={thick}, dpi={dpi}");
            int points=Pixels(Chart(30).Line("#FF0000",8).Points("#0000FF",3),SKColors.Blue);
            int red=Pixels(Chart(30).Line("#FF0000",8).Points("#0000FF",3),SKColors.Red);
            Require(points>0&&red==0,"explicit Points wins without duplicate singleton marker");
            int mixed=Pixels(Chart(30).Bars().Line("#FF0000",8),SKColors.Red);
            Require(mixed>0,"singleton line marker retained with Bars");
            for(int i=0;i<32;i++)renderer.Draw(surf.Canvas,scene);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++)renderer.Draw(surf.Canvas,scene);
            Require(GC.GetAllocatedBytesForCurrentThread()-before==0,"singleton chart warm draw allocation");
        }
    }
}
