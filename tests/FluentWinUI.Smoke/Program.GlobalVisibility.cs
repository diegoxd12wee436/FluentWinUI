using System.Diagnostics;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
namespace FluentWinUI.Smoke;
internal static partial class Program
{
    private static void CheckGlobalVisibility()
    {
        int errors=0;
        void Run(string name, Action action)
        {
            try { action();Console.WriteLine(name+" PASS"); }
            catch(Exception e) {errors++;Console.WriteLine(name+" FAIL "+e.Message);}
        }
        Run("FW-R01 growth",()=>{
            bool expanded=false;int clicked=0;
            var scene=new RenderScene();
            scene.Mount(Panel("deck").Size(220,140).Overlay().Rotate(y:15).Child(
                Panel("far").Size(80,50).Center().Depth(10).Background("#FF0000").OnClick(()=>clicked++),
                Panel("near").Size(220,140).Center().Depth(70).Background("#00FF00").Visible(()=>!expanded),
                Panel("extra").Size(10).Place(left:0,top:0).Visible(()=>expanded).Child(Panel("extra1").Size(3),Panel("extra2").Size(3))));
            scene.Arrange(480,360);
            var far=FindBox(scene,"far").Node;int before=scene.Boxes.Length;
            Require(!scene.TryGetButtonBox(far,out _),"initially covered");
            expanded=true;scene.Arrange(480,360);
            Require(scene.Boxes.Length>before,"boxes really grew");
            bool exposed=scene.TryGetButtonBox(far,out _),focus=scene.FocusNode(far),invoke=scene.Activate(far);
            Console.WriteLine($"growth {before}->{scene.Boxes.Length}, exposed={exposed}, focus={focus}, invoke={invoke}, clicked={clicked}");
            Require(exposed&&focus&&invoke&&clicked==1,"new geometry must not retain stale coverage");
            expanded=false;scene.Arrange(480,360);
            Require(!scene.TryGetButtonBox(far,out _) && scene.Focused==null,"shrink conceals and clears focus");
        });
        Run("FW-R01 reversed growing cover and OnKey",()=>{
            bool expanded=false; int keys=0;
            var scene=new RenderScene();
            scene.Mount(Panel("deck").Size(220,140).Overlay().Rotate(y:15).Child(
                Panel("far").Size(80,50).Center().Depth(10).OnClick(()=>{}).OnKey(FluentKey.Enter,()=>keys++),
                Panel("near").Size(220,140).Center().Depth(70).Background("#FFFFFF").Visible(()=>expanded)
                    .Child(Panel("extra1").Size(3),Panel("extra2").Size(3))));
            scene.Arrange(480,360);var far=FindBox(scene,"far").Node;
            Require(scene.FocusNode(far)&&scene.HandleKey(FluentKey.Enter)&&keys==1,"initially visible key");
            int count=scene.Boxes.Length;expanded=true;scene.Arrange(480,360);
            Require(scene.Boxes.Length>count&&scene.Focused is null&&!scene.HandleKey(FluentKey.Enter)&&keys==1,
                "fully covered after growth must clear focus and custom action");
        });
        Run("FW-R02 rounded ancestor",()=>{
            using var renderer=new SkiaRenderer();using var image=new SKBitmap(320,320);using var canvas=new SKCanvas(image);
            var scene=new RenderScene();int clicks=0;
            scene.Mount(Panel("parent").Size(200).Overlay().BorderRadius(100).Rotate(y:15).Child(
                Panel("hidden").Size(16).Place(left:0,top:0).Background("#FF0000").OnClick(()=>clicks++),
                Panel("partial").Size(25).Place(left:20,top:20).Background("#00FF00").OnClick(()=>clicks++)));
            scene.Arrange(320,320,renderer);canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);
            int red=0,green=0;
            foreach(var pixel in image.Pixels){if(pixel.Red>240&&pixel.Green<10&&pixel.Blue<10&&pixel.Alpha>10)red++;if(pixel.Green>240&&pixel.Red<10&&pixel.Blue<10&&pixel.Alpha>10)green++;}
            var hidden=FindBox(scene,"hidden").Node;var partial=FindBox(scene,"partial").Node;
            bool exposed=scene.TryGetButtonBox(hidden,out _),focus=scene.FocusNode(hidden),invoke=scene.Activate(hidden);
            Console.WriteLine($"red={red}, green={green}, hidden exposed={exposed}, focus={focus}, invoke={invoke}");
            Require(red==0&&green>0,"actual raster proves full/partial clipping");
            Require(!exposed&&!focus&&!invoke&&!scene.TryGetVisibleBox(hidden,out _),"clipped control not exposed or activatable");
            Require(scene.MoveFocus(false)&&scene.Focused==partial&&scene.ActivateFocused(FluentKey.Enter)&&clicks==1,"partially clipped node remains keyboard usable");
            // Recomposition retains IDs and logical focus until its geometry is
            // rebuilt. Moving the focused control to the clipped corner drops it.
            scene.Mount(Panel("parent").Size(200).Overlay().BorderRadius(100).Rotate(y:15).Child(
                Panel("partial").Size(16).Place(left:0,top:0).OnClick(()=>clicks++).OnKey(FluentKey.Enter,()=>clicks++)));
            scene.Arrange(320,320,renderer);
            Require(scene.Focused is null && !scene.HandleKey(FluentKey.Enter)&&clicks==1,"clip change clears key target");
        });
        Run("rounded clip color-only paint",()=>{
            using var renderer=new SkiaRenderer();using var bitmap=new SKBitmap(320,320);using var canvas=new SKCanvas(bitmap);
            var scene = new RenderScene(); int clicks = 0;
            scene.Mount(Panel("round").Size(200).Overlay().BorderRadius(100).Rotate(y:15).Child(
                Panel("color").Size(16).Place(left:0,top:0).Background(()=>new UiColor(255,0,0)).OnClick(()=>clicks++),
                Panel("opacity").Size(16).Place(right:0,top:0).Background("#FF0000").Opacity(()=>.6).OnClick(()=>clicks++),
                Panel("moving").Size(16).Place(left:0,bottom:0).Background("#00FF00").Translate(()=> (80d,-80d)).OnClick(()=>clicks++)));
            scene.Arrange(320,320,renderer);canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);
            foreach(var id in new[]{"color","opacity"}){
                var node=FindBox(scene,id).Node;
                Require(!scene.TryGetVisibleBox(node,out _)&&!scene.FocusNode(node)&&!scene.Activate(node),
                    "Color-only/opacity paint cannot make the geometrically clipped target visible.");
            }
            Require(clicks==0,"No hidden activation from color/opacity animation.");
            var moving=FindBox(scene,"moving").Node;
            Require(scene.TryGetVisibleBox(moving,out _)&&scene.FocusNode(moving),"Uncertain paint transforms remain conservative.");
        });
        Run("FW-R04 scroll veil",()=>{
            foreach(bool projection in new[]{false,true})
            foreach(bool opaque in new[]{false,true})
            {
                var scene=new RenderScene();
                var deck=Panel("deck").Size(200).Overlay();
                if(projection)deck.Rotate(y:15);
                scene.Mount(deck.Child(Panel("scroll").Size(180,100).Scroll().Child(Panel().Height(400)),
                    Panel("veil").Size(180,100).Background("#FFFFFF").Gradient(opaque?"#FFFFFF":"#00FFFFFF",opaque?"#EEEEEE":"#40EEEEEE")));
                scene.Arrange(320,320);
                var view=scene.ScrollViewports[0];
                view.Node.TryProject(view.Bounds.X+50,view.Bounds.Y+40,out float x,out float y);
                bool can=scene.CanScrollAt(view,x,y), scroll=scene.ScrollBy(x,y,25);
                Console.WriteLine($"projection={projection}, opaque={opaque}, can={can}, scroll={scroll}");
                Require(can==!opaque&&scroll==!opaque,"rendered gradient opacity must govern wheel");
            }
        });
        Run("scroll uncertainty and opacity",()=>{
            foreach(bool projection in new[]{false,true})
            {
                var scene=new RenderScene();var deck=Panel("deck").Size(200).Overlay();
                if(projection)deck.Rotate(y:15);
                scene.Mount(deck.Child(Panel("scroll").Size(180,100).Scroll().Child(Panel().Height(400)),
                    Panel("veil-group").Size(180,100).Opacity(()=>.4)
                    .Child(Panel("veil").Size(180,100).Background("#FFFFFF"))));
                scene.Arrange(320,320);
                var v=scene.ScrollViewports[0];v.Node.TryProject(v.Bounds.X+50,v.Bounds.Y+40,out float x,out float y);
                Require(scene.CanScrollAt(v,x,y)&&scene.ScrollBy(x,y,25),"paint-time ancestor opacity cannot certify cover");
            }
        });
        Run("custom key stale arrangement",()=>{
            var scene=new RenderScene();int hits=0;
            FluentElement Tree()=>Panel("key").Size(50).OnClick(()=>{}).OnKey(FluentKey.Enter,()=>hits++);
            scene.Mount(Tree());scene.Arrange(200,200);var n=FindBox(scene,"key").Node;
            Require(scene.FocusNode(n)&&scene.HandleKey(FluentKey.Enter)&&hits==1,"public custom key works when arranged");
            scene.Mount(Tree());
            Require(scene.Focused is not null && scene.Boxes.Length==0,"logical retention before arranging");
            Require(!scene.HandleKey(FluentKey.Enter)&&hits==1,"custom key must not fire before arrangement");
            scene.Arrange(200,200);
            Require(scene.HandleKey(FluentKey.Enter)&&hits==2,"custom key works after arrangement");
        });
        Require(errors==0,$"Global visibility {errors} failures");
    }
    private static void BenchmarkGlobalVisibility()
    {
        foreach(int n in new[]{100,1000,5000})
        {
            int side=(int)Math.Ceiling(Math.Sqrt(n));
            var root=Panel("root").Size(side*24,side*24).Overlay().Rotate(y:5);
            for(int i=0;i<n;i++)root.Child(Panel($"item{i}").Size(18).Place(left:(i%side)*24,top:(i/side)*24).OnClick(static()=>{}));
            var scene=new RenderScene();scene.Mount(root);
            void Arrange()=>scene.Arrange(side*28,side*28);
            Arrange();scene.MoveFocus(false);
            double[] ms=new double[5];long bytes=0;
            for(int j=0;j<5;j++){scene.ClearFocus();Arrange();long a=GC.GetAllocatedBytesForCurrentThread();long t=Stopwatch.GetTimestamp();scene.MoveFocus(false);ms[j]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;bytes+=GC.GetAllocatedBytesForCurrentThread()-a;}
            Array.Sort(ms);
            for(int i=1;i<n;i++)scene.MoveFocus(false); for(int i=1;i<n;i++)scene.MoveFocus(true);
            long lastBytes=GC.GetAllocatedBytesForCurrentThread();long ts=Stopwatch.GetTimestamp();
            for(int j=0;j<50;j++){for(int i=1;i<n;i++)scene.MoveFocus(false);for(int i=1;i<n;i++)scene.MoveFocus(true);}
            long hotBytes=GC.GetAllocatedBytesForCurrentThread()-lastBytes;
            double hotMs=Stopwatch.GetElapsedTime(ts).TotalMilliseconds;
            Console.WriteLine($"n={n} cold median={ms[2]:F3}ms 5 first-Tab GC={bytes} B; hot 100 traversals={hotMs:F3}ms {hotBytes} B");
        }
    }
}
