using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckElementFactories(SkiaRenderer renderer)
    {
        int saves = 0, uploads = 0;
        void Save() => saves++;
        var pending = new TaskCompletionSource();
        Task Upload()
        {
            uploads++;
            return pending.Task;
        }

        var scene = new RenderScene();
        Panel("form").Child(
            Design("legacy").Height(20),
            Panel("current").Height(20),
            Button("original"),
            Button("Guardar", Save),
            Button("Guardar", Upload, id: "upload"),
            Button("Actualizar", async () => await Task.CompletedTask)).Apply(scene);
        scene.Arrange(500, 500, renderer);
        RenderNode Node(string id) => FindBox(scene, id).Node;
        Require(Node("legacy").Style == Node("current").Style && !Node("current").IsButton,
            "Design remains a compatible alias for Panel.");
        Require(Node("original") is { IsButton: true, Text: "" } &&
            Node("Guardar") is { IsButton: true, Text: "Guardar", AsyncAction: null } &&
            scene.Activate(Node("Guardar")) && saves == 1,
            "Only the action overload treats the first argument as visible text.");
        var upload = Node("upload");
        Require(upload.Text == "Guardar" && scene.Activate(upload) && scene.Activate(upload) &&
            uploads == 1 && upload.AsyncAction?.Status == ActivationStatus.Running,
            "An explicit ID distinguishes repeated labels and pending actions ignore double activation.");
        pending.SetResult();
        Require(upload.AsyncAction?.Status == ActivationStatus.Succeeded && Node("Actualizar").AsyncAction != null,
            "Task methods and async lambdas both use the observed action path.");
    }

    private static void CheckStaticFactories(SkiaRenderer renderer)
    {
        static RenderScene Build(string label)
        {
            var scene = new RenderScene();
            var space = Spacer();
            var body = Text(label).Size(50, 24);
            Panel("row").Width(300).HStack(0).Child(body, space, body, space,
                Caption("Info", id: "info").Size(40, 24)).Apply(scene);
            Title(label).Apply(scene);
            Caption(label).FontSize(18).Apply(scene);
            return scene;
        }

        var scene = Build("Hola");
        scene.Arrange(500, 500, renderer);
        var boxes = scene.Boxes.ToArray();
        Require(boxes.Length == 8 && boxes[1].Node.Text == "Hola" && boxes[3].Node.Text == "Hola" &&
            boxes[1].Node.Id != boxes[3].Node.Id && boxes[2].Node.Id != boxes[4].Node.Id &&
            boxes[6].Node.Id != boxes[7].Node.Id,
            "Repeated static children and roots receive distinct sibling identities.");
        RequireNear(boxes[2].Bounds.Width, 80, "The first unnamed spacer receives half the remaining width");
        RequireNear(boxes[4].Bounds.Width, 80, "The second unnamed spacer receives half the remaining width");
        Require(boxes[1].Node.Style.Typography is { Size: 15, Weight: TextWeight.Normal } &&
            FindBox(scene, "info").Node.Style.Typography is { Size: 12, Weight: TextWeight.Normal } &&
            boxes[6].Node.Style.Typography is { Size: 26, Weight: TextWeight.Bold } &&
            boxes[7].Node.Style.Typography.Size == 18,
            "Text factories use the existing roles and allow later style overrides.");

        scene.ReplaceComposition(Build("Adiós"));
        scene.Arrange(500, 500, renderer);
        Require(scene.Boxes[1].Node.Text == "Adiós" &&
            scene.Boxes.ToArray().Select(b => b.Node.Id).SequenceEqual(boxes.Select(b => b.Node.Id)),
            "Static IDs survive rebuilding the same structure with different labels.");
    }

    private static void CheckStackFactories(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        var label = Text("Portada", id: "label").Height(24);
        var thumbnail = Image("cover.png").Size(40, 40);
        var gallery = VStack("gallery",
            HStack("images", thumbnail, thumbnail).Gap(6),
            HStack(
                Image("cover.png", ImageFit.Contain, id: "preview").Size(48, 48),
                VStack(label, Caption("PNG", id: "format")))).Gap(12);
        label.Text("Changed after capture");
        gallery.Apply(scene);
        scene.Arrange(400, 300, renderer);

        var covers = scene.Boxes.ToArray().Where(b => b.Node.Style.Image?.Fit == ImageFit.Cover).ToArray();
        Require(covers.Length == 2 && covers[0].Node.Id != covers[1].Node.Id &&
            covers[0].Node.Style.Image?.Path == Path.GetFullPath("cover.png", AppContext.BaseDirectory),
            "Image defaults to Cover, resolves relative paths and supports repeated siblings.");
        RequireNear(covers[1].Bounds.X - covers[0].Bounds.Right, 6, "Horizontal stack gap");
        var preview = FindBox(scene, "preview");
        var title = FindBox(scene, "label");
        Require(preview.Node.Style.Image?.Fit == ImageFit.Contain && title.Node.Text == "Portada",
            "Stacks capture their children immediately and preserve explicit IDs and image fit.");
        RequireNear(preview.Bounds.Y - FindBox(scene, "images").Bounds.Bottom, 12, "Vertical stack gap");
        RequireNear(title.Bounds.X - preview.Bounds.Right, 8, "Default horizontal stack gap");
        RequireNear(FindBox(scene, "format").Bounds.Y - title.Bounds.Bottom, 8, "Default vertical stack gap");
    }

    private static void CheckTypedModifiers(SkiaRenderer renderer)
    {
        int toggles = 0;
        void Changed(bool _) => toggles++;
        static void Checked(bool? _) { }
        static void Selected(int _) { }
        static void Slide(double _) { }
        static (double X, double Y) Offset() => (2, 3);

        var original = Toggle("typedToggle");
        FluentToggle toggle = original.Cursor(CursorKind.Hand).Gap(2).Rotate(12).Italic().WrapText()
            .Gradient("#112233", "#445566").Translate(x: 8, y: -2).Pivot(x: .25, y: .75).OnChange(Changed);
        FluentCheckbox checkbox = UI.Checkbox("Avisos").Translate(Offset).OnChange(Checked);
        FluentRadio radio = Radio("typedRadio").LineHeight(null).OnChange(Changed);
        FluentSlider slider = ValueSlider("typedSlider", 25).LetterSpacing(.75).OnChange(Slide);
        FluentSelection options = Dropdown("typedOptions", ["A", "B"]).TextAlign(TextAlignment.Right).OnSelect(Selected);
        FluentTextBox field = TextBox("typedField", "Nombre").FontFile("sample.ttf", size: 14, faceIndex: 1)
            .Font("sans-serif").LineHeight(21).BorderRadius(6).Placeholder("Ana");

        var scene = new RenderScene();
        VStack(toggle, checkbox, radio, slider, options, field).Apply(scene);
        scene.Arrange(400, 600, renderer);
        var node = FindBox(scene, "typedToggle").Node;
        Require(ReferenceEquals(original, toggle) && node.Transform is
            { TranslationX: 8, TranslationY: -2, PivotX: .25f, PivotY: .75f, Rotation: 12 } &&
            scene.Activate(node) && toggles == 1, "Transforms keep the same control and dispatch its typed event.");
        Require(FindBox(scene, "typedSlider").Node.Style.Typography.LetterSpacing == .75f &&
            FindBox(scene, "typedOptions").Node.Style.TextAlignment == TextAlignment.Right &&
            FindBox(scene, "typedField").Node.Style.Typography.LineHeight == 21 && field.PlaceholderText == "Ana",
            "Typography reaches the mounted controls without losing their individual APIs.");
    }

    private static void CheckCanonicalNames(SkiaRenderer renderer)
    {
        const string ink = "#203040", background = "#AABBCC";
        int saves = 0;
        Task SaveAsync()
        {
            saves++;
            return Task.CompletedTask;
        }

        var pending = new TaskCompletionSource();
        CancellationToken observedToken = default;
        ActivationStatus lastStatus = ActivationStatus.Idle;
        Task SaveCancelableAsync(CancellationToken token)
        {
            observedToken = token;
            return pending.Task;
        }
        void Observe(FluentAction action) => lastStatus = action.Status;

        var scene = new RenderScene();
        VStack(
            Panel("canonical").Text("Texto").Background(background).Color(ink)
                .BorderRadius(3, 4, 5, 6).Bold().Font(16).Wrap().Ellipsis(),
            Design("legacy-names").Text("Texto").Bg(background).TextColor(ink)
                .Round(3, 4, 5, 6).Bold().FontSize(16).WrapText().TextEllipsis(),
            Button("accent-new").Accent(),
            Button("accent-old").UseButtonTheme(FluentButtonVariant.Accent),
            Button("save-new").OnClick(SaveAsync),
            Button("save-old").OnClickAsync(SaveAsync),
            Button("save-cancel").OnClickAsync(SaveCancelableAsync, Observe)
        ).Apply(scene);
        scene.Arrange(500, 500, renderer);

        RenderNode Node(string id) => FindBox(scene, id).Node;
        var canonical = Node("canonical").Style;
        Require(canonical == Node("legacy-names").Style &&
            canonical.Typography is { Size: 16, Weight: TextWeight.Bold, Wrap: true, Ellipsis: true } &&
            canonical.Corners == new ElementCornerRadii(3, 4, 5, 6),
            "Canonical names and retained aliases give the same mounted style.");
        Require(Node("accent-new").Style == Node("accent-old").Style,
            "Accent is equivalent to the corresponding button theme.");
        Require(scene.Activate(Node("save-new")) && scene.Activate(Node("save-old")) && saves == 2 &&
            Node("save-new").AsyncAction?.Status == ActivationStatus.Succeeded &&
            Node("save-old").AsyncAction?.Status == ActivationStatus.Succeeded,
            "Both Task click names invoke and observe the same named handler.");

        var cancel = Node("save-cancel").AsyncAction!;
        Task<bool> result = cancel.InvokeAsync();
        Require(lastStatus == ActivationStatus.Running && observedToken.CanBeCanceled,
            "The cancelable overload exposes a token and reports the running state.");
        cancel.Cancel();
        Require(observedToken.IsCancellationRequested, "Cancel reaches the named handler.");
        pending.SetResult();
        Require(!result.GetAwaiter().GetResult() && lastStatus == ActivationStatus.Canceled,
            "The cancelable overload reports canceled rather than success.");
    }

    private static void CheckFluentApi()
    {
        using var renderer = new SkiaRenderer();
        CheckTypedModifiers(renderer);
        CheckCanonicalNames(renderer);
        CheckElementFactories(renderer);
        CheckStaticFactories(renderer);
        CheckStackFactories(renderer);
        var scene = new RenderScene();
        FluentElement.Panel("effects").Height(40).Elevation(3).Glow("#FF0000")
            .AddShadow("#0000FF").Glow("#00FF00", 7).AddShadow("#000000", inset: true).Apply(scene);
        FluentElement.Panel("reverse").Height(40).Glow("#00FF00", 7).Elevation(3).Apply(scene);
        FluentElement.Panel("glass").Height(40).Glass().Apply(scene);
        FluentElement.Panel("custom").Height(40).BorderRadius(0).Border("#123456", 0).Glass().Apply(scene);
        FluentElement.Panel("corners").Height(40).BorderRadius(1, 2, 3, 4)
            .Border(ThemeColor.Border, 3).Glass().Apply(scene);
        FluentElement.Panel("gradient").Height(40).Gradient(45, "#123456", "#ABCDEF").Apply(scene);
        FluentElement.Panel("original").Height(40).Gradient(from: "#123456", to: "#ABCDEF", angle: 45).Apply(scene);
        FluentTextBox editor = FluentElement.TextBox("editor", "Nombre").Bold().Background(ThemeColor.SurfaceRaised)
            .Shadow().Shadow("#123456", inset: true).AddShadow("#123456").ShowAtWidth(w => w > 200)
            .AtWidth(w => w > 200, layout => layout.VStack()).Placeholder("Ana");
        editor.Apply(scene);
        FluentElement.Slider("volume", value: 35, minimum: 5, maximum: 95, step: 5).Apply(scene);
        scene.Arrange(480, 900, renderer);

        ElementStyle Style(string id) => FindBox(scene, id).Node.Style;
        var effects = Style("effects");
        var reverse = Style("reverse");
        Require(effects.Shadow == reverse.Shadow && effects.Shadow.OffsetY == 6 &&
            reverse.AdditionalShadows.Length == 1 && effects.AdditionalShadows.Length == 3 &&
            effects.AdditionalShadows[0] == reverse.AdditionalShadows[0] &&
            effects.AdditionalShadows[0] == new ElementShadow(UiColor.Parse("#00FF00"), 0, 0, 7) &&
            !effects.AdditionalShadows[1].IsInset && effects.AdditionalShadows[2].IsInset,
            "Glow replaces only its own layer in either order with elevation.");
        Require(Style("glass") is { Radius: 12, Border.Width: 1, Backdrop.HasBlur: true } &&
            Style("custom") is { Radius: 0, Border.Width: 0, Backdrop.HasBlur: true },
            "Glass fills in missing settings and preserves explicit zeroes.");
        var corners = Style("corners").ResolveColors(FluentPalette.Dark);
        Require(corners.Corners == new ElementCornerRadii(1, 2, 3, 4) &&
            corners.Border == new ElementBorder(FluentPalette.Dark[ThemeColor.Border], 3),
            "Glass respects per-corner radii and themed borders.");
        Require(Style("gradient").Gradient is { Angle: 45 } gradient && gradient == Style("original").Gradient,
            "Both two-color gradient orders yield the same fill.");
        var field = Style("editor").ResolveColors(FluentPalette.Dark);
        Require(editor.PlaceholderText == "Ana" && field.Typography.Weight == TextWeight.Bold &&
            field.Background == FluentPalette.Dark[ThemeColor.SurfaceRaised] && field.AdditionalShadows.Length == 2,
            "Styling preserves the text box and its settings.");
        Require(FindBox(scene, "volume").Node.Control is { Minimum: 5, Maximum: 95, Step: 5, Value: 35 },
            "Named arguments put the initial slider value first without changing the signature.");

        var layout = new RenderScene();
        FluentElement.Panel("parent").Padding(horizontal: 16, vertical: 8).VStack()
            .AtWidth(w => w >= 300, x => x.HStack()).Child(
                FluentElement.Panel("left").Size(50, 20),
                FluentElement.Panel("right").Size(50, 20).ShowAtWidth(w => w >= 300)).Apply(layout);
        layout.Arrange(480, 200, renderer);
        var parent = FindBox(layout, "parent").Bounds;
        var left = FindBox(layout, "left").Bounds;
        var right = FindBox(layout, "right").Bounds;
        Require(left.X == parent.X + 16 && left.Y == parent.Y + 8 && right.Y == left.Y && right.X >= left.Right,
            "Named padding and the width rule place the children horizontally.");
        layout.Arrange(260, 200, renderer);
        Require(!HasBox(layout, "right"), "ShowAtWidth collapses a child when its parent narrows.");

        int clicks = 0;
        var actions = new RenderScene();
        FluentElement.Panel("disabled").Height(40).Enabled(false).OnClick(() => clicks++).Apply(actions);
        FluentElement.Panel("sync").Text("Guardar").OnClick(() => clicks++).Apply(actions);
        FluentElement.Panel("plain").Text("Guardar").Apply(actions);
        FluentElement.Panel("async").Height(40).OnClickAsync(() => { clicks++; return Task.CompletedTask; }).Apply(actions);
        actions.Arrange(480, 400, renderer);
        var sync = FindBox(actions, "sync");
        var plain = FindBox(actions, "plain");
        Require(!sync.Node.IsButton && sync.Node.Style == plain.Node.Style && sync.Bounds.Height == plain.Bounds.Height,
            "Adding a handler preserves the panel appearance and sizing.");
        Require(!actions.Activate(FindBox(actions, "disabled").Node) && actions.MoveFocus(false) &&
            actions.Focused == sync.Node && actions.Activate(sync.Node) && clicks == 1 &&
            actions.MoveFocus(false) && actions.Focused == FindBox(actions, "async").Node &&
            actions.Activate(actions.Focused) && clicks == 2 && !actions.MoveFocus(false),
            "Keyboard navigation reaches sync and async handlers, skipping disabled and static panels.");
        var replacement = new RenderScene();
        FluentElement.Panel("async").Height(40).Apply(replacement);
        actions.ReplaceComposition(replacement);
        actions.Arrange(480, 400, renderer);
        Require(actions.Focused is null, "Removing a click handler releases keyboard focus.");
        Console.WriteLine("Fluent API composition, named arguments and keyboard activation passed.");
    }
}
