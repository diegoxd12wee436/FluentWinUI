using System.Collections;
using System.Reflection;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckAuditRegressions()
    {
        CheckPopupLifetime();
        CheckMountedIdentity();
        CheckSemanticText();
        CheckSiblingIndex();
        CheckTypedAuditChains();
        CheckInvalidatedImage();
        Console.WriteLine("Audit regressions: popup lifetime, mounted identity, accessible label metadata, typed chains, sibling IDs and image invalidation passed.");
    }

    private static void CheckPopupLifetime()
    {
        var scene = new RenderScene();
        var completion = new TaskCompletionSource<bool>();
        int starts = 0, cancellations = 0;
        CancellationToken token = default;
        Task Activate(CancellationToken cancellation)
        {
            starts++;
            token = cancellation;
            cancellation.Register(() => cancellations++);
            return completion.Task;
        }
        var field = typeof(RenderScene).GetField("_virtualLists", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var lists = (IDictionary)field.GetValue(scene)!;
        for (int i = 0; i < 100; i++)
        {
            scene.ShowPopup(VirtualList("list", 40, 20, n => Button($"item-{n}").OnClickAsync(Activate)).Width(180).Height(120));
            scene.Arrange(400, 300);
            if (i == 0) Require(scene.Activate(FindBox(scene, "item-0").Node), "Activate realized popup row.");
            Require(scene.DismissPopup(), "Close popup.");
            scene.Arrange(400, 300);
            Require(lists.Count == 0 && scene.ScrollViewports.IsEmpty, "Closing a popup forgets all its materialized list state.");
        }
        Require(starts == 1 && cancellations == 1 && token.IsCancellationRequested, "Closing a popup cancels row work immediately.");
        completion.TrySetResult(true);

        scene.Mount(VirtualList("outer", 100, 80, n => Panel($"outer-{n}")
            .Height(80).Child(VirtualList($"inner-{n}", 40, 20, j => Button($"inner-{n}-{j}")).Height(70)))
            .Width(180).Height(80));
        scene.Arrange(400, 300);
        var owner = FindBox(scene, "outer").Node;
        int count = lists.Count;
        for (int i = 1; i < 30; i++)
        {
            scene.ScrollTo(owner, 160d * i);
            scene.Arrange(400, 300);
            Require(lists.Count <= count + 2, "Evicting outer rows must also forget nested lists.");
        }
        scene.Unmount();
    }

    private static void CheckMountedIdentity()
    {
        var source = new State<string>("Shared");
        var externalScroll = new ScrollPosition();
        var design = Panel("root").VStack().Child(
            Text("Original", id: "label"), Text(source, "bound"), Toggle("toggle"),
            RadioGroup("choices", ["A", "B"]),
            Tabs("tabs", [new("One", Text("A", "pane-a")), new("Two", Text("B", "pane-b"))]),
            Panel("scroll").Height(80).Scroll().Child(Panel("long").Height(180)),
            Panel("shared").Height(60).Scroll(externalScroll).Child(Panel("shared-child").Height(180)));
        var a = new RenderScene();
        var b = new RenderScene();
        a.Mount(design); b.Mount(design);
        a.Arrange(650, 650); b.Arrange(650, 650);
        a.UpdateText("label", "Changed");
        a.Activate(FindBox(a, "toggle").Node);
        a.Activate(FindBox(a, "option-1").Node);
        a.Activate(FindBox(a, "tab-1").Node);
        a.ScrollTo(FindBox(a, "scroll").Node, 60);
        a.ScrollTo(FindBox(a, "shared").Node, 35);
        source.Value = "Changed shared";
        a.Arrange(650, 650); b.Arrange(650, 650);
        Require(FindBox(b, "label").Node.Text == "Original" &&
            FindBox(b, "toggle").Node.Control!.Value == 0 &&
            FindBox(b, "choices").Node.SelectedRadioOption!.Id == "option-0" &&
            FindBox(b, "tabs").Node.SelectedTab!.Id == "tab-0", "Mounted text, controls and groups are isolated.");
        Require(a.Boxes.ToArray().Any(x => x.Node.Id == "pane-b") && !a.Boxes.ToArray().Any(x => x.Node.Id == "pane-a") &&
            b.Boxes.ToArray().Any(x => x.Node.Id == "pane-a") && !b.Boxes.ToArray().Any(x => x.Node.Id == "pane-b"),
            "Tab visibility follows its own selection, never the template's group.");
        Require(b.TryGetScrollViewport(FindBox(b, "scroll").Node, out var privateOffset) && privateOffset.Offset == 0,
            "An implicit ScrollPosition is private to each mount.");
        Require(b.TryGetScrollViewport(FindBox(b, "shared").Node, out var sharedOffset) && sharedOffset.Offset == 35 &&
            FindBox(a, "bound").Node.Text == "Changed shared" && FindBox(b, "bound").Node.Text == "Changed shared",
            "Explicit shared State and ScrollPosition retain their contract.");
        a.Unmount(); b.Unmount();
    }

    private static void CheckSemanticText()
    {
        var scene = new RenderScene();
        var state = new State<string>("Nombre");
        scene.Mount(VStack(Title("Cuenta", "title"), Text(state, "label"),
            Panel("decoration").Size(10), Caption("Hint", "hint").AutomationName("More detail")));
        scene.Arrange(400, 300);
        Require(FindBox(scene, "title").Node.AutomationName == "Cuenta" &&
            FindBox(scene, "label").Node.AutomationName == "Nombre" &&
            FindBox(scene, "decoration").Node.AutomationName is null &&
            FindBox(scene, "hint").Node.AutomationName == "More detail" && !scene.MoveFocus(false),
            "Text factories expose names without adding tab stops; explicit names win.");
        state.Value = "Apellido";
        scene.Arrange(400, 300);
        Require(FindBox(scene, "label").Node.AutomationName == "Apellido", "A changing label exposes its latest name.");
    }

    private static void CheckSiblingIndex()
    {
        var root = Panel("many");
        for (int i = 0; i < 100; i++) root.Child(Text("Row", id: $"row-{i}"));
        bool rejected = false;
        try { root.Child(Text("Extra", "extra"), Text("Duplicate", "row-4")); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected, "The indexed path rejects duplicates.");
        root.Child(Text("After rollback", "extra"));
        var scene = new RenderScene();
        scene.Mount(root);
        scene.Arrange(400, 3000);
        Require(scene.Boxes.Length == 102 && FindBox(scene, "extra").Node.Text == "After rollback",
            "Rollback also removes provisional identities from the sibling index.");
        for (int i = 0; i < 40; i++) Text("Old", $"old-{i}").Apply(scene);
        var replacement = new RenderScene();
        for (int i = 0; i < 40; i++) Text("New", $"new-{i}").Apply(replacement);
        scene.ReplaceComposition(replacement);
        rejected = false;
        try { Text("Duplicate", "new-3").Apply(scene); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected, "Replacing the roots invalidates their ID index.");
        Text("Old identity allowed", "old-3").Apply(scene);
    }

    private static void CheckTypedAuditChains()
    {
        static void Change(bool value) { }
        var scene = new RenderScene();
        scene.Mount(VStack(Toggle("icon").Icon("icon.svg").OnChange(Change),
            Toggle("cell").Cell(0, 1).OnChange(Change),
            Toggle("poll").PollBindings().OnChange(Change),
            Toggle("radius").BorderRadius(8).OnChange(Change)));
        scene.Arrange(420, 300);
        Require(FindBox(scene, "icon").Node.Control?.Kind == ControlKind.Toggle &&
            FindBox(scene, "cell").Node.Control?.Kind == ControlKind.Toggle, "Typed chains retain the control.");
    }

    private static void CheckInvalidatedImage()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fluent-audit-{Guid.NewGuid():N}.svg");
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(200, 200);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        scene.Mount(UI.Image(path, ImageFit.Cover, "image").Size(128).Background("#222222"));
        scene.Arrange(200, 200, renderer);
        var box = FindBox(scene, "image");
        var (x, y) = Center(box);
        SKColor Draw()
        {
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            return bitmap.GetPixel((int)x, (int)y);
        }
        void Save(string color) => File.WriteAllText(path,
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="64" viewBox="0 0 1024 64"><rect width="1024" height="64" fill="{color}"/></svg>""");
        try
        {
            Require(Draw() == new SKColor(34, 34, 34), "A missing image leaves its background.");
            Save("#FF0000");
            renderer.InvalidateImage(path);
            Require(Draw() == SKColors.Red, "Explicit invalidation retries a missing image.");
            long coverBytes = renderer.RasterImageCacheBytes;
            Require(coverBytes == 2048L * 128 * 4, "Wide SVG Cover rasterizes at the covering resolution.");
            Save("#0000FF");
            renderer.InvalidateImage(path);
            Require(renderer.RasterImageCacheBytes == 0 && Draw() == SKColors.Blue, "A changed image is decoded again.");
            Require(renderer.RasterImageCacheBytes == coverBytes, "The new cover uses the same bounded resolution.");
        }
        finally { File.Delete(path); }
    }
}
