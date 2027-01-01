using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static class GlobalPropertyProbe
{
    internal readonly record struct C(int Mode,int Width,int Height,int Pad,int Gap,int Radius,int Font,int LabelWidth,int LabelHeight,int Margin,int NeighborWidth,int NeighborHeight,int Flags,int Dpi);
    private struct Rng(uint seed){private uint n=seed!=0?seed:1;public int Next(int count){ n^=n<<13;n^=n>>17;n^=n<<5;return (int)(n%(uint)count); }}
    internal static void Run(uint seed,int cases,int only=-1)
    {
        var r=new Rng(seed);using var a=new SkiaRenderer();using var b=new SkiaRenderer();
        int partial=0,full=0,comparisons=0;
        for(int i=0;i<cases;i++)
        {
            var c=new C(r.Next(4),90+r.Next(190),50+r.Next(130),r.Next(12),r.Next(15),r.Next(24),9+r.Next(19),25+r.Next(110),16+r.Next(50),r.Next(8),10+r.Next(70),10+r.Next(50),r.Next(128),r.Next(4));
            if(only>=0&&i!=only)continue;
            float dpi=new[]{1f,1.25f,1.5f,2f}[c.Dpi];int width=c.Width+40,height=c.Height+30;
            var s=new RenderScene();var fresh=new RenderScene();
            s.Mount(Build(c,"1"));fresh.Mount(Build(c,"1"));s.Arrange(width,height,a);fresh.Arrange(width,height,b);
            var info=new SKImageInfo((int)MathF.Ceiling(width*dpi),(int)MathF.Ceiling(height*dpi),SKColorType.Bgra8888,SKAlphaType.Premul);
            using var actual=SKSurface.Create(info);using var expected=SKSurface.Create(info);actual.Canvas.Scale(dpi);expected.Canvas.Scale(dpi);
            var clear=new SKColor(15,21,32,255);
            Draw(a,actual,s,default,clear);Paint(b,expected,fresh,clear);Equal("initial");
            foreach(string text in new[]{"A longer total 29873", "8", "\u00C9ditions\nsecond line", ""})
            {
                var update=s.UpdateText("label",text,a);
                if(update.Changed&&update.Damage is null)s.Arrange(width,height,a);
                bool retained=Draw(a,actual,s,update.Damage??default,clear);
                if(retained&&update.Damage.HasValue)partial++;else full++;
                fresh.Mount(Build(c,text));fresh.Arrange(width,height,b);Paint(b,expected,fresh,clear);
                Equal($"update {text} damage={update.Damage} retained={retained}");
                for(int j=0;j<s.Boxes.Length;j++)
                {
                    var p=s.Boxes[j];var q=fresh.Boxes[j];
                    if(p.Node.Id!=q.Node.Id||p.Bounds!=q.Bounds||p.ContentBounds!=q.ContentBounds||p.ClipBounds!=q.ClipBounds)
                        Fail($"geometry {p.Node.Id}: {p.Bounds}/{p.ContentBounds} != {q.Bounds}/{q.ContentBounds}, after {text}");
                    if(!Finite(p.Bounds)||!Finite(p.ContentBounds))Fail("nonfinite box");
                }
                // Recompose identical spec in retained scene and compare input geometry against a clean render.
                if(text.Length==1){s.Mount(Build(c,text));s.Arrange(width,height,a);Draw(a,actual,s,default,clear);Equal("recompose");}
            }
            void Equal(string phase)
            {
                if(s.Boxes.Length!=fresh.Boxes.Length)Fail("box count "+phase);
                using var ap=actual.PeekPixels();using var ep=expected.PeekPixels();var x=ap.GetPixelSpan();var y=ep.GetPixelSpan();
                int diff=0,first=-1;for(int k=0;k<x.Length;k++)if(x[k]!=y[k]){if(first<0)first=k;diff++;}
                if(diff>0)Fail($"{phase}: {diff} byte differences first={first}, pixel=({first/4%info.Width},{first/4/info.Width})");
                comparisons++;
            }
            void Fail(string msg)=>throw new Exception($"seed={seed} case={i} {c}: {msg}");
        }
        Console.WriteLine($"PASS seed={seed} cases={cases} comparisons={comparisons} partial={partial} full={full}");
    }
    internal static FluentElement Build(C c,string label)
    {
        var text=Text(label,size:c.Font,id:"label").Bg("#173D63").Color("#F0E9C8");
        if((c.Flags&1)!=0)text.Width(c.LabelWidth);
        if((c.Flags&2)!=0)text.Height(c.LabelHeight);
        if((c.Flags&4)!=0)text.Wrap();else if((c.Flags&8)!=0)text.Ellipsis();
        if((c.Flags&16)!=0)text.BorderRadius(c.Radius/2).Border("#DD7790",1);
        if((c.Flags&32)!=0)text.Margin(c.Margin);
        if((c.Flags&64)!=0)text.TextAlign(TextAlignment.Center).Pad(c.Pad/2);
        var neighbor=Panel("neighbor").Size(c.NeighborWidth,c.NeighborHeight).Bg("#32A784").BorderRadius(c.Radius/3);
        var root=Panel("root").Size(c.Width,c.Height).Pad(c.Pad).Gap(c.Gap).Bg("#202B39").BorderRadius(c.Radius);
        switch(c.Mode){case 0:root.VStack();break;case 1:root.HStack();break;case 2:root.Grid("*,*",gap:c.Gap);break;default:root.Overlay();neighbor.HAlign(Align.End).VAlign(Align.End);break;}
        root.Child(text,neighbor);return root;
    }
    private static bool Finite(UiRect r)=>float.IsFinite(r.X)&&float.IsFinite(r.Y)&&float.IsFinite(r.Width)&&float.IsFinite(r.Height)&&r.Width>=0&&r.Height>=0;
    private static bool Draw(SkiaRenderer r,SKSurface surface,RenderScene scene,UiRect damage,SKColor clear){if(r.TryDrawUpdated(surface.Canvas,scene,damage,clear,out _))return true;Paint(r,surface,scene,clear);return false;}
    private static void Paint(SkiaRenderer r,SKSurface surface,RenderScene scene,SKColor clear){surface.Canvas.Clear(clear);r.Draw(surface.Canvas,scene);}
}
