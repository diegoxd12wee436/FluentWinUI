[CmdletBinding()]
param([switch]$KeepArtifacts)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$repo=Split-Path $PSScriptRoot -Parent
$work=Join-Path ([IO.Path]::GetTempPath()) ("fluent-compact-package-"+[Guid]::NewGuid().ToString('N'))
$feed=Join-Path $work 'feed'
$cache=Join-Path $work 'packages'
$project=Join-Path $work 'Consumer.csproj'
$source=Join-Path $work 'Program.cs'
New-Item -ItemType Directory -Path $feed -Force | Out-Null
$passed=$false
try {
    dotnet pack (Join-Path $repo 'FluentWinUI.Core/FluentWinUI.Core.csproj') -c Release -m:1 --output $feed -p:PackageVersion=0.0.0-local -p:NuGetAudit=false
    if($LASTEXITCODE -ne 0){throw 'Compact Core pack failed.'}
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="FluentWinUI.Core" Version="0.0.0-local" /></ItemGroup>
</Project>
'@ | Set-Content -LiteralPath $project -Encoding utf8
    @'
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;
int clicks=0;
var scene=new RenderScene();
VStack(gap:8,
    Text("Dashboard",size:24,id:"title"),
    HStack(gap:9,Circle(32,"#A98DFF"),Text("READY",size:10,color:ThemeColor.Muted)),
    Overlay(Circle(32,"#62E2C9").Place(left:4,top:4),
        Card("semantic").Size(130,56).Glass().Center().Child(Text("Aurora"))).Height(70),
    Chart(30,50,43,70).Bars().Line().Height(138),
    Button("Guardar",()=>clicks++,id:"save")).Pad(12).Apply(scene);
scene.Arrange(400,400);
foreach(var box in scene.Boxes)
{
    if(box.Node.Id!="save") continue;
    if(!scene.Activate(box.Node)||clicks!=1) throw new InvalidOperationException("Compact click failed.");
    Console.WriteLine("PASS. Packaged Fluent compact consumer, canonical import and real scene.");
    return;
}
throw new InvalidOperationException("Missing compact button.");
'@ | Set-Content -LiteralPath $source -Encoding utf8
    dotnet restore $project --source $feed --packages $cache -p:NuGetAudit=false
    if($LASTEXITCODE -ne 0){throw 'Compact package-only restore failed.'}
    dotnet build $project -c Release --no-restore
    if($LASTEXITCODE -ne 0){throw 'Compact consumer failed build.'}
    dotnet run --project $project -c Release --no-build --no-restore
    if($LASTEXITCODE -ne 0){throw 'Compact consumer failed run.'}
    @'
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;
var scene = new RenderScene();
VStack(Text("First",id:"dup").Pad(2), Text("Second",id:"dup").Align(Center,Start)).Apply(scene);
'@ | Set-Content -LiteralPath $source -Encoding utf8
    $negative=@(dotnet build $project -c Release --no-restore 2>&1)
    $failed=$LASTEXITCODE -ne 0
    $negativeText=$negative -join [Environment]::NewLine
    $codes=@([regex]::Matches($negativeText,'error\s+([A-Z]{2}\d+)\b') |
        ForEach-Object {$_.Groups[1].Value} | Sort-Object -Unique)
    if(-not $failed -or $codes.Count -ne 1 -or $codes[0] -ne 'FW0010'){throw "Expected only FW0010: $($negative -join ' ')"}
    Write-Output 'PASS. Packaged compact analyzer catches duplicate IDs through typed aliases.'
    $passed=$true
}
finally {
    if($KeepArtifacts -or -not $passed){Write-Output "Compact package artifacts: $work"}
    else {
        $resolved=(Resolve-Path -LiteralPath $work).Path
        $expectedParent=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
        if([IO.Path]::GetDirectoryName($resolved) -eq $expectedParent -and [IO.Path]::GetFileName($resolved).StartsWith('fluent-compact-package-')) {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        } else { Write-Output "Preserving unexpected artifact location: $resolved" }
    }
}
