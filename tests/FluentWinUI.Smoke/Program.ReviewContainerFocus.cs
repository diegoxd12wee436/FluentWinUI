using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckContainerFocusOverlay()
    {
        const int width = 260, height = 220;
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            var scene = new RenderScene { Palette = FluentPalette.Light };
            using var renderer = new SkiaRenderer();
            using var surface = SKSurface.Create(new SKImageInfo((int)(width*scale), (int)(height*scale)));
            surface.Canvas.Scale(scale);
            var focus = scene.Palette[ThemeColor.Focus];
            var ink = new SKColor(focus.Red, focus.Green, focus.Blue, focus.Alpha);
            int clicks = 0;
            static FluentElement Row(string color) => Button("row").Font("Segoe UI",15)
                .TextAlign(TextAlignment.Left).TextColor("#202020").Background(color);
            scene.Mount(VirtualTextList("activity",100000,38,i => $"Elemento {i+1:D6}",
                Row("#FFFFFF"), Row("#F2F2F2"), onClick: _ => clicks++).Margin(24).Height(160));
            scene.Arrange(width,height,renderer);
            var owner = scene.ScrollViewports[0].Node;
            scene.ScrollTo(owner,104*38);
            scene.Arrange(width,height,renderer);
            Require(scene.FocusNode(owner), "scroll keyboard focus");
            SKBitmap Paint()
            {
                surface.Canvas.Clear(new SKColor(248,248,248));
                renderer.Draw(surface.Canvas,scene);
                using var image = surface.Snapshot();
                return SKBitmap.FromImage(image);
            }

            var bounds = scene.ScrollViewports[0].Bounds;
            using (var image = Paint())
            {
                int x = (int)Math.Round(bounds.X*scale+scale/2);
                for(int y=(int)Math.Ceiling((bounds.Y+10)*scale); y<(int)((bounds.Bottom-10)*scale); y++)
                    Require(image.GetPixel(x,y)==ink, $"continuous container focus outline {scale}/{y}");
            }
            scene.SetFocusIndicatorVisible(false);
            using (var image = Paint()) Require(!image.Pixels.Contains(ink), "mouse hides list focus");
            float cx=bounds.X+30,cy=bounds.Y+19;
            Require(scene.PressPointer(cx,cy), "row click captured");
            scene.ReleasePointer(cx,cy)?.Invoke();
            Require(clicks==1 && scene.VisibleFocus is null, "row activation and modality unchanged");

            // The final descendant's opacity layer must be restored before the
            // owner's outline, while the owner's own opacity must still apply.
            foreach(double opacity in new[]{1d,.5d})
            {
                var group = Button("layerOwner").Size(140,80).Place(left:30,top:40).BorderRadius(0)
                    .Background("#EEEEEE").Opacity(opacity).Overlay()
                    .Child(Panel("layerChild").Size(140,80).Background("#AAAAAA").Opacity(.2));
                scene.Mount(Panel("root").Overlay().Child(group));
                scene.Arrange(width,height,renderer);
                var node=FindBox(scene,"layerOwner").Node;
                Require(scene.FocusNode(node), "layer owner focusable");
                var b=FindBox(scene,"layerOwner").Bounds;
                using var image=Paint();
                var pixel=image.GetPixel((int)Math.Round((b.Right-1)*scale),(int)((b.Y+35)*scale));
                int Blend(byte channel) => (int)Math.Round(channel*opacity+248*(1-opacity));
                Require(Math.Abs(pixel.Red-Blend(ink.Red))<=2 &&
                    Math.Abs(pixel.Green-Blend(ink.Green))<=2 &&
                    Math.Abs(pixel.Blue-Blend(ink.Blue))<=2,
                    $"focus owner opacity {opacity}/{scale}: {pixel}");
            }

            foreach(bool projected in new[]{false,true})
            foreach(bool preserve in new[]{false,true})
            {
                using var fast = new SkiaRenderer();
                using var actual = SKSurface.Create(new SKImageInfo((int)(width*scale),(int)(height*scale)));
                actual.Canvas.Scale(scale);
                var group = Button("group").Size(140,80).Place(left:30,top:40).BorderRadius(0)
                    .Background("#EEEEEE").Overlay().Child(Panel("opaque").Size(140,80).Background("#EEEEEE"));
                // A distinct later sibling must occlude the focus ring exactly like the owner.
                if(projected) group.Rotate(x:14,y:18).Perspective(650);
                scene.Mount(Panel("root").Overlay().Child(group,
                    Panel("cover").Size(50,28).Place(left:20,top:66).Background("#FF3300")));
                scene.Arrange(width,height,renderer);
                var node = FindBox(scene,"group").Node;
                Require(scene.FocusNode(node), "partially occluded group focus");
                var box=FindBox(scene,"group").Bounds;
                Require(node.TryProject(box.Right-0.8f,box.Y+20,out float px,out float py),
                    "right edge projects");
                using (var image = Paint())
                {
                    int near = 0;
                    for(int y=Math.Max(0,(int)(py*scale)-2);y<=Math.Min(image.Height-1,(int)(py*scale)+2);y++)
                    for(int x=Math.Max(0,(int)(px*scale)-2);x<=Math.Min(image.Width-1,(int)(px*scale)+2);x++)
                        if(image.GetPixel(x,y)==ink) near++;
                    Require(near>0, $"opaque child cannot paint over owner focus {projected}/{scale}");
                    Require(image.GetPixel((int)(40*scale),(int)(80*scale))==new SKColor(255,51,0),
                        "later sibling remains on top");
                }
                void Match(string stage)
                {
                    Require(fast.TryDrawUpdated(actual.Canvas,scene,default,new SKColor(248,248,248),out _,null,preserve),
                        $"container focus retained eligibility {stage}");
                    using var expected=Paint();using var a=actual.PeekPixels();using var b=expected.PeekPixels();
                    Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),
                        $"container focus retained/full {projected}/{preserve}/{scale}/{stage}");
                }
                Match("focused");
                scene.SetFocusIndicatorVisible(false);
                Match("pointer modality");
                scene.SetFocusIndicatorVisible(true);
                Match("keyboard modality");
            }
        }
        Console.WriteLine("Container focus: continuous list outlines at four DPIs; mouse/row click and 16 retained/full overlapping-group cases.");
    }
}
