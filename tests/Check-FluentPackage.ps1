[CmdletBinding()]
param([switch]$KeepArtifacts)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repo = Split-Path $PSScriptRoot -Parent
$work = Join-Path ([IO.Path]::GetTempPath()) ("fluent-package-" + [Guid]::NewGuid().ToString('N'))
$feed = Join-Path $work 'feed'
$cache = Join-Path $work 'packages'
$consumer = Join-Path $work 'consumer'
$project = Join-Path $consumer 'Consumer.csproj'
$version = '0.0.0-local'
$passed = $false
New-Item -ItemType Directory -Path $feed, $consumer | Out-Null

try {
    dotnet pack (Join-Path $repo 'FluentWinUI.Core/FluentWinUI.Core.csproj') -c Release -m:1 `
        --output $feed "-p:PackageVersion=$version" -p:NuGetAudit=false
    if ($LASTEXITCODE -ne 0) { throw 'Core pack failed.' }

    $package = [IO.Compression.ZipFile]::OpenRead((Join-Path $feed "FluentWinUI.Core.$version.nupkg"))
    try {
        $names = @($package.Entries.FullName)
        if ($names -cnotcontains 'lib/net10.0/FluentWinUI.Core.dll' -or
            $names -cnotcontains 'analyzers/dotnet/cs/FluentWinUI.Analyzers.dll' -or
            $names -cnotcontains 'README.md') {
            throw "Missing package assets: $($names -join ', ')"
        }
        $dlls = @($names | Where-Object { $_ -like '*.dll' })
        if ($dlls.Count -ne 2) { throw "Unexpected DLLs: $($dlls -join ', ')" }
    }
    finally { $package.Dispose() }

    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="FluentWinUI.Core" Version="$version" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $project -Encoding utf8

    $source = Join-Path $consumer 'Program.cs'
    @'
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;

int saves = 0;
Task SaveAsync()
{
    saves++;
    return Task.CompletedTask;
}

var scene = new RenderScene();
Panel("form").Child(Button("save").Text("Guardar").OnClick(SaveAsync)).Apply(scene);
scene.Arrange(400, 200);
foreach (var box in scene.Boxes)
{
    if (box.Node.Id != "save") continue;
    if (!scene.Activate(box.Node) || saves != 1 || box.Node.AsyncAction?.Status != ActivationStatus.Succeeded)
        throw new InvalidOperationException("Button handler did not run once.");
    Console.WriteLine("PASS. Consumer executed the packaged API.");
    return;
}
throw new InvalidOperationException("Missing mounted button.");
'@ | Set-Content -LiteralPath $source -Encoding utf8

    dotnet restore $project --source $feed --packages $cache -p:NuGetAudit=false
    if ($LASTEXITCODE -ne 0) { throw 'Clean consumer restore failed.' }
    dotnet build $project -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Valid consumer failed to build.' }
    dotnet run --project $project --no-build -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Valid consumer failed to run.' }

    @'
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
var form = Panel("form").Child(Button("save"), TextBox("save", "Nombre"));
Console.WriteLine(form);
'@ | Set-Content -LiteralPath $source -Encoding utf8

    $negative = @(dotnet build $project -c Release --no-restore 2>&1)
    $failed = $LASTEXITCODE -ne 0
    $codes = @([regex]::Matches(($negative -join "`n"), '\berror\s+([A-Z]{2}\d+)\b') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
    if (-not $failed -or $codes.Count -ne 1 -or $codes[0] -ne 'FW0010') {
        $negative | Write-Output
        throw 'Expected only FW0010 from the package-loaded analyzer.'
    }
    $negative | Where-Object { $_ -match '\berror\s+FW0010\b' } | Select-Object -First 1 | Write-Output
    Write-Output 'PASS. Package-only consumer rejected duplicate IDs with FW0010.'
    $passed = $true
}
finally {
    if ($passed -and -not $KeepArtifacts) { Remove-Item -LiteralPath $work -Recurse -Force }
    else { Write-Output "Temporary package test files: $work" }
}
