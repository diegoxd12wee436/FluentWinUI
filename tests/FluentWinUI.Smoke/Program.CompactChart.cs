using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.ChartFactory;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckCompactChart()
    {
        ChartPixelParity();
        ChartSnapshotAndInput();
        ChartAdversarial();
        ChartVisualDataSemantics();
        ChartLabelsVisible();
        ChartHotFrames();
        ChartEvidence();
    }

    private static readonly double[] DemoChartValues = [.30,.50,.43,.70,.62,.84,.91];

    private static FluentElement CompactDemoChart() =>
        Chart("graph", DemoChartValues).Height(138).Domain(0,1)
            .PlotInsets(12,6,24,6).Axes(false).GridLines(4,"#2A3448",6)
            .Bars(16,"#62DABA","#235C62",angle:90,radius:5)
            .Line("#B1F6DE",2).Points("#D9FFF4",3).Order(PlotOrder.ByPoint);

    private static FluentElement OriginalDemoChart() =>
        Panel("graph").Height(138).Shapes(d =>
        {
            double w=d.Width-12,h=d.Height-12;
            for(int i=0;i<4;i++) d.Line(6,6+i*h/3,w+6,6+i*h/3,"#2A3448");
            var levels=DemoChartValues;
            for(int i=0;i<7;i++)
            {
                double x=12+i*(w-24)/6, top=6+h*(1-levels[i]);
                d.Gradient(x-8,top,16,6+h-top,"#62DABA","#235C62",90,5);
                if(i>0) d.Line(12+(i-1)*(w-24)/6,6+h*(1-levels[i-1]),x,top,"#B1F6DE",2);
                d.Circle(x,top,3,"#D9FFF4");
            }
        });

    private static void ChartPixelParity()
    {
        foreach (int width in new[]{320,473,608})
        foreach (float scale in new[]{1f,1.25f,2f})
        {
            using var oldRenderer = new SkiaRenderer();
            using var newRenderer = new SkiaRenderer();
            using var actual = SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(138*scale)));
            using var expected = SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(138*scale)));
            actual.Canvas.Scale(scale); expected.Canvas.Scale(scale);
            DrawChartRoot(newRenderer, actual.Canvas, CompactDemoChart(), width,138);
            DrawChartRoot(oldRenderer, expected.Canvas, OriginalDemoChart(),width,138);
            using var a=actual.PeekPixels(); using var b=expected.PeekPixels();
            var bytesA=a.GetPixelSpan(); var bytesB=b.GetPixelSpan();
            int differences=0;
            for (int i=0; i<bytesA.Length; i++) if(bytesA[i]!=bytesB[i]) differences++;
            Require(differences==0,$"Original/Chart pixel exact: width={width} scale={scale}, diffBytes={differences}");
        }
        Console.WriteLine("Compact Chart: original graph pixel-exact in 9 width/DPI combinations.");
    }

    private static void DrawChartRoot(SkiaRenderer renderer, SKCanvas canvas, FluentElement root,
        int width, int height)
    {
        var scene = new RenderScene();
        scene.Mount(root);
        scene.Arrange(width,height,renderer);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas,scene);
    }

    private static void ChartSnapshotAndInput()
    {
        foreach(float scale in new[]{1f,1.25f,2f})
        foreach(bool projected in new[]{false,true})
        {
            const int width=320,height=188;
            using var incremental=new SkiaRenderer();
            using var full=new SkiaRenderer();
            using var actual=SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(height*scale)));
            using var expected=SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(height*scale)));
            actual.Canvas.Scale(scale); expected.Canvas.Scale(scale);
            int presses=0;
            double[] values=[30,50,43,70];
            var builder=Chart("chart",values).Height(138).Percent().Bars().Line().Axes("A","B","C","D")
                .OnClick(()=>presses++);
            if(projected) builder.Rotate(x:12,y:18).Perspective(640);
            var root=Panel("root").Padding(20).Child(builder);
            // Capture is by value: neither original data nor later builder style changes mutate root.
            values[0]=99;
            builder.Points("#FF0000",8);
            var reference=Chart("chart",30,50,43,70).Height(138).Percent().Bars().Line().Axes("A","B","C","D");
            if(projected) reference.Rotate(x:12,y:18).Perspective(640);
            var scene=new RenderScene();
            scene.Mount(root);scene.Arrange(width,height,full);
            var original=new RenderScene();
            original.Mount(Panel("root").Padding(20).Child(reference));original.Arrange(width,height,full);
            expected.Canvas.Clear(SKColors.Transparent);full.Draw(expected.Canvas,original);
            Require(incremental.TryDrawUpdated(actual.Canvas,scene,default,SKColors.Transparent,out _),"chart first retained draw");
            EqualPixels(actual,expected,$"chart isolated snapshot {projected}/{scale}");
            var box=FindBox(scene,"chart");
            var (x,y)=Center(box);
            Require(box.Node.TryProject(x,y,out float px,out float py),"chart projected coordinates");
            Require(scene.PressPointer(px,py),"chart ordinary pointer capture");
            scene.ReleasePointer(px,py)?.Invoke();
            Require(presses==1,"chart ordinary pointer action");
            scene.LeavePointer();scene.FinishAnimations();
            foreach(var palette in new[]{FluentPalette.Light,FluentPalette.Dark,
                FluentPalette.CreateHighContrast(new(0,0,0),new(255,255,255),new(255,255,0),new(0,0,0),new(160,160,160))})
            {
                scene.Palette=palette;scene.Arrange(width,height,full);
                Require(incremental.TryDrawUpdated(actual.Canvas,scene,new UiRect(15,10,100,100),SKColors.Transparent,out _),
                    "chart retained redraw (theme/clip)");
                expected.Canvas.Clear(SKColors.Transparent);full.Draw(expected.Canvas,scene);
                EqualPixels(actual,expected,$"chart retained/full {projected}/{scale}/{palette.IsDark}/{palette.IsHighContrast}");
            }
            // Recompose same ID with new values; retained should not replay stale chart.
            scene.Mount(Panel("root").Padding(20).Child(builder));scene.Arrange(width,height,full);
            Require(incremental.TryDrawUpdated(actual.Canvas,scene,default,SKColors.Transparent,out _),"chart replacement retained");
            expected.Canvas.Clear(SKColors.Transparent);full.Draw(expected.Canvas,scene);
            EqualPixels(actual,expected,$"chart replacement {projected}/{scale}");
        }
        Console.WriteLine("Compact Chart: ownership/isolated capture, pointer, 3 themes and replacement; 30 retained/full pixel comparisons.");
    }

    private static void EqualPixels(SKSurface a,SKSurface b,string title)
    {
        using var x=a.PeekPixels();using var y=b.PeekPixels();
        Require(x.GetPixelSpan().SequenceEqual(y.GetPixelSpan()),title);
    }

    private static void ChartAdversarial()
    {
        // Three accepted literal/collection/array call forms.
        double[] values=[30,50,43,70];
        FluentElement[] elements=[
            Chart(30,50,43,70).Bars(), Chart([30,50,43,70]).Bars(),
            Chart(values).Bars(), Chart(id:"graph",values:[30,50,43,70]).Bars(),
            Chart().Bars(), Chart(0).Bars(),Chart(42).Line(),Chart(-42).Line(),
            Chart(0,0,0).Bars(),Chart(-4,0,7).Bars().Line().Points(),
            Chart(double.MinValue,0,double.MaxValue).Bars().Line(),
            Chart(double.MaxValue).Line(),Chart(double.Epsilon).Line(),
            Chart(1,100).Percent().Bars(),Chart(-5,8).Domain(2,4).Points(),
            Chart(1,2,3).Axes("A very long first category", "B", "C").Bars(),
            Chart(1,2).GridLines(1).Axes(false).Points(),
            Chart(1,2).GridLines(0).Bars(9,"#00CC66",radius:2)
        ];
        foreach(FluentElement element in elements)
        foreach((int width,int height) in new[]{(320,140),(18,12),(1,1)})
        {
            using var renderer=new SkiaRenderer();
            using var surface=SKSurface.Create(new SKImageInfo(width,height));
            DrawChartRoot(renderer,surface.Canvas,element.Width(width).Height(height),width,height);
        }
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(double.NaN));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(double.PositiveInfinity));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(-1,40).Percent());
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(101).Percent());
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).Domain(1,1));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).Domain(3,2));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).GridLines(65));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).Bars(-1));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).Line(width:0));
        ChartThrows<ArgumentOutOfRangeException>(()=>Chart(1).Points(radius:-1));
        ChartThrows<ArgumentException>(()=>Chart(1,2).Axes("A"));
        ChartThrows<InvalidOperationException>(()=>Panel().Bars());
        // Verify a negative value goes below zero, positive above, while Percent differs from auto domain.
        using var r=new SkiaRenderer();
        using var s=SKSurface.Create(new SKImageInfo(100,100));
        DrawChartRoot(r,s.Canvas,Chart(-10,10).Size(100,100).Axes(false).PlotInsets(20,10,20,10)
            .GridLines(0).Bars(12,"#33CC55",radius:0),100,100);
        using var img=s.Snapshot();using var bmp=SKBitmap.FromImage(img);
        var green=new SKColor(0x33,0xCC,0x55);
        Require(bmp.GetPixel(20,65)==green && bmp.GetPixel(80,35)==green,"negative/positive baseline");
        Require(bmp.GetPixel(20,35).Alpha==0 && bmp.GetPixel(80,65).Alpha==0,"negative/positive opposite quadrants clear");
        Console.WriteLine($"Compact Chart: {elements.Length*3+1} finite/empty/tiny/negative/constant/extreme renders plus 12 invalid input cases.");
    }

    private static void ChartThrows<T>(Action action) where T : Exception
    {
        try { action(); }
        catch(T) { return; }
        throw new InvalidOperationException($"Chart failed to reject {typeof(T).Name}.");
    }

    private static void ChartVisualDataSemantics()
    {
        using var renderer=new SkiaRenderer();
        using var a=SKSurface.Create(new SKImageInfo(300,140));
        using var b=SKSurface.Create(new SKImageInfo(300,140));
        // Explicit percentage points and normalized decimals map to the same geometry with labels hidden.
        DrawChartRoot(renderer,a.Canvas,Chart(30,50,43,70).Percent().Axes(false).Bars().Line().Points(),300,140);
        DrawChartRoot(renderer,b.Canvas,Chart(.3,.5,.43,.7).Domain(0,1).Axes(false).Bars().Line().Points(),300,140);
        EqualPixels(a,b,"explicit percentage vs normalized domain");
        DrawChartRoot(renderer,a.Canvas,Chart(30,50,43,70).Bars().Line().Line().Points(),300,140);
        DrawChartRoot(renderer,b.Canvas,Chart(30,50,43,70).Bars().Line().Points(),300,140);
        EqualPixels(a,b,"repeated marks update rather than duplicate");
        var scene=new RenderScene();
        scene.Mount(Chart(Enumerable.Range(0,10000).Select(static i => (double)i).ToArray()).Bars());
        scene.Arrange(300,140,renderer);
        Require(scene.Boxes.Length==1,"large data uses one element, not a node per point");
        Require(scene.Boxes[0].Node.AutomationName?.Contains("10000 values",StringComparison.Ordinal)==true,
            "bounded accessibility summary includes data count");
        Console.WriteLine("Compact Chart: percent normalization and repeated mark equality; 10,000 values => 1 render node.");
    }

    private static void ChartLabelsVisible()
    {
        using var renderer=new SkiaRenderer();
        using var s=SKSurface.Create(new SKImageInfo(300,140));
        DrawChartRoot(renderer,s.Canvas,Chart(30,50,43,70).Percent().Bars(color:"#11AA33")
            .GridLines(4,"#FF0000").Axes("LUN","MAR","MIÉ","JUE"),300,140);
        using var image=s.Snapshot();using var bmp=SKBitmap.FromImage(image);
        var token=FluentPalette.Light[ThemeColor.SecondaryText];
        var labelColor=new SKColor(token.Red,token.Green,token.Blue,token.Alpha);
        int numeric=0,categories=0;
        for(int y=0;y<140;y++)
        for(int x=0;x<300;x++)
        {
            var pixel=bmp.GetPixel(x,y);
            // Antialiased small glyphs may contain few completely opaque pixels. Check coverage
            // and the unpremultiplied color, not exact alpha, and exclude the grid/bars.
            if(pixel.Alpha<40 || Math.Abs(pixel.Red-labelColor.Red)>6 ||
                Math.Abs(pixel.Green-labelColor.Green)>6 || Math.Abs(pixel.Blue-labelColor.Blue)>6)continue;
            if(x<48)numeric++;
            if(y>120)categories++;
        }
        Require(numeric>30 && categories>30,$"visible numeric/category glyphs; counts {numeric}/{categories}");
        Console.WriteLine($"Compact Chart: real axis text pixels numeric={numeric}, category={categories}.");
    }

    private static void ChartEvidence()
    {
        string? path=Environment.GetEnvironmentVariable("FLUENT_CHART_EVIDENCE");
        if(string.IsNullOrWhiteSpace(path))return;
        Directory.CreateDirectory(path);
        using var renderer=new SkiaRenderer();
        using var surface=SKSurface.Create(new SKImageInfo(608,180));
        void Save(string file,FluentElement element,FluentPalette palette)
        {
            var scene=new RenderScene { Palette=palette };
            scene.Mount(element);scene.Arrange(608,180,renderer);
            surface.Canvas.Clear(palette.IsDark?new SKColor(0x11,0x22,0x35):SKColors.White);
            renderer.Draw(surface.Canvas,scene);
            using var image=surface.Snapshot();
            using var data=image.Encode(SKEncodedImageFormat.Png,100);
            using var output=File.Create(Path.Combine(path,file)); data.SaveTo(output);
        }
        Save("chart-reference.png",OriginalDemoChart().Height(180),FluentPalette.Dark);
        Save("chart-compact.png",CompactDemoChart().Height(180),FluentPalette.Dark);
        Save("chart-data-light.png",Chart(30,50,43,70).Height(180).Bars().Line().Points().Axes("LUN","MAR","MIÉ","JUE"),FluentPalette.Light);
        Save("chart-percent-dark.png",Chart(30,50,43,70).Height(180).Percent().Bars().Line().Points().Axes("LUN","MAR","MIÉ","JUE"),FluentPalette.Dark);
    }

    private static void ChartHotFrames()
    {
        foreach(var element in new[]{CompactDemoChart(),Chart(30,50,43,70).Bars().Line().Points().Axes("LUN","MAR","MIÉ","JUE")})
        {
            using var renderer=new SkiaRenderer();
            using var surface=SKSurface.Create(new SKImageInfo(320,160));
            var scene=new RenderScene();
            scene.Mount(element);scene.Arrange(320,160,renderer);
            for(int i=0;i<32;i++) renderer.Draw(surface.Canvas,scene);
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++) renderer.Draw(surface.Canvas,scene);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
            Console.WriteLine($"Compact Chart: 128 warm full frames allocated {bytes} B.");
            Require(bytes==0,"chart managed allocations during warmed full frames");
            for(int i=0;i<32;i++)
                Require(renderer.TryDrawUpdated(surface.Canvas,scene,new UiRect(0,0,320,160),SKColors.Transparent,out _),"warm retained");
            start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++)
                if(!renderer.TryDrawUpdated(surface.Canvas,scene,new UiRect(0,0,320,160),SKColors.Transparent,out _))
                    throw new InvalidOperationException("Chart retained replay");
            bytes=GC.GetAllocatedBytesForCurrentThread()-start;
            Console.WriteLine($"Compact Chart: 128 warm retained frames allocated {bytes} B.");
            Require(bytes==0,"chart managed allocations during warmed retained frames");
        }
    }
}
