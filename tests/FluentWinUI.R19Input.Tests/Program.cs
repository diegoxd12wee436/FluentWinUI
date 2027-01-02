using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

int passed = 0, failed = 0;
void Run(string name, Action check)
{
    try { check(); Console.WriteLine("PASS " + name); passed++; }
    catch (Exception ex) { Console.WriteLine("FAIL " + name + ": " + ex); failed++; }
}
static void Need(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}
static RenderNode Node(RenderScene scene, string id) =>
    scene.Boxes.ToArray().Single(b => b.Node.Id == id).Node;
static bool FocusLive(RenderScene scene) =>
    scene.Focused is null || scene.Boxes.ToArray().Any(b => b.Node == scene.Focused);

Run("Enabled predicate may recompose and arrange during RefreshEnabled", () =>
{
    var s = new RenderScene();
    bool armed = false;
    s.Mount(Button("old").Enabled(() =>
    {
        if (!armed) return true;
        armed = false;
        s.Mount(Button("replacement"));
        s.Arrange(200, 100);
        return false;
    }));
    s.Arrange(200, 100);
    armed = true;
    s.RefreshEnabled();
    Need(s.Boxes.Length == 1 && Node(s, "replacement") is { } replacement &&
        s.IsEnabled(replacement) && s.FocusNode(replacement), "new scene must outlive predicate without stale slot or state");
});
Run("Enabled predicate can reenter refresh once; outer refresh owns sampling", () =>
{
    var s = new RenderScene(); bool armed = false, enabled = true; int notifications = 0;
    s.Mount(Button("btn").Enabled(() =>
    {
        if (armed) { armed = false; s.RefreshEnabled(); }
        return enabled;
    }));
    s.Arrange(200, 100);
    s.EnabledStateChanged += (_, _) => notifications++;
    enabled = false; armed = true;
    Need(s.RefreshEnabled() && notifications == 1 && !s.IsEnabled(Node(s, "btn")), "disable once");
    enabled = true;
    Need(s.RefreshEnabled() && notifications == 2 && s.IsEnabled(Node(s, "btn")), "reenable once");
    Need(!s.RefreshEnabled() && notifications == 2, "unchanged refresh");
});
Run("Enabled callback from popup dismissal is still synchronous", () =>
{
    var s = new RenderScene(); bool enabled = true; int selections = 0;
    s.Mount(Dropdown("menu", ["A","B"], selectionChanged: _ => selections++).Enabled(() => enabled));
    s.Arrange(200, 180); var owner = Node(s, "menu");
    s.ExpandDropdown(owner); s.Arrange(200, 180);
    s.PopupChanged += (_, _) =>
    {
        if (!s.IsPopupOpen) { enabled = false; s.RefreshEnabled(); }
    };
    s.Activate(Node(s, "option-1"));
    Need(owner.Control!.Value == 0 && selections == 0 && !s.IsEnabled(owner), "no stale dropdown commit");
});

Run("Enabled predicate exception keeps enabled map consistent and recovers", () =>
{
    var s = new RenderScene(); bool enabled = true, fail = false;
    s.Mount(VStack(Button("a").Enabled(() => enabled), Button("b").Enabled(() =>
    {
        if (fail) throw new InvalidOperationException("predicate failed");
        return true;
    })));
    s.Arrange(200,180);
    enabled = false; fail = true;
    try { s.RefreshEnabled(); throw new Exception("expected callback exception"); }
    catch (InvalidOperationException ex) when (ex.Message == "predicate failed") { }
    var a = Node(s,"a");
    Need(s.IsEnabled(a) && s.Boxes.ToArray().Single(b=>b.Node==a).IsEnabled,
        "failed sample does not partially change box flags");
    fail = false; Need(s.RefreshEnabled() && !s.IsEnabled(a), "next refresh commits");
});
Run("Enabled closes only the dropdown if a predicate also requested dismissal", () =>
{
    var s = new RenderScene(); bool armed = false;
    s.Mount(Button("outside")); s.Arrange(200,200);
    s.ShowPopup(Dropdown("menu",["A","B"]).Enabled(() =>
    {
        if (!armed) return true;
        armed = false;
        s.DismissPopup();
        return false;
    }));
    s.Arrange(200,200);
    var owner = Node(s,"menu");
    s.ExpandDropdown(owner); s.Arrange(200,200);
    armed = true; s.RefreshEnabled();
    Need(s.IsPopupOpen && !s.IsDropdownOpen(owner) && !s.IsEnabled(owner),
        "automatic dropdown cleanup must not close underlying modal");
});
Run("TabIndex predicate remounts a page during sequential focus", () =>
{
    var s = new RenderScene(); bool armed = false;
    s.Mount(VStack(Button("old").TabIndex(() =>
    {
        if (armed) { armed = false; s.Mount(Button("replacement")); s.Arrange(200, 180); }
        return 0;
    }), Button("old2")));
    s.Arrange(200, 180);
    armed = true; s.MoveFocus(false);
    Need(FocusLive(s) && s.Focused?.Id != "old", "old snapshot must not acquire focus");
    Need(s.MoveFocus(false) && s.Focused?.Id == "replacement", "next key reaches new page");
});
Run("TabIndex predicate remounts a page during spatial focus", () =>
{
    var s = new RenderScene(); bool armed = false;
    s.Mount(HStack(0, Button("start").Size(80,60), Button("old").Size(80,60).TabIndex(() =>
    {
        if (armed) { armed = false; s.Mount(Button("replacement")); s.Arrange(200,120); }
        return 0;
    })).Size(160,60));
    s.Arrange(200,120); Need(s.FocusNode(Node(s,"start")), "focus starting element");
    armed = true; s.MoveFocus(FluentKey.Right);
    Need(FocusLive(s) && s.Focused?.Id != "old", "never focus dead node");
    Need(s.MoveFocus(false) && s.Focused?.Id == "replacement", "navigation recovers");
});
Run("TabIndex predicate invalidates enabled state without arranging", () =>
{
    var s = new RenderScene(); bool enabled = true, armed = false;
    s.Mount(VStack(Button("old").Enabled(() => enabled).TabIndex(() =>
    {
        if (armed) { armed = false; enabled = false; s.RefreshEnabled(); }
        return 0;
    }), Button("live")));
    s.Arrange(200,180); armed = true;
    s.MoveFocus(false);
    Need(s.Focused is null || s.IsEnabled(s.Focused), "disabled target cannot take focus");
    s.ClearFocus(); Need(s.MoveFocus(false) && s.Focused?.Id == "live", "enabled target remains navigable");
});
Run("TabIndex predicate explicit focus changes win; nested navigation does not recurse", () =>
{
    var s = new RenderScene(); bool armed = false; int calls = 0;
    s.Mount(VStack(Button("old").TabIndex(() =>
    {
        calls++;
        if (armed) { armed = false; s.MoveFocus(false); s.FocusNode(Node(s, "live")); }
        return 0;
    }), Button("live")));
    s.Arrange(200,180); armed = true; s.MoveFocus(false);
    Need(s.Focused?.Id == "live" && calls == 1, "later explicit focus wins without recursive sampling");
});
Run("ordinary dynamic and static TabIndex ordering", () =>
{
    var s = new RenderScene(); int index = 2;
    s.Mount(VStack(Button("dynamic").TabIndex(() => index), Button("first").TabIndex(0), Button("middle").TabIndex(1)));
    s.Arrange(200,200);
    foreach (var id in new[]{"first","middle","dynamic"})
        Need(s.MoveFocus(false) && s.Focused?.Id == id, "initial order: " + id);
    s.ClearFocus(); index = -1;
    Need(s.MoveFocus(false) && s.Focused?.Id == "first" && s.MoveFocus(false) && s.Focused?.Id == "middle" &&
        !s.MoveFocus(false), "dynamic negative omits stop");
});
Run("modal drag Escape cancels first, later Escape dismisses modal", () =>
{
    var s = new RenderScene(); int cancels = 0, drops = 0;
    s.Mount(Button("outer")); s.Arrange(240,140); s.FocusNode(Node(s,"outer"));
    s.ShowPopup(HStack("modal",0,Panel("source").Size(80,60).DragSource(7,onCancel:()=>cancels++),
        Panel("target").Size(80,60).DropTarget<int>(_=>drops++)).Size(160,60));
    s.Arrange(240,140); s.FocusNode(Node(s,"source"));
    Need(s.Navigate(FluentKey.Space) != NavigationResult.None && s.IsDragging, "pickup through host route");
    Need(s.MoveFocus(false) && s.Focused?.Id == "target", "Tab target");
    s.Navigate(FluentKey.Escape);
    Need(!s.IsDragging && s.IsPopupOpen && s.Focused?.Id == "source" && cancels==1 && drops==0, "drag cancelled; modal survives, source restored");
    s.Navigate(FluentKey.Escape, repeat:true);
    Need(s.IsPopupOpen, "repeat cannot dismiss modal");
    Need(s.Navigate(FluentKey.Escape)==NavigationResult.Popup && !s.IsPopupOpen && s.Focused?.Id=="outer" && cancels==1,
        "separate Escape dismisses modal and restores outer focus");
});
Run("heated input paths allocate no managed bytes", () =>
{
    var s = new RenderScene(); bool enabled = true; int index = 2;
    s.Mount(VStack(Button("a").Enabled(()=>enabled), Button("b").TabIndex(()=>index)));
    s.Arrange(200,180);
    for(int i=0;i<512;i++) { s.RefreshEnabled(); s.MoveFocus(false); s.MoveFocus(true); }
    long before = GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<1024;i++) { s.RefreshEnabled(); s.MoveFocus(false); s.MoveFocus(true); }
    long bytes = GC.GetAllocatedBytesForCurrentThread()-before;
    Console.WriteLine($"1024 warm refresh + Tab pairs: {bytes} B");
    Need(bytes == 0, "warm paths must not allocate");
});
Console.WriteLine($"R19Input: {passed} passed, {failed} failed");
return failed==0 ? 0 : 1;
