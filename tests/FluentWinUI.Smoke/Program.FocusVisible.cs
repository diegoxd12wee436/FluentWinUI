using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;
internal static partial class Program
{
    private static void CheckFocusVisibleModality()
    {
        foreach (bool projected in new[]{false,true})
        foreach (bool preserve in new[]{false,true})
        foreach (float scale in new[]{1f,1.25f,2f})
        {
            using var fast = new SkiaRenderer();
            using var full = new SkiaRenderer();
            using var actual=SKSurface.Create(new SKImageInfo((int)(280*scale),(int)(240*scale)));
            using var expected=SKSurface.Create(new SKImageInfo((int)(280*scale),(int)(240*scale)));
            actual.Canvas.Scale(scale); expected.Canvas.Scale(scale);
            var scene=new RenderScene();
            int clicks=0,focusEvents=0;
            var button=Button("first").Size(140,70).Background("#112233").BorderRadius(0).OnClick(()=>clicks++);
            if(projected) button.Rotate(x:12,y:20).Perspective(650);
            scene.Mount(Panel("root").Margin(40).VStack(12).Child(button,
                Button("second").Size(140,70).Background("#112233").BorderRadius(0)));
            scene.Arrange(280,240,full); scene.FocusChanged+=()=>focusEvents++;
            var first=FindBox(scene,"first").Node;
            var second=FindBox(scene,"second").Node;
            var color=scene.Palette[ThemeColor.Focus];
            var focusColor=new SKColor(color.Red,color.Green,color.Blue,color.Alpha);
            void Draw(bool visible,string stage)
            {
                // Eliminate hover/press animation from the static ring differential.
                scene.LeavePointer();
                scene.FinishAnimations();
                Require(fast.TryDrawUpdated(actual.Canvas,scene,default,SKColors.White,out _,null,preserve),"retained redraw eligible");
                expected.Canvas.Clear(SKColors.White);
                full.Draw(expected.Canvas,scene);
                using var a=actual.PeekPixels();using var b=expected.PeekPixels();
                Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()),$"focus retained {projected}/{preserve}/{scale}/{stage}");
                using var snap=expected.Snapshot(); using var bmp=SKBitmap.FromImage(snap);
                int ring=0;
                foreach(var pixel in bmp.Pixels) if(pixel==focusColor)ring++;
                Require((ring>5)==visible,$"focus pixels {projected}/{preserve}/{scale}/{stage}, hits={ring}");
            }
            void PointerFirst()
            {
                var box=FindBox(scene,"first");
                var (x,y)=Center(box);
                Require(first.TryProject(x,y,out float px,out float py),"projected click coordinates");
                Require(scene.PressPointer(px,py),"real pointer capture");
                scene.ReleasePointer(px,py)?.Invoke();
            }
            Require(scene.FocusNode(first),"logical programmatic focus"); Draw(true,"programmatic");
            PointerFirst(); Require(scene.Focused==first && clicks==1 && focusEvents==1,"same node pointer preserves logical focus/events");
            Draw(false,"pointer same node");
            scene.Arrange(280,240,full);
            Draw(false,"layout keeps pointer modality");
            Require(scene.ActivateFocused(FluentKey.Enter) && clicks==2 && focusEvents==1,"keyboard same node activates");
            Draw(true,"keyboard same node");
            Require(scene.MoveFocus(false)&&scene.Focused==second,"Tab navigates"); Draw(true,"tab next");
            PointerFirst();Require(scene.Focused==first && clicks==3,"pointer reselect"); Draw(false,"pointer different");
            Require(scene.FocusNode(first) && scene.VisibleFocus==first,"programmatic same node shows indicator"); Draw(true,"programmatic again");
            scene.MovePointer(15,15); Require(scene.VisibleFocus==first,"hover does not hide indicator"); Draw(true,"hover keeps indicator");
            Require(!scene.PressPointer(15,15) && scene.Focused==first && scene.VisibleFocus is null,"background press hides only indicator"); Draw(false,"background press");
            Require(scene.MoveFocus(FluentKey.Down) && scene.VisibleFocus==second,"arrow restores indicator"); Draw(true,"arrow next");
            Require(scene.MoveFocus(true) && scene.VisibleFocus==first,"Shift+Tab restores prior focus"); Draw(true,"shift tab");
        }
        Console.WriteLine("Focus modality: 12 Raster retained/full combinations at 11 stages, logical focus/event parity.");
    }
}
