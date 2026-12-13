using FluentWinUI.Core;
using FluentWinUI.Skia;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckResponsiveLayout(SkiaRenderer renderer)
    {
        CheckContainerVisibility(renderer);
        CheckLayoutVariants(renderer);
        CheckCanteraBreakpoints(renderer);
        Console.WriteLine("Container visibility, responsive layout variants and headless Cantera breakpoints passed.");
    }

    private static void CheckContainerVisibility(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        double observedWidth = -1;
        int calls = 0;
        FluentElement.Panel("container").Width(300).Padding(10).Grid("60, *", gap: 0).Child(
            FluentElement.Button("narrow-cell").Height(28).VAlign(Align.Center).VisibleWhen(width =>
            {
                observedWidth = width;
                calls++;
                return width >= 280;
            }),
            FluentElement.Button("absent").Height(48).VisibleWhen(width => width >= 300),
            FluentElement.Panel("shown").Height(50)).Apply(scene);

        scene.Arrange(1200, 250, renderer);
        var item = FindBox(scene, "narrow-cell");
        Require(observedWidth == 280 && calls == 1 && item.Bounds.Width == 60,
            "Measurement and arrangement share one condition result based on the parent width, even in a narrow cell.");
        Require(!HasBox(scene, "absent") && FindBox(scene, "shown").Bounds.Y < item.Bounds.Bottom,
            "A collapsed responsive element releases its grid placement.");
        scene.Arrange(290, 250, renderer);
        Require(!HasBox(scene, "narrow-cell") && observedWidth == 222 && calls == 2,
            "The condition sees the reduced parent content width after padding.");
    }

    private static void CheckLayoutVariants(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        int configured = 0;
        FluentElement.Panel("variants").Padding(10).Grid("*, *", gap: 5)
            .When(width => width < 300, layout => { configured++; layout.VStack(9); })
            .When(width => width >= 400, layout => layout.Grid("90, *"))
            .When(width => width >= 400, layout => layout.Gap(12))
            .Child(
                FluentElement.Button("first-variant").Height(28).VAlign(Align.Center),
                FluentElement.Button("second-variant").Height(32).VAlign(Align.Center)).Apply(scene);

        scene.Arrange(520, 200, renderer);
        var first = FindBox(scene, "first-variant");
        var second = FindBox(scene, "second-variant");
        Require(first.Bounds.Width == 90 && second.Bounds.X == first.Bounds.Right + 12,
            "Matching rules apply in order and can select fixed and proportional columns.");
        Require(scene.FocusNode(second.Node), "The second responsive button can receive focus.");
        scene.Arrange(400, 200, renderer);
        Require(FindBox(scene, "first-variant").Bounds.Width > 150 && FindBox(scene, "second-variant").Bounds.X >
            FindBox(scene, "first-variant").Bounds.Right,
            "The default grid resumes between breakpoints.");

        scene.Arrange(350, 200, renderer);
        var stackedFirst = FindBox(scene, "first-variant");
        var stackedSecond = FindBox(scene, "second-variant");
        Require(stackedSecond.Bounds.X == stackedFirst.Bounds.X && stackedSecond.Bounds.Y == stackedFirst.Bounds.Bottom + 9,
            "Below 300 content DIPs the layout switches to a vertical stack.");
        Require(configured == 1 && ReferenceEquals(second.Node, stackedSecond.Node) && scene.Focused == second.Node,
            "Changing widths neither rebuilds nodes nor discards focus.");
    }

    private static void CheckCanteraBreakpoints(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        CanteraLayout().Apply(scene);

        scene.Arrange(569, 700, renderer);
        Require(!HasBox(scene, "expedition-status") && !HasBox(scene, "pilot-card"),
            "Cantera's compact layout hides both secondary regions.");
        scene.Arrange(570, 700, renderer);
        Require(HasBox(scene, "expedition-status") && !HasBox(scene, "pilot-card"),
            "The expedition status returns at 414 DIPs of header content.");
        scene.Arrange(849, 700, renderer);
        var compactFeature = FindBox(scene, "copper-pass");
        Require(!HasBox(scene, "pilot-card") && compactFeature.Bounds.Width == 693,
            "The compact hero fills the available width below the profile breakpoint.");
        scene.Arrange(850, 700, renderer);
        var wideFeature = FindBox(scene, "copper-pass");
        var profile = FindBox(scene, "pilot-card");
        Require(profile.Bounds.Width == 196 && profile.Bounds.X - wideFeature.Bounds.Right == 13 &&
            ReferenceEquals(wideFeature.Node, compactFeature.Node),
            "At 694 DIPs the same hero is placed beside the profile and its margin.");

        var embedded = new RenderScene();
        FluentElement.Panel("embedded").Width(600).Child(CanteraLayout()).Apply(embedded);
        embedded.Arrange(1200, 700, renderer);
        Require(HasBox(embedded, "expedition-status") && !HasBox(embedded, "pilot-card"),
            "A narrow Cantera container keeps its compact layout inside a wide window.");

        static FluentElement CanteraLayout() => LauncherLayout.Create(
            FluentElement.Panel("navigation").Size(70, 527),
            FluentElement.Design("brand").Text("CANTERA").Height(40),
            FluentElement.Design("expedition-status").Height(40),
            FluentElement.Panel("copper-pass").Height(250),
            FluentElement.Panel("pilot-card").Size(196, 250),
            FluentElement.Panel("journal").Height(164),
            FluentElement.Design("session-note").Height(23));
    }

    private static bool HasBox(RenderScene scene, string id)
    {
        foreach (ref readonly var box in scene.Boxes)
            if (box.Node.Id == id)
                return true;
        return false;
    }
}
