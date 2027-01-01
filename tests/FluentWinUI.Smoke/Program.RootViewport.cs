using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckRootClient()
    {
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        int hit = 0;
        FluentElement Root(double padding) => Panel("root").Overlay().Padding(padding).Background("#26364A").Child(
            Panel("left").Size(44,32).Background("#00FF00").BorderRadius(0).OnClick(() => hit=1),
            Panel("right").Size(44,32).HAlign(Align.End).VAlign(Align.End).Background("#FF0000").BorderRadius(0).OnClick(() => hit=2));
        foreach (var scale in new[] {1f,1.25f,1.5f,2f})
        {
            foreach (var (width,height) in new[] {(320,180),(780,410),(180,125)})
            {
                scene.LeavePointer(); scene.ClearFocus(); scene.Mount(Root(0));
                scene.Arrange(width,height,renderer);
                Require(FindBox(scene,"root").Bounds == new UiRect(0,0,width,height), "root fills client");
                Require(FindBox(scene,"left").Bounds == new UiRect(0,0,44,32), "top-left has no artificial inset");
                Require(FindBox(scene,"right").Bounds == new UiRect(width-44,height-32,44,32), "bottom-right uses full client");
                using var bitmap=new SKBitmap((int)(width*scale),(int)(height*scale));
                using var canvas=new SKCanvas(bitmap);
                canvas.Scale(scale); canvas.Clear(SKColors.Transparent); renderer.Draw(canvas,scene);
                Require(bitmap.GetPixel(2,2)==SKColors.Lime &&
                    bitmap.GetPixel(bitmap.Width-3,bitmap.Height-3)==SKColors.Red,
                    $"raster content reaches both client edges at {scale}, {width}x{height}, actual={bitmap.GetPixel(2,2)}/{bitmap.GetPixel(bitmap.Width-3,bitmap.Height-3)}");
                scene.PressPointer(2,2); scene.ReleasePointer(2,2)?.Invoke();
                Require(hit==1,"input top-left edge");
                scene.PressPointer(width-2,height-2); scene.ReleasePointer(width-2,height-2)?.Invoke();
                Require(hit==2 && !scene.PressPointer(width,height),"input bottom-right, outside rejected");
                scene.Mount(Root(24)); scene.Arrange(width,height,renderer);
                Require(FindBox(scene,"left").Bounds.X==24 && FindBox(scene,"left").Bounds.Y==24 &&
                    FindBox(scene,"right").Bounds.Right==width-24 && FindBox(scene,"right").Bounds.Bottom==height-24,
                    "explicit application padding remains opt-in");
            }
        }
        scene.Mount(Panel("blank").Background("#222222")); scene.Arrange(320,180,renderer); Require(FindBox(scene,"blank").Bounds==new UiRect(0,0,320,180),"empty panel fills client");
        scene.Mount(Panel("fixed").Size(80,40).Background("#222222"));
        scene.Arrange(320,180,renderer);
        Require(FindBox(scene,"fixed").Bounds == new UiRect(0,0,80,40),"explicit dimensions preserved");
        scene.Unmount();
        Button("a").Size(60,30).Apply(scene); Button("b").Size(60,25).Apply(scene);
        scene.Arrange(320,180,renderer);
        Require(FindBox(scene,"a").Bounds==new UiRect(0,0,60,30) &&
            FindBox(scene,"b").Bounds==new UiRect(0,38,60,25),"multiple roots start at client origin and retain gap");
        scene.Mount(Panel("scroll").VStack(0).Scroll(ScrollAxis.Vertical).Child(Panel("long").Height(600)));
        scene.Arrange(320,180,renderer);
        Require(scene.ScrollViewports[0].Bounds==new UiRect(0,0,320,180),"full client scroll");
        Require(scene.ScrollBy(2,2,150),"wheel targets the client edge");
        scene.Arrange(320,180,renderer);
        Require(scene.ScrollViewports[0].Offset==150,"scroll retained after layout");
        scene.Arrange(320,500,renderer);
        Require(scene.ScrollViewports[0].Offset==100,"resize clamps scroll");

        var clock=new TestClock();
        scene=new RenderScene(clock);
        scene.Mount(Panel("client").Overlay().Child(
            Panel("planar-card").Size(284,280).Margin(24).Padding(22).VStack(7)
                .RotateOnHover().Perspective(850).Background("#16484A")
                .Child(UI.Text("VIRTUAL STUDIO").Height(26),
                    Panel("symbol").Size(190,68).HAlign(Align.Center).Depth(36),
                    UI.Text("NEXUS","nexus").Size(204,40).HAlign(Align.Center).Depth(22),
                    UI.Text("Design without limits","tagline").Size(190,24).HAlign(Align.Center).Depth(40),
                    Button("Explore").Size(116,32).HAlign(Align.Center).Depth(50).OnClick(()=>hit=3))));
        scene.Arrange(500,420,renderer);
        using var frame=new SKBitmap(500,420);
        using var canvas2=new SKCanvas(frame);
        foreach(var pt in new[]{(55f,50f),(280f,50f),(55f,280f),(280f,280f)})
        {
            scene.MovePointer(pt.Item1,pt.Item2);
            clock.Advance(350); scene.AdvanceAnimations();
            canvas2.Clear(); renderer.Draw(canvas2,scene);
            var label=FindBox(scene,"tagline");
            Require(label.Node.IsPlaneVisible && label.ProjectedBounds.Width>140 && label.ProjectedBounds.Height>15,
                "tagline is not clipped out during four real hover poses");
            var button=FindBox(scene,"Explore");
            var center=Center(button);
            Require(button.Node.TryProject(center.X,center.Y,out float x,out float y),"project button center");
            scene.PressPointer(x,y);scene.ReleasePointer(x,y)?.Invoke();
            Require(hit==3,"projected action works after hover");
            hit=0;
        }
        Console.WriteLine("ROOT CLIENT: 12 DPI/size combinations, edges, explicit padding, resize/scroll, projected hover/click passed.");
    }
}
