$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$folder = Join-Path $root 'artifacts/api-check/out'
New-Item -Path $folder -ItemType Directory -Force | Out-Null
$project = Join-Path $folder 'ApiCheck.csproj'
$source = Join-Path $folder 'Examples.cs'
$guide = Get-Content -Raw -LiteralPath (Join-Path $root 'CHEATSHEET.md')
$blocks = [regex]::Matches($guide, '(?ms)^```csharp\r?\n(.*?)^```\s*$')
if ($blocks.Count -eq 0) { throw 'No C# examples found.' }
$examples = ($blocks | ForEach-Object { $_.Groups[1].Value }) -join [Environment]::NewLine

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
        scene.Mount(LibraryExample.Build(() => Task.CompletedTask));
        RenderNode Node(string id) => scene.Boxes.ToArray().Single(b => b.Node.Id == id).Node;
        scene.Arrange(800, 1800);
        if (Node("current").Text != "Atlas" || Node("Acepto").Text != "Acepto" ||
            Node("progress").Control?.Value != 35 || !scene.Activate(Node("Siguiente")))
            throw new InvalidOperationException("Initial controls or navigation failed.");
        scene.Arrange(280, 1800);
        if (Node("current").Text != "Bitácora" || !scene.Activate(Node("details")))
            throw new InvalidOperationException("Carousel navigation failed.");
        scene.Arrange(800, 1800);
        if (scene.Boxes.ToArray().Any(b => b.Node.Id == "covers"))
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
    static void Build()
    {
        Panel("grow").Grow(-1);
        Panel("grid").AutoGrid(0);
        Panel("padding").Padding(x: -1);
        ValueSlider("step", 20, step: 0);
        ValueSlider("value", double.NaN);
        ValueSlider("range", 5, max: 3, min: 4);
        Slider("legacy", 2, 2, 1, 2);
        Panel("width").Width(min: 10, max: 5);
        TextBox("input", "Name").Height(max: 4, min: 6);
        Button("run").OnClick(Unsafe);
        Button("unsafe", Unsafe);
    }
}
#endif
'@
Set-Content -LiteralPath $source -Value (@($examples, $probe, $negative) -join [Environment]::NewLine)
dotnet build $project -c Release -v:quiet
if ($LASTEXITCODE -ne 0) { throw 'The cheat sheet did not compile.' }
dotnet run --project $project -c Release --no-build
if ($LASTEXITCODE -ne 0) { throw 'The cheat sheet failed at runtime.' }
$errors = dotnet build $project -c Release --no-restore -p:NegativeTests=true -v:quiet 2>&1
if ($LASTEXITCODE -eq 0) { throw 'The invalid examples compiled.' }
$diagnostics = $errors | Select-String 'error [A-Z]+\d+' | ForEach-Object { $_.Line } | Sort-Object -Unique
$expected = @{ FW0001 = 7; FW0002 = 2; FW0005 = 2 }
foreach ($code in $expected.Keys) {
    if (@($diagnostics | Select-String "error $code").Count -ne $expected[$code]) {
        $diagnostics | Select-Object -First 12
        throw "Unexpected number of $code diagnostics."
    }
}
$count = ($expected.Values | Measure-Object -Sum).Sum
if ($diagnostics.Count -ne $count) { throw "Unexpected diagnostics: $diagnostics" }
Write-Output "PASS. Compiled and exercised $($blocks.Count) C# blocks and verified $count analyzer diagnostics."
dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.AnalyzerTests/FluentWinUI.AnalyzerTests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'The event analyzer or its code fixes failed.' }
