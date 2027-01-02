$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$folder = Join-Path $root 'artifacts/api-check/out'
New-Item -Path $folder -ItemType Directory -Force | Out-Null
$project = Join-Path $folder 'ApiCheck.csproj'
$source = Join-Path $folder 'Examples.cs'
$guide = Get-Content -Raw -LiteralPath (Join-Path $root 'docs/archive/LEGACY-CHEATSHEET.md')
$blocks = [regex]::Matches($guide, '(?ms)^```csharp\r?\n(.*?)^```\s*$')
if ($blocks.Count -eq 0) { throw 'No C# examples found.' }
$examples = ($blocks | ForEach-Object { $_.Groups[1].Value }) -join [Environment]::NewLine

# Compile the active compact-only skill and motion guide in separate source files.
# This keeps their static Fluent import isolated from legacy compatibility examples.
foreach ($example in @(
    @{ Path = 'skills/fluent-ui/SKILL.md'; Name = 'CompactSkill.cs' },
    @{ Path = 'docs/guides/MOTION-PAINT.md'; Name = 'MotionPaint.cs' }
)) {
    $text = Get-Content -Raw -LiteralPath (Join-Path $root $example.Path)
    $code = [regex]::Matches($text, '(?ms)^```csharp\r?\n(.*?)^```\s*$')
    if ($code.Count -ne 1) { throw "Expected one self-contained C# example: $($example.Path)" }
    Set-Content -LiteralPath (Join-Path $folder $example.Name) -Value $code[0].Groups[1].Value
}


@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <DefineConstants Condition="'$(NegativeTests)' == 'true'">$(DefineConstants);NEGATIVE_TESTS</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../../FluentWinUI.Core/FluentWinUI.Core.csproj" />
    <ProjectReference Include="../../../FluentWinUI.Skia/FluentWinUI.Skia.csproj" />
    <ProjectReference Include="../../../FluentWinUI.Analyzers/FluentWinUI.Analyzers.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
'@ | Set-Content -LiteralPath $project

$probe = @'
static class GuideProbe
{
    public static void Main()
    {
        static void Save() { }
        var save = Button("Guardar", Save).Accent().Width(min: 120, max: 240);
        var legacy = Checkbox("legacy", isChecked: true);
        var compatibility = new RenderScene();
        compatibility.Mount(VStack(save, legacy, Checkbox("three", isThreeState: true),
            Checkbox("indeterminate", null), UI.Checkbox("Labeled", isChecked: true)));
        compatibility.Arrange(400, 500);
        var controls = compatibility.Boxes.ToArray();
        if (controls.Single(b => b.Node.Id == "legacy").Node.Text != "" ||
            controls.Single(b => b.Node.Id == "three").Node.Text != "" ||
            controls.Single(b => b.Node.Id == "indeterminate").Node.Control?.IsChecked != null ||
            controls.Single(b => b.Node.Id == "Labeled").Node.Text != "Labeled")
            throw new InvalidOperationException("Legacy checkbox IDs must not become visible labels.");
        compatibility.Unmount();
        var scene = new RenderScene();
        RenderNode Node(string id) => scene.Boxes.ToArray().Single(b => b.Node.Id == id).Node;
        LayoutBox Box(string id) => scene.Boxes.ToArray().Single(b => b.Node.Id == id);
        void Show(FluentElement view)
        {
            scene.Unmount();
            scene.Mount(view);
            scene.Arrange(800, 1800);
            if (scene.NeedsBindingPoll) throw new InvalidOperationException("Unexpected polling in the guide.");
        }
        Show(new Perfil().Build());
        if (Node("status").Text != "Pendiente" || !scene.Activate(Node("save")))
            throw new InvalidOperationException("Compact skill Save action failed.");
        scene.Arrange(800, 1800);
        if (Node("status").Text != "Guardado") throw new InvalidOperationException("Compact skill state did not update.");
        Show(new MotionPaintExample().Build());
        Show(new Capas().Build());
        Show(new Caras().Build());
        Show(new EstadoAnimado().Build());
        Show(new Insignia().Build());
        Show(new Inicio().Build());
        if (Node("libro").Text != "Atlas") throw new InvalidOperationException("Missing initial book.");
        Show(new Ficha().Build());
        if (Node("estado").Text != "Pendiente" || !scene.Activate(Node("save")))
            throw new InvalidOperationException("Missing save action.");
        scene.Arrange(800, 1800);
        if (Node("estado").Text != "Guardado") throw new InvalidOperationException("Save did not update state.");
        Show(new Lectura().Build());
        if (Node("modo").Text != "Día" || Box("modo").Bounds.X < Box("night").Bounds.Right ||
            !scene.MoveFocus(false) || !scene.ActivateFocused(FluentKey.Space))
            throw new InvalidOperationException("Day/night keyboard activation failed.");
        scene.Arrange(320, 600);
        if (Node("modo").Text != "Noche" || Node("night").Control?.IsChecked != true ||
            Box("modo").Bounds.Y < Box("night").Bounds.Bottom)
            throw new InvalidOperationException("Compact day/night layout failed.");
        Show(new Catalogo().Build());
        if (Node("libros-0").Text != "Atlas" || !scene.ScrollTo(Node("libros"), 36))
            throw new InvalidOperationException("The guide's catalog should scroll.");
        scene.Arrange(800, 1800);
        if (Node("libros-2").Text != "Cuaderno" || scene.ScrollViewports[0].Offset != 36)
            throw new InvalidOperationException("Last catalog row missing.");
        Show(new Biblioteca().Build());
        if (Node("current").Text != "Atlas" || Node("Acepto").Text != "Acepto" ||
            Node("progress").Control?.Value != 35 || !scene.Activate(Node("Siguiente")))
            throw new InvalidOperationException("Initial controls or navigation failed.");
        scene.Arrange(280, 1800);
        if (Node("current").Text != "Bitácora" || !scene.Activate(Node("details")))
            throw new InvalidOperationException("Carousel navigation failed.");
        scene.Arrange(800, 1800);
        if (scene.Boxes.ToArray().Any(b => b.Node.Id == "covers") || scene.NeedsBindingPoll)
            throw new InvalidOperationException("Visibility did not follow checkbox state.");
        scene.Unmount();
    }
}
'@
$negative = @'
#if NEGATIVE_TESTS
static class InvalidExamples
{
    static async void Unsafe() => await Task.Yield();
    static void Use(FluentElement element) { }
    static void Build()
    {
        Use(Panel("grow").Grow(-1));
        Use(Panel("grid").AutoGrid(0));
        Use(Panel("padding").Padding(x: -1));
        Use(ValueSlider("step", 20, step: 0));
        Use(ValueSlider("value", double.NaN));
        Use(ValueSlider("range", 5, max: 3, min: 4));
        Use(Slider("legacy", 2, 2, 1, 2));
        Use(Panel("width").Width(min: 10, max: 5));
        Use(TextBox("input", "Name").Height(max: 4, min: 6));
        Use(Panel().MinWidth(200).MaxWidth(100));
        Use(Toggle("bounds").MaxHeight(20).Padding(4).MinHeight(40));
        Use(Panel().MaxWidth(40).MinWidth(40).MinHeight(80));
        Use(Button("run").OnClick(Unsafe));
        Use(Button("unsafe", Unsafe));
        Text("forgotten");
        Button("lost").Padding(8);
        var parent = Panel("root");
        parent.Width(10);
        Text("attached").Apply(parent);
        var label = Text("initial");
        label.Font(14);
        label.Apply(parent);
        label.Text("too late");
        var toggle = Toggle("mode");
        parent.Child(toggle);
        parent.Padding(4);
        toggle.OnChange(value => { });
        var colors = Panel("colors");
        colors.Background("#FFF");
        colors.Gradient(90, "#123456", "#GGGGGG");
        colors.ConicBorder(2, 0, ("#80000000", 0), ("red", 1));
        colors.Text("#FFF").Color("#aAbBcC").Hover(bg: null).Border(ThemeColor.Focus);
        var grid = Panel("tracks");
        grid.Grid("1fr, 200");
        grid.Grid("Auto, 2*", rows: "0*");
        grid.Grid("0, Auto, *, 2*", rows: "24, *");
        Use(Panel("duplicates").Child(Button("duplicate"), TextBox("duplicate", "Name")));
        Use(UI.VStack(UI.Text("One", id: "badge"), UI.Caption("Two", id: "badge")));
    }
}
#endif
'@
Set-Content -LiteralPath $source -Value (@($examples, $probe, $negative) -join [Environment]::NewLine)
dotnet build $project -c Release -v:quiet
if ($LASTEXITCODE -ne 0) { throw 'The cheat sheet did not compile.' }
dotnet run --project $project -c Release --no-build
if ($LASTEXITCODE -ne 0) { throw 'The cheat sheet failed at runtime.' }

# Prevent the compact API index from drifting as Core evolves.
$generator = Join-Path $root 'docs/api/GenerateCompactApiManifest.cs'
$coreAssembly = Join-Path $folder 'bin/Release/net10.0/FluentWinUI.Core.dll'
$generated = Join-Path $folder 'compact-api.generated.json'
$canonical = Join-Path $root 'docs/api/compact-api.json'
dotnet run --file $generator --no-self-contained -p:PublishAot=false -p:PublishTrimmed=false -- $coreAssembly $generated
if ($LASTEXITCODE -ne 0) { throw 'Compact API manifest generation failed.' }
if ((Get-Content -Raw -LiteralPath $generated).Replace("`r`n", "`n") -cne
    (Get-Content -Raw -LiteralPath $canonical).Replace("`r`n", "`n")) {
    throw 'Compact API manifest is stale. Regenerate it using docs/plan/API-COMPACTA.md.'
}

$errors = dotnet build $project -c Release --no-restore -p:NegativeTests=true -v:quiet 2>&1
if ($LASTEXITCODE -eq 0) { throw 'The invalid examples compiled.' }
$diagnostics = $errors | Select-String 'error [A-Z]+\d+' | ForEach-Object { $_.Line } | Sort-Object -Unique
$expected = @{ FW0001 = 7; FW0002 = 2; FW0005 = 4; FW0006 = 2; FW0007 = 2; FW0008 = 3; FW0009 = 2; FW0010 = 2 }
foreach ($code in $expected.Keys) {
    if (@($diagnostics | Select-String "error $code").Count -ne $expected[$code]) {
        $diagnostics | Select-Object -First 12
        throw "Unexpected number of $code diagnostics."
    }
}
$count = ($expected.Values | Measure-Object -Sum).Sum
if ($diagnostics.Count -ne $count) { throw "Unexpected diagnostics: $diagnostics" }
Write-Output "PASS. Compiled and exercised $($blocks.Count) legacy blocks and two compact guide examples; verified $count analyzer diagnostics."
dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.AnalyzerTests/FluentWinUI.AnalyzerTests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Analyzer diagnostics or code fixes failed.' }
