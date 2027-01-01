using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckCompactLayout()
    {
        CheckCompactStackDistribution();
        CheckCompactPlacement();
        CheckCompactCircle();
        CheckCompactGlassGeometryParity();
        Console.WriteLine("Compact layout 12B: distribution, bounded/unbounded growth, physical placement, circle bounds/hit and retained/full checks passed.");
    }

    private static void CheckCompactStackDistribution()
    {
        var scene = new RenderScene();
        foreach (bool vertical in new[] { false, true })
        foreach (var mode in Enum.GetValues<Justify>())
        {
            var stack = Panel("stack").Size(200, 200);
            if (vertical) stack.VStack(10); else stack.HStack(10);
            stack.Distribute(mode).Child(
                Panel("a").Size(20),
                Panel("collapsed").Size(50).Visibility(ElementVisibility.Collapsed),
                Panel("b").Size(30).Visibility(ElementVisibility.Hidden));
            scene.Mount(stack);
            scene.Arrange(200, 200);
            UiRect a = FindBox(scene,"a").Bounds, b = FindBox(scene,"b").Bounds;
            float first = vertical ? a.Y : a.X, second = vertical ? b.Y : b.X;
            var (expectedFirst, expectedSecond) = mode switch
            {
                Justify.Start => (0f,30f),
                Justify.Center => (70f,100f),
                Justify.End => (140f,170f),
                Justify.Between => (0f,170f),
                Justify.Around => (35f,135f),
                Justify.Evenly => (140f/3,30f+280f/3),
                _ => throw new Exception()
            };
            RequireNear(first,expectedFirst,$"{mode} first axis {vertical}");
            RequireNear(second,expectedSecond,$"{mode} second axis {vertical}");
        }

        scene.Mount(Panel("stack").HStack(10).Width(200).Distribute(Justify.Between).Child(
            Panel("label").Width(20).Height(20),
            Panel("grow").Height(20).MaxWidth(40).Grow(),
            Panel("tail").Width(30).Height(20)));
        scene.Arrange(300,100);
        RequireNear(FindBox(scene,"grow").Bounds.Width,40,"Grow fills before distribution up to max");
        RequireNear(FindBox(scene,"tail").Bounds.Right,200,"Remaining space after capped Grow is distributed");

        scene.Mount(Panel("stack").VStack(10).Size(100,200).Distribute(Justify.Between).Child(
            Panel("label").Height(20),Panel("grow").MaxHeight(40).Grow(),Panel("tail").Height(30)));
        scene.Arrange(300,300);
        RequireNear(FindBox(scene,"grow").Bounds.Height,40,"Vertical Grow before distribution");
        RequireNear(FindBox(scene,"tail").Bounds.Bottom,200,"Vertical residual goes between");

        scene.Mount(Panel("stack").VStack(10).Size(100,200).Scroll().Distribute(Justify.End).Child(
            Panel("a").Height(15),Panel("b").Height(25)));
        scene.Arrange(300,300);
        RequireNear(FindBox(scene,"a").Bounds.Y,0,"Unbounded scroll content is not distributed");
        RequireNear(FindBox(scene,"b").Bounds.Y,25,"Scroll gap remains minimum gap");

        scene.Mount(Panel("stack").HStack(8).Size(60,40).Distribute(Justify.Evenly).Child(
            Panel("a").Size(50),Panel("b").Size(50)));
        scene.Arrange(200,200);
        Require(FindBox(scene,"b").Bounds.Width >= 0,"Overflow cannot produce negative size");
        RequireNear(FindBox(scene,"a").Bounds.X,0,"Overflow has no extra leading space");
        RequireNear(FindBox(scene,"b").Bounds.X,58,"Overflow retains minimum gap");

        // Legacy equal width behavior remains untouched.
        scene.Mount(Panel("stack").HStack(10).Size(200,50).Child(Panel("a").Height(20),Panel("b").Height(20)));
        scene.Arrange(200,100);
        RequireNear(FindBox(scene,"a").Bounds.Width,95,"Legacy HStack shares widths");
        RequireNear(FindBox(scene,"b").Bounds.X,105,"Legacy HStack gap");

        foreach (var (mode, expected) in new[]{(Justify.Between,0f),(Justify.Around,90f),(Justify.Evenly,90f)})
        {
            scene.Mount(Panel("one").HStack(10).Width(200).Distribute(mode).Child(Panel("single").Size(20)));
            scene.Arrange(200,100);
            RequireNear(FindBox(scene,"single").Bounds.X,expected,"Single child distribution");
        }
        scene.Mount(Panel("empty").HStack(10).Distribute(Justify.Evenly));
        scene.Arrange(0,0);
        Require(scene.Boxes.Length == 1,"Empty stack has no division/exception");

        foreach (bool vertical in new[]{false,true})
        {
            var large = Panel("large").Size(960,960);
            if(vertical) large.VStack(1); else large.HStack(1);
            large.Distribute(Justify.Between);
            for(int i=0;i<96;i++) large.Child(Panel($"slot-{i}").Size(3));
            scene.Mount(large);
            for(int i=0;i<32;i++) scene.Arrange(960,960);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++) scene.Arrange(960,960);
            long bytes = GC.GetAllocatedBytesForCurrentThread()-before;
            Require(bytes==0,$"Large compact stack warm layout allocated {bytes} bytes on axis {vertical}");
            Console.WriteLine($"Compact stack 96 nodes / {(vertical?"vertical":"horizontal")}, 128 warm arrangements: {bytes} managed B.");
        }
    }

    private static void CheckCompactPlacement()
    {
        var scene = new RenderScene();
        scene.Mount(Panel("overlay").Overlay().Size(300,200).Padding(10).Child(
            Panel("left").Size(40,30).Place(left:20,top:30),
            Panel("right").Size(40,30).Place(right:20,bottom:30),
            Panel("stretch").Place(left:12,right:18,top:8,bottom:12)));
        scene.Arrange(300,200);
        Require(FindBox(scene,"left").Bounds == new UiRect(30,40,40,30),"Left/top is relative to padded area");
        Require(FindBox(scene,"right").Bounds == new UiRect(230,130,40,30),"Right/bottom anchor");
        Require(FindBox(scene,"stretch").Bounds == new UiRect(22,18,250,160),"Opposite edges stretch both axes");

        scene.Mount(Panel("overlay").Overlay().Size(300,200).Child(
            Panel("natural").VStack().Child(Panel("inside").Size(30,20)).Place(right:10,bottom:15),
            Panel("other").Size(30,20).Place(right:10).VAlign(Align.Center),
            Panel("rightStretch").Height(20).MaxWidth(30).HAlign(Align.Stretch).Place(right:10,top:0),
            Panel("bottomStretch").Width(30).MaxHeight(20).VAlign(Align.Stretch).Place(left:0,bottom:15)));
        scene.Arrange(300,200);
        Require(FindBox(scene,"natural").Bounds == new UiRect(260,165,30,20),"Single edge uses intrinsic nested size");
        Require(FindBox(scene,"other").Bounds == new UiRect(260,90,30,20),"Unspecified axis preserves explicit alignment");
        Require(FindBox(scene,"rightStretch").Bounds == new UiRect(260,0,30,20),"A capped stretch retains its only right edge");
        Require(FindBox(scene,"bottomStretch").Bounds == new UiRect(0,165,30,20),"A capped stretch retains its only bottom edge");

        scene.Mount(Panel("overlay").Overlay().Size(20,20).Child(
            Panel("tiny").Place(left:15,right:15,top:15,bottom:15)));
        scene.Arrange(20,20);
        Require(FindBox(scene,"tiny").Bounds.Width == 0 && FindBox(scene,"tiny").Bounds.Height == 0,
            "Opposite edges never produce negative size");

        ExpectInvalid(()=>Panel().Place());
        ExpectInvalid(()=>Panel().Place(left:double.NaN));
        ExpectInvalid(()=>Panel().Place(top:-1));
        ExpectInvalid(()=>Panel().Width(20).Place(left:2,right:2));
        ExpectInvalid(()=>scene.Mount(Panel("root").Overlay().Child(Panel().Place(left:2,right:2).Width(20))));
        ExpectInvalid(()=>Panel().Margin(2).Place(left:3));
        ExpectInvalid(()=>Panel().HAlign(Align.End).Place(left:3));
        ExpectInvalid(()=>Panel().Size(10).HAlign(Align.Stretch).Place(right:3));
        ExpectInvalid(()=>scene.Mount(Circle(20).Width(21)));
        ExpectInvalid(()=>scene.Mount(Circle(20).BorderRadius(3)));
        ExpectInvalid(()=>scene.Mount(Circle(20).Child(Panel())));
        ExpectInvalid(()=>scene.Mount(Circle(20).MinHeight(30)));
        ExpectInvalid(()=>scene.Mount(Circle(20).MinWidth(15).MaxHeight(10)));
        // These invalid static compositions now reject at Mount instead of
        // replacing the valid scene and failing later during Arrange.
        var previous = FindBox(scene,"tiny").Node;
        ExpectInvalid(()=>scene.Mount(Panel("root").HStack().Child(Panel("wrong").Place(left:2))));
        ExpectInvalid(()=>scene.Mount(Panel("root").Place(left:2)));
        scene.Arrange(20,20);
        Require(ReferenceEquals(FindBox(scene,"tiny").Node, previous), "Invalid Place retains the prior composition.");

        static void ExpectInvalid(Action action)
        {
            try { action(); }
            catch(ArgumentException) { return; }
            catch(InvalidOperationException) { return; }
            throw new Exception("Compact layout expected invalid input");
        }
    }

    private static void CheckCompactGlassGeometryParity()
    {
        // Actual five decoration geometry values from Gallery v5's GlassLab.
        // Keep styling and margins exact; only switch Place and the Circle primitive.
        static FluentElement Stage(bool compact)
        {
            var first = compact
                ? Circle(190,"#A98DFF","left").Place(left:42,top:31)
                : Panel("left").Size(190).BorderRadius(100).Bg("#A98DFF").HAlign(Align.Start).VAlign(Align.Start).Margin(42,31,0,0);
            var second = compact
                ? Circle(170,"#62E2C9","right").Place(right:42,bottom:25)
                : Panel("right").Size(170).BorderRadius(100).Bg("#62E2C9").HAlign(Align.End).VAlign(Align.End).Margin(0,0,42,25);
            var square = Panel("square").Size(108).BorderRadius(25).Gradient("#F7BA88","#F08DAE",45);
            if(compact) square.Place(right:140,top:20);
            else square.HAlign(Align.End).VAlign(Align.Start).Margin(0,20,140,0);
            var innerA=compact ? Circle(150,"#B68BFF","innerA") :
                Panel("innerA").Size(150).BorderRadius(75).Bg("#B68BFF");
            var innerB=compact ? Circle(124,"#82E6CC","innerB") :
                Panel("innerB").Size(124).BorderRadius(62).Bg("#82E6CC");
            return Panel("stage").Height(355).Overlay().BorderRadius(22)
                .Gradient(35,("#22224E",0),("#126066",.55),("#5A3266",1)).Child(
                first.Glow("#706FEE",65),second.Glow("#56D4BE",60),square.Rotate(14),
                innerA.Glow("#9C68DE",40).Center().Translate(-145,-48),
                innerB.Glow("#53DABE",38).Center().Translate(144,65),
                Panel("glass-card").Size(320,246).VStack(9).Padding(18).BorderRadius(23)
                    .Glass(20,"#80506078").Border("#A8DADBF5").Center());
        }

        int comparisons=0;
        foreach (float width in new[]{420f,720f})
        foreach (float scale in new[]{1f,1.25f,2f})
        {
            using var oldRenderer=new SkiaRenderer(); using var newRenderer=new SkiaRenderer();
            var legacy=new RenderScene(); var compact=new RenderScene();
            legacy.Mount(Stage(false)); compact.Mount(Stage(true));
            legacy.Arrange(width,355,oldRenderer); compact.Arrange(width,355,newRenderer);
            foreach (string id in new[]{"left","right","square","innerA","innerB","glass-card"})
                Require(FindBox(legacy,id).Bounds==FindBox(compact,id).Bounds,"Gallery decoration layout parity " + id);
            using var a=SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(355*scale)));
            using var b=SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(355*scale)));
            a.Canvas.Scale(scale); b.Canvas.Scale(scale); a.Canvas.Clear(SKColors.White); b.Canvas.Clear(SKColors.White);
            oldRenderer.Draw(a.Canvas,legacy); newRenderer.Draw(b.Canvas,compact);
            using var ap=a.PeekPixels(); using var bp=b.PeekPixels();
            Require(ap.GetPixelSpan().SequenceEqual(bp.GetPixelSpan()),$"Gallery decoration exact paint parity {width}/{scale}");
            comparisons++;
        }
        Console.WriteLine($"Gallery Glass geometry: {comparisons} exact legacy/compact raster comparisons.");
    }

    private static void CheckCompactCircle()
    {
        using var full = new SkiaRenderer();
        using var partial = new SkiaRenderer();
        var scene = new RenderScene();
        int clicks = 0;
        foreach (bool projected in new[] {false,true})
        {
            var circle = Circle(100,"#BB2255","circle").OnClick(()=>clicks++).Place(right:10,bottom:10);
            if (projected) circle.Rotate(x:10,y:20).Perspective(650);
            scene.Mount(Panel("root").Overlay().Size(180,160).Child(circle));
            scene.Arrange(180,160,full);
            var box = FindBox(scene,"circle");
            Require(box.Bounds == new UiRect(70,50,100,100),"Circle anchor fixed");
            Require(box.Node.TryProject(box.Bounds.X+1,box.Bounds.Y+1,out float x,out float y),"Project corner");
            Require(!scene.PressPointer(x,y),"Circular transparent corner not clickable");
            var (cx,cy)=Center(box);
            Require(box.Node.TryProject(cx,cy,out x,out y),"Project center");
            Require(scene.PressPointer(x,y),"Circle center is clickable");
            int before=clicks; scene.ReleasePointer(x,y)?.Invoke();
            Require(clicks==before+1,"Circle activates once");
            scene.LeavePointer();
            scene.FinishAnimations();

            foreach (float scale in new[]{1f,1.25f,2f})
            {
                using var actual=SKSurface.Create(new SKImageInfo((int)(180*scale),(int)(160*scale)));
                using var expected=SKSurface.Create(new SKImageInfo((int)(180*scale),(int)(160*scale)));
                actual.Canvas.Scale(scale); expected.Canvas.Scale(scale);
                foreach(bool focus in new[]{false,true})
                {
                    if(focus) scene.FocusNode(box.Node);
                    Require(partial.TryDrawUpdated(actual.Canvas,scene,default,SKColors.White,out _,null,false),
                        "Circle retained eligible");
                    expected.Canvas.Clear(SKColors.White);
                    full.Draw(expected.Canvas,scene);
                    using var a=actual.PeekPixels(); using var b=expected.PeekPixels();
                    Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),"Circle retained equals full at DPI");
                }
                scene.LeavePointer(); scene.FinishAnimations();
            }
        }
        foreach (bool vertical in new[] {false,true})
        {
            var root=Panel("root").Size(60,40);
            if(vertical) root.Overlay();
            else root.HStack();
            scene.Mount(root.Child(Circle(100,ThemeColor.Focus,id:"small")));
            scene.Arrange(60,40,full);
            var bounds=FindBox(scene,"small").Bounds;
            Require(bounds.Width==40 && bounds.Height==40,"Circle shrinks both axes within bounded allocation");
        }

        scene.Mount(Panel("root").Overlay().Size(180,160).Child(Circle(100,"#BB2255","measure").Place(left:10,top:20)));
        scene.Arrange(180,160,full);
        for(int i=0;i<32;i++) scene.Arrange(180,160,full);
        long beforeAlloc=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<128;i++) scene.Arrange(180,160,full);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-beforeAlloc;
        Console.WriteLine($"Compact Circle + Place 128 hot arrangements: {bytes} managed B.");
    }
}
