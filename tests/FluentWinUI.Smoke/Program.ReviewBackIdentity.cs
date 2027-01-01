using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckReviewBackIdentity()
    {
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        scene.PaintMotionEnabled = false;

        FluentElement View(string? frontId = null, int extra = 0) =>
            Panel("flip").Size(120,100).Child(Text("Front",id:frontId))
                .Back(Text("Back")).Child(Enumerable.Range(0,extra)
                    .Select(i=>Text($"Extra {i}",id:$"extra{i}")).ToArray()).FlipOnClick();

        void Mount(FluentElement view) { scene.Mount(view); scene.Arrange(320,200,renderer); }
        string BackId() => scene.Boxes.ToArray().Single(b=>b.Node.Text=="Back").Node.Id;

        Mount(View());
        var backId = BackId();
        Require(scene.Boxes.ToArray().Select(b=>b.Node.Id).Distinct().Count()==scene.Boxes.Length,
            "Anonymous front and back must have unique sibling identities.");
        Mount(View("front",50));
        Require(BackId()==backId,"Anonymous back must retain its identity when front order/count changes.");
        Mount(View("front"));
        Require(BackId()==backId,"Anonymous back identity survives removing front children.");

        var face=Text("Back");
        var reusable=Panel("flip").Size(120,100).Back(face).FlipOnClick().Child(Text("Front"));
        Mount(reusable);
        var second=new RenderScene();
        second.Mount(reusable); second.Arrange(320,200,renderer);
        Require(second.Boxes.ToArray().Single(b=>b.Node.Text=="Back").Node.Id==backId,
            "Back builder is reusable across independent scenes.");
        var standalone=new RenderScene();
        face.Apply(standalone); standalone.Arrange(320,200,renderer);
        Require(standalone.Boxes[0].Node.Id=="@auto:0","Back capture must not mutate the original builder.");
        Require(scene.Activate(scene.Boxes[0].Node),"Flip remains actionable.");
        Require(scene.Boxes.ToArray().Single(b=>b.Node.Text=="Back").Node.IsPlaneVisible,"Back paints after flipping.");
        Require(!second.Boxes.ToArray().Single(b=>b.Node.Text=="Back").Node.IsPlaneVisible,"Flip state is independent per scene.");
        Mount(Panel("flip").Size(120,100).FlipOnClick().Back(Text("Back",id:"back")).Child(Text("Front",id:"front")));
        Require(BackId()=="back","Explicit back identity is preserved and fluent order remains valid.");

        void Reject(FluentElement root,string message)
        {
            try { scene.Mount(root); }
            catch(InvalidOperationException error) { Require(error.Message.Contains(message,StringComparison.OrdinalIgnoreCase),error.Message); return; }
            throw new InvalidOperationException("Expected invalid composition.");
        }

        Reject(Panel().Child(Text("Front",id:"duplicate")).Back(Text("Back",id:"duplicate")),"distinct ID");
        Reject(Panel().Back(Text("Back",id:"duplicate")).Child(Text("Front",id:"duplicate")),"distinct ID");
        Reject(Panel().FlipOnClick(),"require Back");
        Reject(Panel().FlipOnHover(),"require Back");
        Reject(Panel().Flipped(),"require Back");
        Reject(Panel().Size(160,100).Scroll().Child(Panel().Height(300))
            .Back(Panel().Height(80)).Flipped(),"Scroll inside each face");
        Reject(Panel().Size(160,100).Back(Panel().Height(80)).Scroll().Flipped(),"Scroll inside each face");
        Mount(Panel("separate-faces").Size(160,100)
            .Child(Panel("front-scroll").Size(160,100).Scroll().Child(Panel().Height(300).Bg("#FF0000")))
            .Back(Panel("back-scroll").Size(160,100).Scroll().Child(Panel("blue").Height(300).Bg("#0000FF"))).Flipped());
        var rearScroll = scene.Boxes.ToArray().Single(b=>b.Node.Id=="back-scroll");
        Require(rearScroll.Node.IsPlaneVisible && rearScroll.ProjectedBounds.Height>0 &&
            scene.ScrollBy(rearScroll.ProjectedBounds.X+8,rearScroll.ProjectedBounds.Y+20,55),
            "A separately scrolling back face remains visible and scrollable.");
        scene.Arrange(320,200,renderer);
        Require(scene.ScrollViewports.ToArray().Any(v=>v.Node.Id=="back-scroll" && v.Offset>0),
            "The scroll inside the back face has its own viewport and offset.");
        Mount(Panel().Flipped(false));
        Mount(Panel("flip").Back(Text("Unused",id:"same")).Back(Text("Back",id:"valid"))
            .Child(Text("Front",id:"same")).FlipOnClick());
        Require(BackId()=="valid","Back replacement does not retain discarded face.");
        // Reordering the front must not orphan a keyed control on the back.
        FluentElement Stateful(string frontId) => Panel("stateful").Size(200,100)
            .Child(Text("Front",id:frontId)).Back(Panel().Child(Toggle("choice")))
            .FlipOnClick().Flipped();
        Mount(Stateful("a"));
        var choice = scene.Boxes.ToArray().Single(b=>b.Node.Id=="choice").Node;
        Require(scene.Activate(choice) && choice.Control?.Value==1,"Back toggle is interactive.");
        Mount(Stateful("b"));
        choice=scene.Boxes.ToArray().Single(b=>b.Node.Id=="choice").Node;
        Require(choice.IsPlaneVisible && choice.Control?.Value==1,"Back state survives changed front identity.");
        Console.WriteLine("PASS Review Back identities, recomposition, template reuse, 50 children, flip guards and order.");
    }
}
