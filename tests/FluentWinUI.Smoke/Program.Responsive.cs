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
        CheckCanteraCompactHeight(renderer);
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
        Require(!HasBox(scene, "narrow-cell") && observedWidth == 270 && calls == 2,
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

        scene.Arrange(302, 200, renderer);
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
        int profileOpens = 0;
        CanteraLayout().Apply(scene);

        foreach (var width in new[] { 413, 414, 415, 693, 694, 695 })
        {
            scene.Arrange(width + 108, 700, renderer);
            Require(HasBox(scene, "expedition-status") == (width >= 414) &&
                HasBox(scene, "pilot-card") == (width >= 694), "Cantera uses the inner width at each breakpoint.");
        }
        var alternatives = new RenderScene();
        alternatives.Mount(FluentElement.Panel().VStack().Child(
            FluentElement.Panel("compact").ShowBelow(400), FluentElement.Panel("full").ShowFrom(400)));
        foreach (int width in new[] { 399, 400, 401, 399 })
        {
            alternatives.ArrangeBackground(width, 200, renderer);
            Require(HasBox(alternatives, "compact") == (width < 400) &&
                HasBox(alternatives, "full") == (width >= 400), "Complementary width rules must not overlap.");
        }

        scene.Arrange(521, 700, renderer);
        Require(!HasBox(scene, "expedition-status") && !HasBox(scene, "pilot-card"),
            "Cantera's compact layout hides both secondary regions.");
        scene.Arrange(522, 700, renderer);
        Require(HasBox(scene, "expedition-status") && !HasBox(scene, "pilot-card"),
            "The expedition status returns at 414 DIPs of header content.");
        scene.Arrange(801, 700, renderer);
        var compactFeature = FindBox(scene, "copper-pass");
        Require(!HasBox(scene, "pilot-card") && compactFeature.Bounds.Width == 693,
            "The compact hero fills the available width below the profile breakpoint.");
        scene.Arrange(802, 700, renderer);
        var wideFeature = FindBox(scene, "copper-pass");
        var profile = FindBox(scene, "pilot-card");
        Require(profile.Bounds.Width == 196 && profile.Bounds.X - wideFeature.Bounds.Right == 13 &&
            ReferenceEquals(wideFeature.Node, compactFeature.Node),
            "At 694 DIPs the same hero is placed beside the profile and its margin.");

        var profileButton = FindBox(scene, "open-profile").Node;
        Require(scene.FocusNode(profileButton), "The wide layout can focus the profile card action.");
        scene.Arrange(801, 700, renderer);
        Require(scene.Focused is null && !HasBox(scene, "open-profile") && !scene.Activate(profileButton),
            "When the focused profile card collapses, its action leaves the focus and activation paths.");
        Require(scene.MoveFocus(reverse: false) && scene.Focused?.Id == "Jugar" &&
            scene.MoveFocus(reverse: false) && scene.Focused?.Id == "Bitácora" &&
            scene.MoveFocus(reverse: false) && scene.Focused?.Id == "Perfil",
            "Tab restarts at Jugar and reaches the sidebar profile in the compact layout.");
        var sidebarProfile = FindBox(scene, "Perfil").Node;
        Require(scene.Activate(sidebarProfile) && profileOpens == 1, "The sidebar profile action remains available.");

        scene.Arrange(802, 700, renderer);
        Require(scene.Focused == sidebarProfile && FindBox(scene, "open-profile").Node == profileButton &&
            scene.MoveFocus(reverse: false) && scene.Focused?.Id == "Ajustes" &&
            scene.MoveFocus(reverse: false) && scene.Focused?.Id == "prepare" &&
            scene.MoveFocus(reverse: false) && scene.Focused == profileButton &&
            scene.Activate(profileButton) && profileOpens == 2,
            "Widening keeps focus on the sidebar until Tab reaches the restored profile card action.");
        Console.WriteLine("Cantera profile focus, keyboard fallback and restoration at the breakpoint passed.");

        var embedded = new RenderScene();
        FluentElement.Panel("embedded").Width(600).Child(CanteraLayout()).Apply(embedded);
        embedded.Arrange(1200, 700, renderer);
        Require(HasBox(embedded, "expedition-status") && !HasBox(embedded, "pilot-card"),
            "A narrow Cantera container keeps its compact layout inside a wide window.");

        FluentElement CanteraLayout() => LauncherLayout.Create(
            FluentElement.Panel("navigation").Size(70, 527).Child(
                FluentElement.Button("Jugar"),
                FluentElement.Button("Bitácora"),
                FluentElement.Button("Perfil").OnClick(OpenProfile),
                FluentElement.Button("Ajustes")),
            FluentElement.Design("brand").Text("CANTERA").Height(40),
            FluentElement.Design("expedition-status").Height(40),
            FluentElement.Panel("copper-pass").Height(250).Child(FluentElement.Button("prepare")),
            FluentElement.Panel("pilot-card").Size(196, 250).Child(
                FluentElement.Button("open-profile").OnClick(OpenProfile)),
            FluentElement.Panel("journal").Height(164),
            FluentElement.Design("session-note").Height(23));

        void OpenProfile() => profileOpens++;
    }

    private static bool HasBox(RenderScene scene, string id)
    {
        foreach (ref readonly var box in scene.Boxes)
            if (box.Node.Id == id)
                return true;
        return false;
    }

    private static void CheckCanteraCompactHeight(SkiaRenderer renderer)
    {
        const int windowWidth = 960;
        const int contentHeight = 485;
        var scene = new RenderScene();
        LauncherLayout.Create(
            FluentElement.Panel("navigation").VStack().Size(70, 527).Padding(9).Child(
                FluentElement.Button("play").Text("Jugar").Height(55),
                FluentElement.Spacer("space"),
                FluentElement.Button("settings-icon").AutomationName("Ajustes").Height(55)),
            FluentElement.Design("brand").Height(40),
            FluentElement.Design("status").Height(40),
            FluentElement.Panel("feature").Height(250),
            FluentElement.Panel("profile").Size(196, 250),
            FluentElement.Panel("journal").VStack(8).Child(
                FluentElement.Design("journal-title").Height(28),
                FluentElement.Button("journal-entry").Text("Señales del abismo").Height(164)),
            FluentElement.Design("note").Height(23)).Apply(scene);

        scene.Arrange(windowWidth, contentHeight, renderer);
        var settings = FindBox(scene, "settings-icon").Node;
        Require(settings.AutomationName == "Ajustes" && settings.Text.Length == 0,
            "An icon button can have an automation name without visible text.");
        var play = FindBox(scene, "play").Node;
        var viewport = scene.ScrollViewports[0];
        Require(viewport.MaximumOffset > 0 && scene.FocusNode(play) && scene.ScrollFocusedPage(forward: true),
            "At the logical height of a Full HD display at 200%, Cantera can page to the clipped content from the keyboard.");

        scene.Arrange(windowWidth, contentHeight, renderer);
        bool reachedSettings = scene.MoveFocus(reverse: false) &&
            (scene.Focused == settings || (scene.Focused == play && scene.MoveFocus(reverse: false) && scene.Focused == settings));
        Require(reachedSettings,
            "Tab can reach settings once the compact Cantera viewport has scrolled.");
        var entry = FindBox(scene, "journal-entry");
        Require(scene.MoveFocus(reverse: false) && scene.Focused == entry.Node && entry.Bounds.Bottom <= contentHeight,
            "Tab can reach the fully visible journal entry after paging.");
        scene.Arrange(windowWidth, 652, renderer);
        Require(scene.ScrollViewports[0].Offset == 0 && scene.Focused == entry.Node,
            "Restoring window height resets the scroll offset and retains the journal focus.");
    }
}
