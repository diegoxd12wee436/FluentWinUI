using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckCompactRegressions()
    {
        using var renderer = new SkiaRenderer();
        var failures = new List<string>();
        var high = FluentPalette.CreateHighContrast(new(0,0,0),new(255,255,255),new(255,255,0),
            new(0,0,0),new(100,100,100));
        foreach (var (palette, opaque, explicitTint) in new[] {
            (FluentPalette.Light,false,false), (high,true,false), (FluentPalette.Light,true,true)
        })
        {
            var scene = new RenderScene { Palette = palette };
            int hits=0;
            var cover = Fluent.Panel("cover").Size(110,70);
            if(explicitTint) cover.Glass(0,"#FF102030");
            else cover.Glass();
            Fluent.Overlay("deck",
                Fluent.Panel("behind").Size(140,80).Bg("#FF0000").Rotate(y:0).OnClick(()=>hits++),
                cover).Size(180,100).Apply(scene);
            scene.Arrange(180,100,renderer);
            scene.PressPointer(36,36); scene.ReleasePointer(36,36)?.Invoke();
            if(hits != (opaque?0:1))
                failures.Add($"Glass coverage highContrast={palette.IsHighContrast}, explicit={explicitTint}, hits={hits}.");
        }

        foreach (var compactFirst in new[] {false,true})
        foreach(float dpi in new[]{1f,1.5f,2f})
        {
            var scene = new RenderScene();
            scene.Mount(Rows(compactFirst));
            scene.Arrange(180,120,renderer);
            scene.Arrange(180,120,renderer);
            float oldHeight=FindBox(scene,"row-0").ContentHeight;
            scene.Mount(Rows(!compactFirst));
            scene.Arrange(180,120,renderer);
            float actual=FindBox(scene,"row-0").ContentHeight;
            var fresh = new RenderScene();
            fresh.Mount(Rows(!compactFirst));
            fresh.Arrange(180,120,renderer);
            float expected=FindBox(fresh,"row-0").ContentHeight;
            using var a=new SKBitmap((int)(180*dpi),(int)(120*dpi));
            using var b=new SKBitmap(a.Width,a.Height);
            using var ca=new SKCanvas(a); using var cb=new SKCanvas(b);
            ca.Clear(SKColors.White); cb.Clear(SKColors.White);
            ca.Scale(dpi);cb.Scale(dpi);
            renderer.Draw(ca,scene);renderer.Draw(cb,fresh);
            if(Math.Abs(actual-expected)>.001 || oldHeight==expected || !a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()))
                failures.Add($"Virtual intrinsic recomposition {compactFirst}/{dpi}: old={oldHeight}, actual={actual}, fresh={expected}.");
        }
        var cardScene=new RenderScene();
        int cardClicks=0;
        Fluent.Card("card").Size(170,120).Glass().Child(
            Fluent.Text("Aurora",size:20,id:"card-text"),
            Fluent.Button("Go",()=>cardClicks++,id:"card-button")).Apply(cardScene);
        cardScene.Arrange(180,140,renderer);
        var card=FindBox(cardScene,"card");
        var button=FindBox(cardScene,"card-button");
        var (cx,cy)=Center(button);
        if(card.Node.IsCard || !cardScene.IsInteractive(button) || !cardScene.PressPointer(cx,cy))
            failures.Add("The semantic compact card must not be replaced by the legacy GPU-only placeholder in Raster.");
        cardScene.ReleasePointer(cx,cy)?.Invoke();
        if(cardClicks!=1) failures.Add("Compact raster card child did not activate.");
        var legacyCardScene=new RenderScene();
        FluentElement.Card("gpu-card").Size(80,80).Apply(legacyCardScene);
        legacyCardScene.Arrange(100,100,renderer);
        if(!FindBox(legacyCardScene,"gpu-card").Node.IsCard) failures.Add("Legacy explicit GPU card contract changed.");
        Require(failures.Count==0,string.Join("\n",failures));
        Console.WriteLine("Compact regressions: themed/opaque glass projected hit, semantic raster card, and 6 exact virtual text recompositions.");
        static FluentElement Rows(bool compact) =>
            Fluent.VirtualTextList("rows",10,40,i=>"Text " + i,
                compact ? Fluent.Text("",id:"row") : UI.Text("","row").Color(ThemeColor.Text))
                .Size(180,120);
    }
}
