using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckReviewOcclusion()
    {
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(480,360);
        using var canvas = new SKCanvas(image);
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        int hit = 0;
        FluentElement Far() => Panel("far").Size(80,50).Center().Depth(10)
            .Background("#FF0000").OnClick(() => hit = 2);
        FluentElement Near() => Panel("near").Size(220,140).Center().Depth(70).Background("#00FF00");
        void Deck(FluentElement cover, FluentElement? target = null, bool projected = true)
        {
            var deck = Panel("deck").Size(220,140).Overlay();
            if (projected) deck.Rotate(y:15);
            scene.Mount(deck.Child(cover,target ?? Far()));
            scene.Arrange(480,360,renderer);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas,scene);
        }
        void Pointer(RenderNode target)
        {
            var b = FindBox(scene,target.Id).Bounds;
            Require(target.TryProject(b.X+b.Width/2,b.Y+b.Height/2,out float x,out float y),"test point projects");
            scene.PressPointer(x,y);
            scene.ReleasePointer(x,y)?.Invoke();
        }
        Deck(Near().OnClick(()=>hit=1));
        int red=0,green=0;
        foreach (var pixel in image.Pixels)
        {
            if(pixel.Red>240&&pixel.Green<10&&pixel.Blue<10) red++;
            if(pixel.Green>240&&pixel.Red<10&&pixel.Blue<10) green++;
        }
        Require(red==0 && green>1000,"opaque cover completely hides raster target");
        var near = FindBox(scene,"near").Node;
        var far = FindBox(scene,"far").Node;
        Pointer(near);
        Require(hit==1 && scene.Focused==near && scene.VisibleFocus==null,"opaque cover pointer selects near");
        Require(!scene.TryGetButtonBox(far,out _) && !scene.TryGetVisibleBox(far,out _) &&
            !scene.FocusNode(far) && !scene.Activate(far),"fully covered target cannot be exposed, focused or invoked");
        Require(!scene.MoveFocus(false) && scene.Focused==near && !scene.MoveFocus(FluentKey.Right),"Tab and arrows skip completely covered target");
        Require(scene.ActivateFocused(FluentKey.Enter)&&hit==1,"Enter remains on near");

        Deck(Near().Background("#4000FF00"));
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far)&&scene.ActivateFocused(FluentKey.Enter)&&hit==2,"transparency preserves focus and activation");
        Deck(Near().Background("#00FF00").Gradient("#0000FF00","#4000FF00"));
        far=FindBox(scene,"far").Node;
        hit=0;Pointer(far);
        Require(hit==2 && scene.FocusNode(far),"transparent gradient overrides previous solid for picking and focus");

        Deck(Near().Size(40,35));
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far)&&scene.TryGetButtonBox(far,out _),"partial visible surface stays accessible");

        Deck(Near().BorderRadius(110),Far().Size(200,120));
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far),"rounded cover cannot certify exposed corners");

        // A palette-only change can make a previously translucent semantic Glass
        // completely opaque. No Arrange is necessary for navigation invalidation.
        Deck(Fluent.Panel("near").Size(220,140).Center().Depth(70).Glass());
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far),"normal glass permits focus behind transparent cover");
        var high = FluentPalette.CreateHighContrast(new(0,0,0),new(255,255,255),new(255,255,0),new(0,0,0),new(100,100,100));
        scene.Palette=high;
        Require(scene.Focused is null && !scene.FocusNode(far) && !scene.TryGetButtonBox(far,out _),"high contrast cancels occluded focus");
        scene.Palette=FluentPalette.Light;
        Require(scene.FocusNode(far),"palette reveals target immediately");

        // Animated projection changes preserve the mounted node identity but
        // invalidate focus and capture when the nearer opaque face covers it.
        Deck(Near().Rotate(y:Motion.Loop(90,0,1)));
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far),"edge-on cover initially reveals target");
        clock.Advance(900);scene.AdvanceAnimations();
        Require(scene.Focused is null && !scene.Activate(far),"animated cover hides target and drops logical focus");
        clock.Advance(100);scene.AdvanceAnimations();
        Require(scene.FocusNode(far),"animation reveals target again without arranging");

        int moved=0,canceled=0,ended=0;
        Deck(Near().Rotate(y:Motion.Loop(90,0,1)),
            Far().OnDrag(_=>moved++, _=>ended++, ()=>canceled++));
        far=FindBox(scene,"far").Node;
        var bounds=FindBox(scene,"far").Bounds;
        Require(far.TryProject(bounds.X+20,bounds.Y+20,out float px,out float py),"drag source");
        scene.PressPointer(px,py);scene.MovePointer(px+15,py);
        Require(moved==1,"drag recognized before cover");
        clock.Advance(900);scene.AdvanceAnimations();
        scene.ReleasePointer(px+15,py)?.Invoke();
        Require(canceled==1&&ended==0&&scene.Pressed is null,"covered drag cancels exactly once");

        // Ordinary two-dimensional sibling overlap is not a new occlusion rule.
        Deck(Panel("near").Size(220,140).Background("#00FF00"),Panel("far").Size(80,50).Center().Background("#FF0000").OnClick(()=>hit=2),projected:false);
        far=FindBox(scene,"far").Node;
        Require(scene.FocusNode(far)&&scene.TryGetButtonBox(far,out _),"legacy 2D overlap keeps focus semantics");

        Console.WriteLine("FW-A03: complete occlusion (raster, pointer, Tab, arrows, Enter, UIA proxies), partial/transparent/gradient/rounded, HC palette, animation+drag, 2D regression PASS.");
    }
}
