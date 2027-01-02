using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    // Reproduces a projected popup that previously painted no background,
    // left its children unprojected, and suppressed hover while modal.
    private static void CheckReviewProjectedPopups()
    {
        CheckR11PopupReentry();
        var clock = new TestClock();
        using var renderer = new SkiaRenderer();
        int comparisons = 0;
        foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            const int width = 320, height = 240;
            using var bitmap = new SKBitmap((int)(width * dpi), (int)(height * dpi));
            using var canvas = new SKCanvas(bitmap);
            canvas.Scale(dpi);
            var scene = new RenderScene(clock);
            int underlyingClicks = 0, popupClicks = 0;
            scene.Mount(Panel("root").Bg("#111111").Child(
                Button("Open",()=>underlyingClicks++,id:"open").Rotate(y:8)));
            scene.Arrange(width,height,renderer);
            var opener = FindBox(scene,"open").Node;
            Require(scene.FocusNode(opener), "Base projected opener initially focusable.");
            scene.ShowPopup(Panel("popup").Size(140,100).Bg("#FF0000").Rotate(y:30)
                .RotateOnHover(x:10,y:10).Overlay().Child(
                    Button("Close",()=>popupClicks++,id:"popup-action").Size(96,44).Center().Depth(5),
                    Panel("stripe").Size(30,16).Place(left:10,top:8).Bg("#00FF00").Depth(2)));
            scene.Arrange(width,height,renderer);
            var popup = FindBox(scene,"popup");
            var action = FindBox(scene,"popup-action");
            Require(popup.Node.HasProjection && popup.Node.IsPlaneVisible && action.Node.HasProjection &&
                action.Node.IsPlaneVisible && scene.Focused == action.Node && !scene.Activate(opener),
                "Projected modal subtree registers every plane and captures focus.");
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas,scene);
            int red = bitmap.Pixels.Count(p=>p.Red>245 && p.Green<10 && p.Blue<10);
            int green = bitmap.Pixels.Count(p=>p.Green>245 && p.Red<10);
            Require(red>100 && green>25 && canvas.SaveCount==1,
                "Projected popup paints red parent and green child, preserves canvas state.");
            var (u,v) = Center(action);
            Require(action.Node.TryProject(u,v,out float x,out float y), "Project popup hit center.");
            var before = popup.Node.ProjectedBounds;
            scene.MovePointer(x,y);
            clock.Advance(330);
            scene.AdvanceAnimations();
            Require(popup.Node.ProjectedBounds != before, "Hover on topmost modal animates tilt.");
            Require(action.Node.TryProject(u,v,out x,out y) && scene.PressPointer(x,y), "Projected button press.");
            scene.ReleasePointer(x,y)?.Invoke();
            Require(popupClicks == 1 && underlyingClicks==0, "Only projected modal action fires.");
            scene.ShowPopup(Panel("inner").Size(80,58).Rotate(y:15).Bg("#3355FF")
                .Child(Button("Nested",id:"nested").Size(80,44)), action.Node);
            scene.Arrange(width,height,renderer);
            var nested = FindBox(scene,"nested").Node;
            Require(nested.HasProjection && nested.IsPlaneVisible && scene.Focused==nested &&
                !scene.FocusNode(action.Node), "Nested projected popup uses projected anchor and exclusive focus.");
            Require(scene.DismissPopup() && scene.Focused == action.Node,
                "Nested dismissal restores projected opener before relayout.");
            renderer.Draw(canvas,scene);
            Require(scene.Boxes.ToArray().All(b=>b.Node.Id!="nested"),
                "Nested projected groups retired immediately.");
            Require(scene.DismissPopup() && scene.Focused==opener && !scene.IsPopupOpen,
                "Outer projected dismissal restores original opener.");
            clock.Advance(500);
            scene.AdvanceAnimations();
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas,scene);
            Require(scene.Boxes.ToArray().All(b=>b.Node.Id is not ("popup" or "stripe" or "popup-action")),
                "No stale modal geometry after dismissal.");
            Require(canvas.SaveCount==1,"Rendering after projected popups does not leak canvas save layers.");
            comparisons++;
        }

        var modalOnly = new RenderScene(clock);
        modalOnly.Mount(Panel("plain").Bg("#111111"));
        modalOnly.Arrange(320,240,renderer);
        modalOnly.ShowPopup(Panel("animated-popup").Size(140,100).Bg("#FF0000")
            .Rotate(y:Motion.Loop(0,360,2)));
        modalOnly.Arrange(320,240,renderer);
        Require(modalOnly.HasActiveAnimations,"Visible rotating popup schedules animations.");
        Require(modalOnly.DismissPopup(),"Dismiss lone plane group.");
        clock.Advance(1000);
        modalOnly.AdvanceAnimations();
        Require(!modalOnly.HasActiveAnimations,"Dismissed lone popup does not keep its clock alive.");
        modalOnly.ShowPopup(Panel("editor-popup").Size(180,100).Rotate(y:20)
            .Child(TextBox("native","Name")));
        modalOnly.Arrange(320,240,renderer);
        Require(modalOnly.FlattenedEditorGroups==1 && !FindBox(modalOnly,"native").Node.HasProjection,
            "Native editor projection fallback also applies within popups.");
        Require(modalOnly.DismissPopup() && modalOnly.FlattenedEditorGroups==0,"Flattened editor groups retire.");
        Console.WriteLine($"Projected modal popup regressions: {comparisons} DPI, nested/modal hover/inverse hit/paint and dismiss; native editor fallback.");
    }
}
