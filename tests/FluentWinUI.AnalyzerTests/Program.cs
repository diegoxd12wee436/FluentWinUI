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
