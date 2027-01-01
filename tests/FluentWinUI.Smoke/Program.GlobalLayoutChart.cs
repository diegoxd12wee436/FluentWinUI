using System.Globalization;
using System.Reflection;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckGlobalLayoutChart()
    {
        int failures=0;
        void Check(string name,Action action)
        {
            try { action(); Console.WriteLine("Global layout/chart PASS "+name); }
            catch(Exception error) { failures++;Console.WriteLine("Global layout/chart FAIL "+name+": "+error); }
        }
        Check("natural front/back width in stacks and grids", GlobalNaturalFaces);
        Check("chart tick precision and invariant unique values", GlobalChartTickPrecision);
        Check("deterministic domain and face layout properties", GlobalLayoutChartProperties);
        Check("narrow chart retains data and warm full/retained", GlobalChartTickRaster);
        GlobalAssert(failures==0,$"{failures} global layout/chart group(s) failed");
    }

    private static void GlobalAssert(bool condition,string description)
    {
        if(!condition) throw new InvalidOperationException(description);
    }

    private static void GlobalNaturalFaces()
    {
        var s=new RenderScene{PaintMotionEnabled=false};
        foreach(var (mode,frontWidths,backWidth,visible,padding,expected) in new[]{
            ("HStack",new[]{80},80,ElementVisibility.Visible,0,80),
            ("HStack",new[]{30,40},60,ElementVisibility.Visible,4,86),
            ("HStack",new[]{30,40},100,ElementVisibility.Visible,4,108),
            ("HStack",new[]{30,40},100,ElementVisibility.Collapsed,4,86),
            ("HStack",new[]{30,40},100,ElementVisibility.Hidden,4,108),
            ("VStack",new[]{30,40},100,ElementVisibility.Visible,4,108),
            ("Overlay",new[]{40},80,ElementVisibility.Visible,0,80),
            ("Grid",new[]{30,40},100,ElementVisibility.Visible,4,108),
            ("Grid",new[]{80,20},30,ElementVisibility.Visible,4,116),
            ("GridCells",new[]{30,40},100,ElementVisibility.Visible,4,108),
            ("Empty",Array.Empty<int>(),80,ElementVisibility.Visible,0,80),
        })
        {
            var card=Panel("card").Padding(padding);
            switch(mode){
                case "HStack":card.HStack(8);break;
                case "Grid":card.Grid("auto,auto",8);break;
                case "GridCells":card.Grid("auto,auto",8,rows:"auto");break;
                case "Overlay":card.Overlay();break;
                default:card.VStack(8);break;
            }
            for(int i=0;i<frontWidths.Length;i++)card.Child(Panel($"f{i}").Size(frontWidths[i],20));
            card.Back(Panel("rear").Size(backWidth,20).Visibility(visible))
                .FlipOnClick().Place(left:5,top:3);
            s.Mount(Overlay(card));s.Arrange(400,200);
            var box=s.Boxes.ToArray().Single(b=>b.Node.Id=="card");
            Console.WriteLine($"    natural {mode} front={string.Join(",",frontWidths)} back={backWidth}/{visible} padding={padding}: {box.Bounds.Width}");
            GlobalAssert(box.Bounds.Width==expected&&box.Bounds.X==5,$"{mode}: expected width {expected} and x5, got {box.Bounds}");
            GlobalAssert(s.Activate(box.Node),"card flip actionable");
            s.Arrange(400,200);
            GlobalAssert(s.Boxes.ToArray().Single(b=>b.Node.Id=="card").Bounds.Width==expected,"width changed selecting back");
        }
        // Single fixed width remains authoritative, and no hot allocations after the initial plane/measurement caches.
        var fixedCard=Panel("fixed").Width(60).HStack(8).Child(Panel().Size(90,20))
            .Back(Panel().Size(100,20)).Place(left:0,top:0);
        s.Mount(Overlay(fixedCard));s.Arrange(400,200);
        GlobalAssert(s.Boxes.ToArray().Single(b=>b.Node.Id=="fixed").Bounds.Width==60,"explicit width must win");
        var warm=Panel("warm").HStack(8).Child(Panel().Size(80,20)).Back(Panel().Size(60,20)).Place(left:0,top:0);
        s.Mount(Overlay(warm));
        for(int i=0;i<32;i++)s.Arrange(400,200);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<128;i++)s.Arrange(400,200);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"    face natural warm: {bytes} B/128 layouts");
        GlobalAssert(bytes==0,"natural width warm layout allocation");
    }

    private static string[] GlobalTickLabels(FluentElement chart)
    {
        // Inspect existing immutable semantic labels, not OCR. Rendering is separately verified.
        var drawing=(Delegate?)typeof(FluentElement).GetProperty("Drawing",BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(chart);
        var model=drawing?.Target??throw new InvalidOperationException("Chart drawing snapshot missing");
        return (string[])(model.GetType().GetProperty("TickLabels",BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(model)
            ??throw new InvalidOperationException("Chart labels missing"));
    }

    private static void GlobalChartTickPrecision()
    {
        var originalCulture=CultureInfo.CurrentCulture;
        try
        {
            foreach(var culture in new[]{"en-US","es-NI","fr-FR","ar-SA"})
            {
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(culture);
                var tight=GlobalTickLabels(Chart(10000,10001).Domain(10000,10001).GridLines(4));
                Console.WriteLine($"    {culture} tight [{string.Join(" | ",tight)}]");
                GlobalAssert(tight.Length==4&&tight.Distinct().Count()==4,"tight domain labels repeat");
                GlobalAssert(tight[0]=="10001"&&tight[^1]=="10000","tight domain endpoint precision");
                var neg=GlobalTickLabels(Chart(-10001,-10000).Domain(-10001,-10000).GridLines(4));
                GlobalAssert(neg.Distinct().Count()==4&&neg[0]=="-10000"&&neg[^1]=="-10001","negative tight ticks");
                var normal=GlobalTickLabels(Chart(0,100).Percent().GridLines(5));
                GlobalAssert(normal.SequenceEqual(new[]{"100%","75%","50%","25%","0%"}),"simple percent labels regress");
            }
            foreach(var (lo,hi,count) in new[]{
                (Math.BitDecrement(double.MaxValue),double.MaxValue,64),
                (-double.MaxValue,-Math.BitDecrement(double.MaxValue),64),
                (-double.MaxValue,double.MaxValue,64),
                (double.Epsilon,Math.BitIncrement(double.Epsilon),64),
                (0d,1e-300,64),
                (-1e-300,1e-300,64),
                (1e16,1e16+100,64),
            })
            {
                var ticks=GlobalTickLabels(Chart(lo,hi).Domain(lo,hi).GridLines(count));
                var nonempty=ticks.Where(x=>x.Length>0).ToArray();
                Console.WriteLine($"    {lo:R}..{hi:R}: {nonempty.Length}/{count} distinct representable labels; ends {ticks[0]} / {ticks[^1]}");
                GlobalAssert(ticks.Length==count && ticks[0].Length>0 && ticks[^1].Length>0,"endpoints must remain labelled");
                GlobalAssert(nonempty.Distinct().Count()==nonempty.Length,"repeated nonempty tick label");
                foreach(var tick in nonempty) GlobalAssert(double.TryParse(tick,NumberStyles.Float,CultureInfo.InvariantCulture,out double v) && double.IsFinite(v),$"nonfinite/unparseable tick '{tick}'");
            }
            foreach(var v in new[]{0d,42d,-42d,double.MaxValue,double.Epsilon})
            {
                var ticks=GlobalTickLabels(Chart(v,v).GridLines(4));
                GlobalAssert(ticks.Where(t=>t.Length>0).Distinct().Count()==ticks.Count(t=>t.Length>0),$"constant labels repeat for {v:R}");
            }
            GlobalAssert(GlobalTickLabels(Chart(10,20).Axes(false)).Length==0,"hidden axis must be empty");
        }
        finally{CultureInfo.CurrentCulture=originalCulture;}
    }

    private static void GlobalLayoutChartProperties()
    {
        var random=new Random(70101);
        var scene=new RenderScene{PaintMotionEnabled=false};
        for(int n=0;n<120;n++)
        {
            int gap=random.Next(0,12),pad=random.Next(0,8),rear=random.Next(1,160);
            int[] widths=Enumerable.Range(0,random.Next(0,5)).Select(_=>random.Next(1,100)).ToArray();
            var visibility=new[]{ElementVisibility.Visible,ElementVisibility.Hidden,ElementVisibility.Collapsed}[n%3];
            var card=Panel("random").Padding(pad);
            bool horizontal=n%2==0;
            if(horizontal)card.HStack(gap);else card.VStack(gap);
            foreach(var w in widths)card.Child(Panel().Size(w,10));
            card.Back(Panel().Size(rear,10).Visibility(visibility)).Place(left:7,top:4);
            scene.Mount(Overlay(card));scene.Arrange(1000,600);
            int front=horizontal?widths.Sum()+Math.Max(0,widths.Length-1)*gap:widths.DefaultIfEmpty().Max();
            int expected=Math.Max(front,visibility==ElementVisibility.Collapsed?0:rear)+pad*2;
            GlobalAssert(scene.Boxes.ToArray().Single(b=>b.Node.Id=="random").Bounds.Width==expected,$"random face property #{n}");
        }

        int domains=0;
        foreach(int exp in new[]{-1074,-1022,-1000,-600,-300,-30,0,30,52,100,300,600,1000,1023})
        for(int n=0;n<16;n++)
        {
            double first=Math.ScaleB(1+random.NextDouble(),exp),last=first;
            int ulps=random.Next(1,128);
            for(int j=0;j<ulps;j++)last=Math.BitIncrement(last);
            if(!(first<last)||!double.IsFinite(last))continue;
            double lo=n%2==0?first:-last,hi=n%2==0?last:-first;
            int count=new[]{2,3,4,16,64}[n%5];
            var labels=GlobalTickLabels(Chart(lo,hi).Domain(lo,hi).GridLines(count));
            GlobalAssert(labels[0].Length>0&&labels[^1].Length>0,"property: missing endpoints");
            double previous=double.PositiveInfinity;
            foreach(var label in labels)
            {
                if(label.Length==0)continue;
                GlobalAssert(double.TryParse(label,NumberStyles.Float,CultureInfo.InvariantCulture,out double parsed)&&
                    double.IsFinite(parsed)&&parsed<previous,$"property: non-descending/invalid label {label} for {lo:R}..{hi:R}");
                previous=parsed;
            }
            domains++;
        }
        Console.WriteLine($"    properties: 120 random face arrangements and {domains} narrow signed domains across 14 exponents.");
    }

    private static void GlobalChartTickRaster()
    {
        foreach(float dpi in new[]{1f,1.25f,2f})
        foreach(int width in new[]{100,300})
        {
            using var retained=new SkiaRenderer();using var full=new SkiaRenderer();
            using var a=SKSurface.Create(new SKImageInfo((int)(width*dpi),(int)(160*dpi)));
            using var b=SKSurface.Create(new SKImageInfo((int)(width*dpi),(int)(160*dpi)));
            a.Canvas.Scale(dpi);b.Canvas.Scale(dpi);
            var s=new RenderScene();double low=Math.BitDecrement(double.MaxValue);
            s.Mount(Chart(low,double.MaxValue).Domain(low,double.MaxValue).GridLines(4).Line("#FF0000",3).Size(width,160));
            s.Arrange(width,160,retained);
            GlobalAssert(retained.TryDrawUpdated(a.Canvas,s,default,SKColors.Transparent,out _),"first retained draw");
            b.Canvas.Clear(SKColors.Transparent);full.Draw(b.Canvas,s);
            using(var image=b.Snapshot())using(var bmp=SKBitmap.FromImage(image))
            {
                int red=bmp.Pixels.Count(p=>p.Red==255&&p.Green==0&&p.Blue==0&&p.Alpha>0);
                Console.WriteLine($"    extreme narrow chart {width}@{dpi}: {red} red pixels");
                GlobalAssert(red>0,"precision labels swallowed entire plot");
            }
            using(var pa=a.PeekPixels())using(var pb=b.PeekPixels())
                GlobalAssert(pa.GetPixelSpan().SequenceEqual(pb.GetPixelSpan()),"retained/full mismatch");
            for(int i=0;i<32;i++)full.Draw(b.Canvas,s);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++)full.Draw(b.Canvas,s);
            GlobalAssert(GC.GetAllocatedBytesForCurrentThread()-before==0,"precision labels hot full allocation");
            for(int i=0;i<32;i++)retained.TryDrawUpdated(a.Canvas,s,default,SKColors.Transparent,out _);
            before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<128;i++)GlobalAssert(retained.TryDrawUpdated(a.Canvas,s,default,SKColors.Transparent,out _),"retained");
            GlobalAssert(GC.GetAllocatedBytesForCurrentThread()-before==0,"precision labels hot retained allocation");
        }
    }
}
