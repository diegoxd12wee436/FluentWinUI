using System.Reflection;
using FluentWinUI.Analyzers;
using FluentWinUI.CodeFixes;
using FluentWinUI.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

using var workspace = new AdhocWorkspace();
var project = workspace.AddProject("Events", LanguageNames.CSharp)
    .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
    .AddMetadataReferences(new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(FluentElement).Assembly }
        .Select(assembly => MetadataReference.CreateFromFile(assembly.Location)));
var template = project.AddDocument("Events.cs", "");
var analyzer = new FluentAnalyzer();
var fixer = new FluentCodeFix();
var failures = new List<string>();
int valid = 0, invalid = 0, fixes = 0;

var styles = new[] { "Padding(8)", "BorderRadius(12)", "Cursor(CursorKind.Hand)", "Gap(4)", "Rotate(4)",
    "Gradient(0, \"#123456\", \"#ABCDEF\")", "Italic()", "WrapText()", "Wrap()", "Background(\"#111111\")",
    "Glow(\"#445577\")", "Scale(1.1)", "TextEllipsis()", "Ellipsis()", "Border(ThemeColor.Focus)",
    "Icon(\"icon.svg\")", "Cell(0, 1)", "PollBindings()" };
var controls = new[] { "Toggle(\"t\")", "UI.Checkbox(\"c\")", "Dropdown(\"d\", [\"A\"])",
    "TextBox(\"n\", \"Name\")", "ValueSlider(\"s\", 10)" };
var chains = from control in controls
             from style in styles
             from order in new[] { true, false }
             let name = control.StartsWith("Dropdown") ? "OnSelect" : "OnChange"
             select order ? $"Use({control}.{style}.{name}(Handle));" : $"Use({control}.{name}(Handle).{style});";
var chainSource = $$"""
    using FluentWinUI.Core;
    using static FluentWinUI.Core.FluentElement;
    using static FluentWinUI.Core.UI;
    public static class Chains
    {
        static void Handle<T>(T value) { }
        static void Use(FluentElement element) { }
        public static void Build()
        {
            {{string.Join(Environment.NewLine, chains)}}
        }
    }
    """;
var chainCompilation = (await template.WithText(SourceText.From(chainSource)).Project.GetCompilationAsync())!;
var chainErrors = (await chainCompilation.WithAnalyzers([analyzer]).GetAllDiagnosticsAsync())
    .Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning).ToArray();
if (chainErrors.Length > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, chainErrors.AsEnumerable()));
Console.WriteLine($"PASS. {styles.Length * controls.Length * 2} typed style and event chains (both orders).");
await CheckDiscardedFactories();
CheckCaptureBehavior();
await CheckLateChanges();
await CheckColors();
await CheckGridTemplates();
await CheckSizeLimits();
await CheckSiblingIds();
await CheckAdversarialAnalyzer();
await CheckCompactFacadeAnalyzer();

foreach (var control in new[] { "Toggle(\"t\")", "UI.Checkbox(\"c\")", "Radio(\"r\")",
    "ValueSlider(\"s\", 10)", "TextBox(\"name\", \"Name\")" })
    await CheckTyped(control, "OnChange");
foreach (var control in new[] { "Dropdown(\"d\", [\"A\"])", "RadioGroup(\"g\", [\"A\"])",
    "Tabs(\"tabs\", [new(\"A\", Text(\"A\"))])" })
    await CheckTyped(control, "OnSelect");
foreach (var control in new[] { "Panel(\"p\")", "Toggle(\"t\")" })
{
    await Check($"{control}.OnKey(FluentKey.Enter, [|async () => await save()|])", "OnKey");
    await Check($"{control}.OnKey(FluentKey.Enter, [|Unsafe|])", "OnKey");
    await Check($"{control}.OnKey(FluentKey.Enter, () => {{ }})");
}

await Check("""Button("b").OnClick([|Unsafe|])""", "OnClick");
await Check("""Button("b", [|Unsafe|])""", "Button");
await Check("""Button("b").OnClick(() => { if (enabled) { [|save()|]; } })""", "OnClick");
await Check("""Button("b").OnClick(() => { [|save()|]; Track(Task.CompletedTask); })""", "OnClick");
await Check("""Toggle("t").OnChange(v => { if (v) [|Task.FromResult(1)|]; })""", "OnChange");
await Check("""Toggle("t").OnChange(v => [|save()|])""", "OnChange");
await Check("""Panel("p").OnKey(FluentKey.Enter, () => { _ = [|save()|]; })""", "OnKey");
await Check("""Panel("p").OnKey(FluentKey.Enter, () => { [|save()|]; })""", "OnKey");
await Check("""Panel("p").OnKey(FluentKey.Enter, (Action)([|async () => await save()|]))""", "OnKey");
await Check("""Panel("p").OnDrag(_ => { }, onCancel: [|Unsafe|])""", "OnDrag");
await Check("""Button("b").OnClickAsync(ct => save(), changed: [|async _ => await save()|])""", "OnClickAsync");
await Check("""Button("b").OnClick(() => { [|save()|]; })""", "OnClick", fix: true);
await Check("""Toggle("b").Blur(3).OnClick(() => { [|save()|]; })""", "OnClick", fix: true);
await Check("""Button(click: () => { [|save()|]; }, text: "b")""", "Button", fix: true);
await Check("""Button("b").OnClick((Action)([|async () => await save()|]))""", "OnClick", fix: true);
await Check("""Button("b", (Action)([|async () => await save()|]))""", "Button", fix: true);

await Check("""Button("b", () => { })""");
await Check("""Button("b", async () => await save())""");
await Check("""Button("b", () => Task.FromResult(1))""");
await Check("""Button("b", save)""");
await Check("""Button("b").OnClick(() => save())""");
await Check("""Button("b").OnClick(async () => await save())""");
await Check("""Button("b").OnClick(() => { return save(); })""");
await Check("""Button("b").OnClickAsync(save)""");
await Check("""Button("b").OnClickAsync(async ct => await save(), changed: _ => { })""");
await Check("""Button("b").OnClick(() => { void Local() { save(); } Local(); })""");
await Check("""Button("b").OnClick(() => { Action inner = () => { save(); }; inner(); })""");
await Check("""Button("b").OnClick(() => { Task pending; pending = save(); Track(pending); })""");
await Check("""Other.OnChange(async v => await save())""");

if (failures.Count != 0)
    throw new InvalidOperationException($"{failures.Count} event checks failed:\n" + string.Join("\n", failures));
Console.WriteLine($"PASS. {invalid} exact FW0002 spans, {valid} valid handlers, {fixes} compiled and exercised fixes.");

async Task CheckDiscardedFactories()
{
    // Only marked expressions should warn, including in bodies implicitly converted to void.
    const string marked = """
        using System;
        using FluentWinUI.Core;
        using static FluentWinUI.Core.FluentElement;
        using static FluentWinUI.Core.UI;
        using Widgets = FluentWinUI.Core.UI;
        static class Other
        {
            public static FluentElement Button(string id) => Panel(id);
            public static FluentElement Configure(this FluentElement value) => value;
            public static void Show(this FluentElement value) { }
        }
        static class Probe
        {
            static void Use(FluentElement element) { }
            static FluentElement Build() => VStack(Text("ok"), Button("save"));
            static void Lost() => [|UI.Title("Lost")|];
            static void NamedUnderscore(FluentElement _) { _ = Panel(); Use(_); }
            static void Check(RenderScene scene, bool enabled)
            {
                [|Button("save")|];
                [|Widgets.Text("hello").Font(14).BorderRadius(4)|];
                if (enabled) [|FluentElement.Toggle("mode").Padding(4).OnChange(v => { })|];
                [|Panel().Child(Text("one"), UI.Checkbox("two"))|];
                _ = [|TextRows("names", new[] { "A" }, 36).Height(144)|];
                [|((FluentElement)TextBox("id", "Name")).Width(100)|];
                [|Card().Configure().Gap(4)|];
                [|Panel()?.Padding(8)|];
                for (int i = 0; i < 1; i++) [|Text("inside loop")|];
                Action lost = () => [|UI.Button("Go").Accent()|];
                [|HStack(Title("A"), Spacer(), Text("B"))|];

                var panel = Panel("root");
                panel.Width(10);
                panel.Child(Toggle("child").Padding(4));
                panel.Configure().Gap(4);
                panel?.Child(Text("used"));
                Panel()?.Apply(scene);
                Other.Configure(Panel());
                Text("attached").Apply(panel);
                Button("other").Apply(scene);
                scene.Mount(VStack(panel, Text("ok")));
                Use(UI.Text("argument"));
                Func<FluentElement> factory = () => Card().Padding(4);
                Other.Button("foreign").Width(10);
                Build().Width(10);
                Panel().Show();
                Button("id").ToString();
                var assigned = Text("old");
                assigned = UI.Text("new");
                Use(assigned);
            }
        }
        """;
    await CheckDiagnostics(marked, "FW0006", "Apply(parent)", "Child");
}

void CheckCaptureBehavior()
{
    var scene = new RenderScene();
    var label = UI.Text("before", "label");
    var parent = FluentElement.Panel("root").Child(label);
    label.Text("late");
    var button = FluentElement.Button("save").Text("original");
    button.Apply(parent);
    button.Text("changed");
    var editor = FluentElement.TextBox("editor", "Name");
    editor.Apply(parent);
    editor.Text = "live";
    parent.Apply(scene);
    scene.Arrange(480, 400);
    RenderNode Node(string id) => scene.Boxes.ToArray().Single(b => b.Node.Id == id).Node;
    if (Node("label").Text != "before" || Node("save").Text != "original" || Node("editor").TextBox?.Text != "live")
        throw new InvalidOperationException("Apply and Child must snapshot labels while retaining the live editor.");
    scene.Unmount();
    Console.WriteLine("PASS. Apply and Child retain earlier text, editor value remains live.");
}

async Task CheckLateChanges()
{
    const string marked = """
        using System;
        using FluentWinUI.Core;
        using static FluentWinUI.Core.FluentElement;
        using static FluentWinUI.Core.UI;
        class Other
        {
            public void Apply(RenderScene scene) { }
            public void Child(FluentElement child) { }
            public void Width(double value) { }
        }
        static class Probe
        {
            static void Replace(ref FluentElement node) => node = Panel();
            static void Check(RenderScene scene, FluentElement input, bool flag)
            {
                var parent = Panel("p");
                var title = Text("initial");
                title.Font(14);
                title.Apply(parent);
                [|title.Text("late")|];
                [|title.Width(100)|].Padding(8);
                var toggle = Toggle("mode");
                var button = Button("save");
                parent.Child(toggle.Padding(4), button);
                [|toggle.OnChange(v => { })|];
                [|button.OnClick(() => { })|];
                parent.Gap(4);
                var a = Panel();
                var b = Panel();
                var container = Panel().Child(children: [a, b]);
                [|a.Child(Text("late"))|];
                [|b.Height(20)|];
                parent.Child(container);
                [|Text("late").Apply(container)|];
                input.BorderRadius(6).Apply(scene);
                [|input.AutomationName("late")|];
                var saved = Panel();
                var alias = saved;
                parent.Child(saved);
                saved = Panel();
                saved.Width(10);
                [|alias.Background("#112233")|];
                var nested = Panel();
                if (flag)
                {
                    nested.Apply(scene);
                    [|nested.Width(20)|];
                }
                nested.Width(30);
                var editor = TextBox("name", "Name");
                editor.Apply(parent);
                editor.Text = "live";
                editor.OnChange(s => { });
                [|editor.Padding(5)|];
                parent.Apply(scene);
                [|parent.Child(Panel())|];
            }
            static FluentElement ArrayChildren(FluentElement root)
            {
                var item = Text("item");
                root.Child(new[] { item });
                return [|item.Color("#FFFFFF")|];
            }
            static void Valid(RenderScene scene, bool flag)
            {
                var root = Panel();
                var child = Text("child");
                var other = new Other();
                other.Apply(scene);
                other.Width(1);
                other.Child(child);
                child.Width(1);
                root.Child(child);
                root.Width(2);
                child.Apply(scene);
                child.ToString();
                child = Text("replacement");
                child.Width(3);
                child.Apply(root);
                Replace(ref child);
                child.Width(4);
                if (flag) child.Apply(root);
                child.Width(5);
                Action later = () => { child.Apply(scene); };
                child.Width(6);
                child.Apply(root);
                Action separate = () => child.Width(7);
                void Local() { child.Height(8); }
                if (flag) child = Panel();
                child.Padding(9);
                var state = new State<string>("before");
                Text(state).Apply(root);
                state.Value = "after";
                child.Apply(root);
                void Reset() { child = Panel(); }
                Reset();
                child.Width(10);
                child.Apply(root);
                Action reset = () => child = Panel();
                reset();
                child.Width(11);
                var editor = TextBox("field", "Label");
                editor.Apply(root);
                editor.Placeholder("live").ReadOnly();
            }
        }
        """;
    await CheckDiagnostics(marked, "FW0007", "before", "captured",
        ["title.Apply(parent)", "title.Apply(parent)", "parent.Child(toggle.Padding(4), button)",
         "parent.Child(toggle.Padding(4), button)", "Panel().Child(children: [a, b])",
         "Panel().Child(children: [a, b])", "parent.Child(container)", "input.BorderRadius(6).Apply(scene)",
         "parent.Child(saved)", "nested.Apply(scene)", "editor.Apply(parent)", "parent.Apply(scene)",
         "root.Child(new[] { item })"]);
}

async Task CheckSizeLimits()
{
    // Separate setters compare a double argument with a previously stored float.
    foreach (Action invalid in new Action[]
    {
        () => FluentElement.Panel().MinWidth(200).MaxWidth(100),
        () => FluentElement.Panel().MaxHeight(50).MinHeight(51),
        () => FluentElement.Panel().Width(30, 40).MinWidth(41),
        () => FluentElement.Panel().MinHeight(.1).MaxHeight(.1)
    })
    {
        try { invalid(); throw new InvalidOperationException("The engine accepted inverted limits."); }
        catch (ArgumentOutOfRangeException) { }
    }
    FluentElement.Panel().MinWidth(16777217).MaxWidth(16777216).Height(.1, .1);
    FluentElement.Panel().MinHeight(100).Height(0, 40).MaxHeight(10);

    const string marked = """
        using FluentWinUI.Core;
        using static FluentWinUI.Core.FluentElement;
        class Other
        {
            public Other MinWidth(double width) => this;
            public Other MaxWidth(double width) => this;
        }
        class Probe
        {
            static void Use(FluentElement e) { }
            static void Configure(FluentElement e) { e.MinWidth(1); }
            static void ConfigureByRef(ref FluentElement e) { e.MinWidth(10); }
            static void Check(double dynamicLimit, bool flag)
            {
                const int low = 50;
                Use(Panel().MinWidth(200).MaxWidth([|100|]));
                Use(Panel().MaxWidth(low).Padding(3).MinWidth(width: [|low + 1|]));
                Use(Toggle("a").MinHeight(80).OnChange(v => { }).MaxHeight([|40|]));
                Use(TextBox("b", "Name").MaxHeight(12).MinHeight([|13|]));
                Use(Panel().Width(max: 40, min: 20).MinWidth([|41|]));
                Use(Panel().Height(20, 50).MaxHeight([|19|]));
                Use(Panel().MinWidth(80).Width(30).Size(10).MaxWidth([|50|]));
                Use(Panel().MinHeight(.1).MaxHeight([|.1|]));
                Use(Panel().MinWidth(2).MinWidth(60).MaxWidth([|50|]));
                Use(Panel().MinWidth(50).MaxHeight(80).MaxWidth([|10|]).MinHeight([|90|]));
                Use([|Panel().Width(max: 5, min: 10)|]);
                Use([|Panel().Height(60, 40)|]);
                var panel = Panel().MinWidth(100);
                panel.MaxWidth([|90|]);
                var control = Toggle("typed");
                control.MaxHeight(40);
                var alias = control;
                alias.Padding(2).MinHeight([|41|]);

                Use(Panel().MinWidth(20).MaxWidth(20).MaxHeight(10).MinHeight(10));
                Use(Panel().MinWidth(16777217).MaxWidth(16777216).Height(.1, .1));
                Use(Panel().MinHeight(100).Height(0, 40).MaxHeight(10));
                Use(Panel().MaxWidth(2).MaxWidth(80).MinWidth(60));
                Use(Panel().MinWidth(100).MinWidth(dynamicLimit).MaxWidth(50));
                Use(Panel().MinWidth(100).Style(Configure).MaxWidth(20));
                Use(Panel().Width(100).MaxWidth(30).MinHeight(80));
                Use(Panel().MinWidth(90).Child(Panel().MaxWidth(10)));
                new Other().MinWidth(80).MaxWidth(20);
                panel = Panel();
                panel.MaxWidth(20);
                panel.Width(10, 100);
                panel.MinWidth(40);
                Configure(panel);
                panel.MaxWidth(10);
                var byRef = Panel().MinWidth(100);
                var oldObject = byRef;
                ConfigureByRef(ref byRef);
                oldObject.MaxWidth(50);
                if (flag) panel.MaxHeight(20);
                panel.MinHeight(40);
            }
        }
        """;
    await CheckDiagnostics(marked, "FW0005", "maximum", "minimum", severity: DiagnosticSeverity.Error);
}

async Task CheckGridTemplates()
{
    string[] valid = ["0", "240, Auto, *, 2*", " auto , AuTo ", ".5, +2, 1e2, .25*", "1e-44*", "3.4e38", "2 *"];
    string[] invalid = ["", "  ", ",", "Auto,", ",*", "20,,30", "*, ,Auto", "1fr, 200", "12px", "-1",
        "-2*", "0*", "1e-46*", "3.5e38", "NaN", "Infinity", "1e999", "**", "Auto*", "1 2", "1;2"];
    var calls = new List<string>();
    foreach (var templateText in valid.Concat(invalid))
    {
        bool accepted = valid.Contains(templateText);
        foreach (bool rows in new[] { false, true })
        {
            var parameter = rows ? "rows" : "columns";
            try
            {
                var panel = FluentElement.Panel();
                if (rows) panel.Grid("*", rows: templateText);
                else panel.Grid(templateText);
                if (!accepted) throw new InvalidOperationException($"Grid accepted invalid {parameter}: '{templateText}'");
            }
            catch (ArgumentException ex) when (!accepted && ex.ParamName == parameter) { }

            var literal = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(templateText, quote: true);
            if (!accepted) literal = $"[|{literal}|]";
            calls.Add(rows ? $"panel.Grid(\"*\", rows: {literal});" : $"panel.Grid({literal}, 8);");
        }
    }
    var marked = $$"""
        using FluentWinUI.Core;
        class Other { public void Grid(string columns, string rows) { } }
        class Probe
        {
            void Configure(FluentElement panel, ResponsiveLayout layout, FluentToggle toggle, string dynamicTemplate)
            {
                {{string.Join(Environment.NewLine, calls)}}
                const string bad = "1fr";
                layout.Grid(rows: [|bad|], columns: [|"Auto," + "0*"|]);
                layout.Grid([|"1fr"|], 12);
                toggle.Grid([|"*,,"|]);
                panel.Grid([|null|]);
                panel.Grid("Auto, *, 2*", rows: null);
                layout.Grid(dynamicTemplate, rows: dynamicTemplate);
                layout.Grid(160);
                panel.Grid().AutoGrid(120);
                panel.Text("1fr, 200");
                new Other().Grid("1fr", "0*");
            }
        }
        """;
    var diagnostics = await CheckDiagnostics(marked, "FW0009", "Auto", "2*", severity: DiagnosticSeverity.Error);
    // Both arguments of the first responsive call are invalid and written in reverse order.
    if (!diagnostics[^5].GetMessage().Contains("'rows' at track 1") ||
        !diagnostics[^4].GetMessage().Contains("'columns' at track 2"))
        throw new InvalidOperationException("FW0009 must identify the axis and first invalid track.");
}

async Task CheckColors()
{
    if (UiColor.Parse("#aBcD01") != new UiColor(171, 205, 1) ||
        UiColor.Parse("#40112233") != new UiColor(17, 34, 51, 64))
        throw new InvalidOperationException("Unexpected RGB or alpha channel order.");

    // Compare the analyzer with the real parser on the same decoded C# strings.
    string[] samples = ["#000000", "#FFFFFF", "#aBcD01", "#00aABBcc", "#40112233", "#ffffffff",
        "", "red", "112233", "0x123456", "#FFF", "#FFFF", "#12345", "#1234567", "#123456789",
        "#1g3456", "#+12345", "#00XX1234", "# 12345", "#12345 ", "#１２３４５６"];
    var calls = new List<string>();
    foreach (var color in samples)
    {
        var literal = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(color, quote: true);
        try { UiColor.Parse(color); }
        catch (FormatException) { literal = $"[|{literal}|]"; }
        calls.Add($"element.Background({literal});");
    }
    var marked = $$"""
        using FluentWinUI.Core;
        using FluentWinUI.Skia;
        using static FluentWinUI.Core.FluentElement;
        using Stop = FluentWinUI.Core.GradientStop;
        class Other
        {
            public void Background(string color) { }
            public void Gradient(string from, string to) { }
        }
        static class Colors
        {
            static void Paint(FluentElement element, FluentToggle toggle, ShapeDrawingContext canvas, string dynamicColor)
            {
                {{string.Join(Environment.NewLine, calls)}}
                const string bad = "#XYZ";
                const string good = "#ABCDEF";
                element.Bg([|bad|]).TextColor([|"#12345Z"|]).Color([|"#" + "123"|]);
                element.Hover(scale: 1.1, bg: [|"blue"|]).Pressed([|"#ABCD"|]);
                element.Border(width: 1, color: [|"123456"|]).Ripple([|"#AA"|]);
                element.Shadow(color: [|"none"|]).AddShadow([|"#GGGGGG"|]).Glow([|"#1234"|]);
                element.Acrylic(tint: [|"#aaa"|]).Glass(tint: [|"bad"|]);
                toggle.Background([|"#1"|]).Gradient(90, [|"#2"|], [|"#3"|]);
                element.Gradient(to: [|"bad"|], from: good);
                toggle.ToggleColors(thumb: [|"t"|], off: [|"b"|], on: [|"a"|])
                    .DayNight(stars: [|"*"|], clouds: [|"?"|], moon: [|"M"|], sun: [|"S"|]);
                var parsed = UiColor.Parse([|"#abc"|]);
                var direct = new Stop(offset: 0, color: [|"#xyz"|]);
                Stop inferred = new([|"#12"|], .5);
                Stop converted = ([|"#45"|], 1);
                element.GradientBorder(1, 0, ([|"#abcdefg"|], 0), (good, 1));
                element.ConicBorder(2, Motion.Loop(0, 360, 3), (good, 0), ([|"#fff"|], .5), (good, 1));
                element.RadialGradient((.5, .5), .5, ([|"bad"|], 0), (ThemeColor.Focus, 1));
                element.Shapes([|"#bbb"|], c => c.Circle(0, 0, 1, [|"#123"|]));
                canvas.Rectangle(0, 0, 1, 1, fill: [|"invalid"|]).Line(0, 0, 1, 1, [|"#ggg"|]);

                element.Background(good).Bg(dynamicColor).Color(ThemeColor.Text).Text("#FFF");
                element.Hover().Hover(bg: null).Shadow().Ripple().Acrylic().Glass();
                toggle.DayNight(moon: null).ToggleColors("#000000", "#12345678", null);
                element.Gradient(0, ("#ffffff", 0), (ThemeColor.Focus, 1));
                Stop stop = (dynamicColor, .3);
                var pair = ("#fff", .1);
                canvas.Circle(0, 0, 1).Line(0, 0, 1, 1, color: null);
                element.Child(UI.Text("red"), Button("#FFF"), TextBox("abc", "#FFF"));
                var foreign = new Other();
                foreign.Background("#fff");
                foreign.Gradient("A", "B");
            }
        }
        """;
    await CheckDiagnostics(marked, "FW0008", "#RRGGBB", "#AARRGGBB", severity: DiagnosticSeverity.Error,
        references: [typeof(FluentWinUI.Skia.ShapeDrawingContext).Assembly, typeof(SkiaSharp.SKPaint).Assembly]);
}

async Task CheckSiblingIds()
{
    // Verify the runtime rule independently of the analyzer and without adding new engine behavior.
    bool rejected = false;
    try { FluentElement.Panel("test").Child(FluentElement.Panel("duplicate"), FluentElement.Panel("duplicate")); }
    catch (InvalidOperationException e) when (e.Message.Contains("'duplicate'")) { rejected = true; }
    if (!rejected) throw new InvalidOperationException("The runtime accepted a duplicate sibling ID.");
    FluentElement.Panel("different").Child(FluentElement.Panel("lower"), FluentElement.Panel("Lower"));

    var marked = """
        using FluentWinUI.Core;
        using static FluentWinUI.Core.FluentElement;
        public static class Ids
        {
            static FluentElement Dynamic(string id) => Panel(id);
            static void Save() { }

            public static FluentElement Build(string dynamicId, bool choose)
            {
                const string first = "du";
                const string duplicate = first + "p";
                var elsewhere = Panel("outside").Child(Panel("dup"));
                var alias = Panel("unknown");
                return UI.VStack("root",
                    Panel("first").Child(Panel("dup"), Design(id: [|duplicate|]).Padding(4), Panel("Dup")),
                    UI.HStack(UI.Text("One", id: "badge"), UI.Title("Two", id: [|"badge"|])),
                    Panel("chains").Child(Panel("link")).Child(Toggle([|"link"|])),
                    UI.VStack(UI.Caption("One", id: "stack")).Child(UI.Image("two.png", id: [|"stack"|])),
                    Panel("collection").Child([Button("action", Save, id: "action"), Panel([|"action"|])]),
                    Panel("third").Child(Panel("same"), Panel([|"same"|]), Panel([|"same"|])),
                    Panel("typed").Child(Toggle("t").Padding(4), TextBox(label: "Name", id: [|"t"|])),
                    Panel("safe").Child(UI.Text("dup"), UI.Text("dup"), UI.Button("Ignore"), UI.Button([|"Ignore"|]),
                        UI.Checkbox([|"Ignore"|]), Panel(dynamicId), Dynamic("dup"), alias,
                        choose ? Panel("dup") : Panel("different"), Panel("dup")),
                    Panel("other-parent").Child(Panel("dup")),
                    Panel("ordinary").Child(Panel("branch")).Padding(1).Child(Panel([|"branch"|])),
                    new Unrelated().Child(Panel("foreign"), Panel("foreign")));
            }
            private sealed class Unrelated
            {
                public FluentElement Child(params System.ReadOnlySpan<FluentElement> children) => Panel("foreign-parent");
            }
        }
        """;
    await CheckDiagnostics(marked, "FW0010", "sibling", "distinct explicit ID",
        captures: ["\"dup\"", "\"badge\"", "\"link\"", "\"stack\"", "\"action\"", "\"same\"", "\"same\"", "\"t\"", "\"Ignore\"", "\"Ignore\"", "\"branch\""],
        severity: DiagnosticSeverity.Error);
}

async Task<Diagnostic[]> CheckDiagnostics(string marked, string id, string advice, string reason, string[]? captures = null,
    DiagnosticSeverity severity = DiagnosticSeverity.Warning, Assembly[]? references = null)
{
    var spans = new List<TextSpan>();
    var source = marked;
    int start;
    while ((start = source.IndexOf("[|", StringComparison.Ordinal)) >= 0)
    {
        int end = source.IndexOf("|]", start, StringComparison.Ordinal);
        spans.Add(TextSpan.FromBounds(start, end - 2));
        source = source.Remove(end, 2).Remove(start, 2);
    }
    var probe = template.WithText(SourceText.From(source)).Project;
    if (references != null)
        probe = probe.AddMetadataReferences(references.Select(a => MetadataReference.CreateFromFile(a.Location)));
    var compilation = (await probe.GetCompilationAsync())!;
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors.AsEnumerable()));
    var actual = (await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync())
        .OrderBy(d => d.Location.SourceSpan.Start).ToArray();
    if (!actual.Select(d => d.Location.SourceSpan).SequenceEqual(spans) ||
        actual.Any(d => d.Id != id || d.Severity != severity ||
            !d.GetMessage().Contains(advice) || !d.GetMessage().Contains(reason)))
        throw new InvalidOperationException($"Expected {spans.Count} {id} diagnostics at {string.Join(", ", spans)}, " +
            $"got {actual.Length}: {string.Join(Environment.NewLine, actual.AsEnumerable())}");
    if (captures != null)
    {
        var locations = actual.Select(d => d.AdditionalLocations.Single().SourceSpan);
        if (!locations.Select(span => source.Substring(span.Start, span.Length)).SequenceEqual(captures))
            throw new InvalidOperationException($"{id} points to the wrong capture.");
    }
    Console.WriteLine($"PASS. {spans.Count} exact {id} diagnostics ({severity}), no additional diagnostics.");
    return actual;
}

async Task CheckTyped(string control, string name)
{
    await Check($"{control}.{name}([|async v => await save()|])", name);
    await Check($"{control}.{name}([|Unsafe|])", name);
    await Check($"{control}.{name}(v => {{ }})");
}

// [|...|] marks the exact span that the editor should underline.
async Task Check(string expression, string? name = null, bool fix = false)
{
    var marked = $$"""
        using System;
        using System.Threading.Tasks;
        using FluentWinUI.Core;
        using static FluentWinUI.Core.FluentElement;
        using static FluentWinUI.Core.UI;
        static class Other { public static FluentElement OnChange(Action<bool> callback) => Panel("other"); }
        public static class Probe
        {
            static async void Unsafe() => await Task.Yield();
            static async void Unsafe<T>(T value) => await Task.Yield();
            static void Track(Task task) { }
            public static FluentElement Build(Func<Task> save, bool enabled) => {{expression}};
        }
        """;
    int start = marked.IndexOf("[|", StringComparison.Ordinal);
    var source = marked.Replace("[|", "").Replace("|]", "");
    var document = template.WithText(SourceText.From(source));
    var compilation = (await document.Project.GetCompilationAsync())!;
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0) throw new InvalidOperationException($"{expression}: {string.Join("; ", errors.AsEnumerable())}");
    var diagnostics = await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync();
    if (name == null)
    {
        if (diagnostics.Length != 0) failures.Add($"{expression}: unexpected {diagnostics[0]}");
        valid++;
        return;
    }

    var span = TextSpan.FromBounds(start, marked.IndexOf("|]", StringComparison.Ordinal) - 2);
    var advice = name is "Button" or "OnClick" ? "Func<Task>" : "synchronous handler";
    if (diagnostics is not [{ Id: "FW0002", Severity: DiagnosticSeverity.Error } diagnostic] ||
        diagnostic.Location.SourceSpan != span || !diagnostic.GetMessage().Contains($"'{name}'") ||
        !diagnostic.GetMessage().Contains(advice))
    {
        failures.Add($"{expression}: expected FW0002 at {span} for {name}, got {string.Join(", ", diagnostics)}");
        return;
    }
    invalid++;
    var actions = new List<CodeAction>();
    await fixer.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), default));
    if (actions.Count != (fix ? 1 : 0))
    {
        failures.Add($"{expression}: expected fix={fix}, got {actions.Count} actions");
        return;
    }
    if (!fix) return;

    var operations = await actions[0].GetOperationsAsync(default);
    var solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
    var updated = (await solution.GetProject(project.Id)!.GetCompilationAsync())!;
    using var stream = new MemoryStream();
    var result = updated.Emit(stream);
    if (!result.Success || !(await updated.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync()).IsEmpty)
        throw new InvalidOperationException($"{expression}: invalid fix. {string.Join(", ", result.Diagnostics)}");

    var build = Assembly.Load(stream.ToArray()).GetType("Probe")!.GetMethod("Build")!
        .CreateDelegate<Func<Func<Task>, bool, FluentElement>>();
    var pending = new TaskCompletionSource();
    var scene = new RenderScene();
    int calls = 0;
    scene.Mount(build(() => { calls++; return pending.Task; }, true));
    scene.Arrange(200, 100);
    var button = scene.Boxes.ToArray().Single(b => b.Node.Id == "b").Node;
    var action = button.AsyncAction ?? throw new InvalidOperationException($"{expression}: no async action.");
    var first = action.InvokeAsync();
    scene.Activate(button);
    if (calls != 1 || action.Status != ActivationStatus.Running)
        throw new InvalidOperationException($"{expression}: fixed handler did not observe the original task.");
    pending.SetResult();
    if (!await first.WaitAsync(TimeSpan.FromSeconds(5)) || action.Status != ActivationStatus.Succeeded)
        throw new InvalidOperationException($"{expression}: fixed handler did not complete successfully.");
    scene.Unmount();
    fixes++;
}

async Task CheckAdversarialAnalyzer()
{
    const string front="""
using System;
using System.Threading.Tasks;
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;
static class Test {
static void Handler<T>(T v){}
static void Click(){}
static Task AsyncClick()=>Task.CompletedTask;
static void Pointer(ElementPointerEvent e){}
static bool Hit(ElementPointerPosition e)=>true;
static void Drag(DragGesture e){}
static void Build(RenderScene s) {
""";
    const string back="""
}
}
""";
        var cases=new (string Name,string Body,string Code,bool Expect)[]{
            ("A01 mount snapshots builder","var x=Text(\"old\",id:\"x\"); s.Mount(x); x.Text(\"new\");","FW0007",true),
            ("A02 VStack snapshots builder","var x=Text(\"old\",id:\"x\"); s.Mount(VStack(x)); x.Text(\"new\");","FW0007",true),
            ("A03 HStack snapshots builder","var x=Text(\"old\",id:\"x\"); var root=HStack(x); x.Text(\"new\"); s.Mount(root);","FW0007",true),
            ("A04 explicit Apply capture control","var x=Text(\"old\",id:\"x\"); x.Apply(s); x.Text(\"new\");","FW0007",true),
            ("A05 async void variable","Action act=async ()=>await Task.Yield(); s.Mount(Button(\"x\").OnClick(act));","FW0002",true),
            ("A06 Task discarded in named sync method","void Handle(){ _=Task.Delay(1); } s.Mount(Button(\"x\").OnClick(Handle));","FW0002",true),
            ("A07 direct async void cast control","s.Mount(Button(\"x\").OnClick((Action)(async ()=>await Task.Yield())));","FW0002",true),
            ("A08 correct Task callback","Task Work()=>Task.CompletedTask; s.Mount(Button(\"x\").OnClick(Work));","FW0002",false),
            ("A09 duplicate Child separated by style","s.Mount(Panel().Child(Text(\"x\",id:\"id\")).Gap(1).Child(Text(\"y\",id:\"id\")));","FW0010",true),
            ("A10 duplicate implied label ids","void Save(){} s.Mount(VStack(Button(\"Save\",Save),Button(\"Save\",Save)));","FW0010",true),
            ("A11 duplicate inline control","s.Mount(VStack(Text(\"x\",id:\"id\"),Text(\"y\",id:\"id\")));","FW0010",true),
            ("A12 IDs distinct in different scopes","s.Mount(VStack(Panel(\"a\").Child(Text(\"x\",id:\"id\")),Panel(\"b\").Child(Text(\"y\",id:\"id\"))));","FW0010",false),
            ("A13 literal invalid radius","s.Mount(Panel().BorderRadius(-1));","FW0001",true),
            ("A14 literal invalid cell","s.Mount(Panel().Grid(\"*\").Child(Panel(\"x\").Cell(-1,0)));","FW0001",true),
            ("A15 literal invalid font","s.Mount(Text(\"x\").Font(-1));","FW0001",true),
            ("A16 literal invalid scale","s.Mount(Panel().Scale(0));","FW0001",true),
            ("A17 literal invalid width control","s.Mount(Panel().Width(-1));","FW0001",true),
            ("A18 named dimensions intentionally excluded","s.Mount(Panel().Width(width:20).Height(height:30));","FW0004",false),
            ("A19 mixed tabs and duplicate labels explicit options","s.Mount(Tabs(\"tabs\",[new(\"same\",Text(\"a\",\"a\")),new(\"same\",Text(\"b\",\"b\"))]));","FW0010",false),
            ("A20 sync handler no dropped task","void Save(){} s.Mount(Button(\"x\").OnClick(Save));","FW0002",false),
            ("A21 simple contradictory limits","s.Mount(Panel().MinWidth(10).Width(100).MaxWidth(5));","FW0005",true),
            ("A22 valid pair limits reset","s.Mount(Panel().MinWidth(20).Width(min:1,max:10));","FW0005",false),
            ("A23 State source replacement no warning","var a=new State<string>(\"a\"); var t=Text(a); t.Apply(s); a.Value=\"b\";","FW0007",false),
            ("A24 Task discarded in Task-returning action","Task Good()=>Task.CompletedTask; s.Mount(Button(\"x\").OnClick(()=>{ _=Good(); return Task.CompletedTask; }));","FW0002",true),
            ("A25 reassigned delegate is conservative","Action action=async()=>await Task.Yield(); action=Click; s.Mount(Button(\"x\").OnClick(action));","FW0002",false),
            ("A26 named callback observes task","Task Work()=>Task.Delay(1); s.Mount(Button(\"x\").OnClick(Work));","FW0002",false),
            ("A27 explicit IDs distinguish equal labels","s.Mount(VStack(Button(\"Save\",Click,id:\"a\"),Button(\"Save\",Click,id:\"b\")));","FW0010",false),
            ("A28 typed handler first","s.Mount(Toggle(\"t\").Blur(3).OnClick((Action)(async()=>await Task.Yield())));","FW0002",true),
            ("Back01 duplicate after Child","s.Mount(Panel().Child(Text(\"x\",id:\"id\")).Back(Text(\"y\",id:\"id\")));","FW0010",true),
            ("Back02 duplicate before Child","s.Mount(Panel().Back(Text(\"y\",id:\"id\")).Gap(2).Child(Text(\"x\",id:\"id\")));","FW0010",true),
            ("Back03 replaced face","s.Mount(Panel().Back(Text(\"y\",id:\"id\")).Child(Text(\"x\",id:\"id\")).Back(Text(\"z\",id:\"other\")));","FW0010",false),
            ("Back04 positional face","s.Mount(Panel().Child(Text(\"x\")).Back(Text(\"y\")));","FW0010",false),
            ("Back05 duplicates scoped apart","s.Mount(Panel().Child(Panel().Child(Text(\"x\",id:\"id\"))).Back(Text(\"y\",id:\"id\")));","FW0010",false),
            ("Back06 final duplicate after replacement","s.Mount(VStack(Text(\"x\",id:\"id\")).Back(Text(\"y\",id:\"other\")).Back(Text(\"z\",id:\"id\")));","FW0010",true)
        };
    foreach (var c in cases)
    {
        var compilation = (await template.WithText(SourceText.From(front + c.Body + "\n" + back)).Project.GetCompilationAsync())!;
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(c.Name + ": " + string.Join("; ", errors.AsEnumerable()));
        var diagnostics = await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync();
        if (c.Expect ? diagnostics.Length != 1 || diagnostics[0].Id != c.Code : diagnostics.Length != 0)
            throw new InvalidOperationException(c.Name + ": " + string.Join("; ", diagnostics));
    }
        string[] controls=["Toggle(\"t\")","UI.Checkbox(\"c\")","Radio(\"r\")","ValueSlider(\"v\",20)","Dropdown(\"d\",[\"x\"])"];
        string[] modifiers=["Accent()","Danger()","PressedColor(ThemeColor.Focus)","HoverElevation(2)","Blur(3)","Acrylic()","Glass()",
            "RadialGradient((.5,.5),.6,(\"#FFFFFF\",0),(\"#112233\",1))","ConicGradient((.5,.5),0,(\"#FFFFFF\",0),(\"#112233\",1))",
            "GradientBorder(1,0,(\"#FFFFFF\",0),(\"#112233\",1))","ImageFile(\"image.svg\")","FlowGrow(1)",
            "OnPointer(Pointer)","HitTest(Hit)","OnDrag(Drag)","OnSwipe(SwipeDirection.Left,Click)","OnClick(Click)","OnClickAsync(AsyncClick)",
            "Icon(\"icon.svg\")","Cell(0,1)","PollBindings()"];
    var chains = from control in controls from modifier in modifiers from styleFirst in new[] { true, false }
                 let handler = control.StartsWith("Dropdown") ? "OnSelect(Handler)" : "OnChange(Handler)"
                 select styleFirst ? $"s.Mount({control}.{modifier}.{handler});" : $"s.Mount({control}.{handler}.{modifier});";
    var matrixCompilation = (await template.WithText(SourceText.From(front + string.Join("\n", chains) + "\n" + back))
        .Project.GetCompilationAsync())!;
    var matrixErrors = (await matrixCompilation.WithAnalyzers([analyzer]).GetAllDiagnosticsAsync())
        .Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning).ToArray();
    if (matrixErrors.Length != 0) throw new InvalidOperationException(string.Join("\n", matrixErrors.AsEnumerable()));
    Console.WriteLine($"PASS. {cases.Length} adversarial analyzer cases and {controls.Length * modifiers.Length * 2} typed chains.");
}


async Task CheckCompactFacadeAnalyzer()
{
    const string good = """
        using FluentWinUI.Core;
        using static FluentWinUI.Core.Fluent;
        public static class CompactValid {
            public static void Build(RenderScene scene) {
                HStack(gap:9, Text("One",size:10,color:"#ABCDEF"),
                    VStack(gap:0,Text("Two",color:ThemeColor.Muted),Button("Save",()=>{})))
                    .Pad(4).Align(Center,Start).Apply(scene);
                Checkbox("Check", id:"check").Pad(3).OnChange(v=>{}).Apply(scene);
            }
        }
        """;
    var goodCompilation = (await template.WithText(SourceText.From(good)).Project.GetCompilationAsync())!;
    var unexpected = (await goodCompilation.WithAnalyzers([analyzer]).GetAllDiagnosticsAsync())
        .Where(d=>d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).ToArray();
    if (unexpected.Length != 0) throw new InvalidOperationException(string.Join(Environment.NewLine,unexpected.AsEnumerable()));

    const string invalid = """
        using FluentWinUI.Core;
        using static FluentWinUI.Core.Fluent;
        public static class CompactInvalid {
            public static void Build(RenderScene scene) {
                Text("discarded");
                HStack(gap:-1, Text("x")).Apply(scene);
                Text("bad",size:0).Apply(scene);
                Text("bad",color:"#XYZ123").Apply(scene);
                Overlay(Text("A",id:"same"),Text("B",id:"same")).Apply(scene);
                VStack(Button("Repeated"),Button("Repeated")).Apply(scene);
                Panel().Pad(-2).Apply(scene);
                VStack(Button("a",id:"duplicate").Pad(2), Button("b",id:"duplicate").Align(Center,Start)).Apply(scene);
                Panel().Child(Text("a",id:"chain")).Pad(2).Child(Text("b",id:"chain")).Apply(scene);
                var item=Text("capture");
                VStack(item).Apply(scene);
                item.Font(12);
                VStack(Chart("series",1,2).Bars(),Text("label",id:"series")).Apply(scene);
                var chart=Chart(1,2);
                VStack(chart).Apply(scene);
                chart.Line();
            }
        }
        """;
    var compilation = (await template.WithText(SourceText.From(invalid)).Project.GetCompilationAsync())!;
    var diagnostics=(await compilation.WithAnalyzers([analyzer]).GetAllDiagnosticsAsync())
        .Where(d=>d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error).ToArray();
    var actual=diagnostics.GroupBy(d=>d.Id).ToDictionary(g=>g.Key,g=>g.Count());
    var expected=new Dictionary<string,int> { ["FW0001"]=3,["FW0006"]=1,["FW0007"]=2,["FW0008"]=1,["FW0010"]=5 };
    if(actual.Count!=expected.Count || expected.Any(pair=>!actual.TryGetValue(pair.Key,out int n)||n!=pair.Value))
        throw new InvalidOperationException("Compact analyzer diagnostics differ:\n"+string.Join(Environment.NewLine,diagnostics.AsEnumerable()));
    Console.WriteLine("PASS. Compact facade: valid typed examples and 12 exact existing diagnostics, no degradation.");
}
