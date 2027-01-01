[CmdletBinding()]
param([switch]$KeepArtifacts)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("fluent-host-package-"+[Guid]::NewGuid().ToString("N"))
$feed = Join-Path $work 'feed'
$consumer = Join-Path $work 'consumer'
$version = '0.0.0-test-' + [Guid]::NewGuid().ToString('N')
New-Item -ItemType Directory -Path $feed,$consumer -Force | Out-Null
$passed = $false
try {
    foreach ($name in 'FluentWinUI.Core','FluentWinUI.Skia','FluentWinUI.Hosting.WinUI') {
        $project = Join-Path $root "$name/$name.csproj"
        dotnet pack $project -c Release -m:1 --output $feed "-p:Version=$version" "-p:PackageVersion=$version" -p:EnableWindowsTargeting=true -p:NuGetAudit=false
        if ($LASTEXITCODE -ne 0) { throw "$name pack failed." }
    }
    Copy-Item (Join-Path $PSScriptRoot 'FluentWinUI.PackageConsumer/*.cs*') -Destination $consumer
    $project = Join-Path $consumer 'FluentWinUI.PackageConsumer.csproj'
    # Unique version prevents restoring an old local Fluent package from the
    # global NuGet cache; third-party dependencies can use the normal cache.
    # Use an explicit per-test config; some Windows SDK combinations
    # interpret an HTTPS --source argument as a relative filesystem path.
    $config = Join-Path $work 'NuGet.Config'
    $escapedFeed = [System.Security.SecurityElement]::Escape($feed)
    @"
<?xml version="1.0" encoding="utf-8"?>
<configuration><packageSources><clear />
    <add key="local" value="$escapedFeed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
</packageSources></configuration>
"@ | Set-Content -LiteralPath $config -Encoding utf8
    dotnet restore $project --configfile $config "-p:FluentPackageVersion=$version" -p:EnableWindowsTargeting=true -p:NuGetAudit=false
    if ($LASTEXITCODE -ne 0) { throw 'Host package consumer restore failed.' }
    $assets = Get-Content (Join-Path $consumer 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    foreach ($name in 'FluentWinUI.Core','FluentWinUI.Skia','FluentWinUI.Hosting.WinUI') {
        if ($assets.libraries["$name/$version"].type -ne 'package') { throw "$name was not resolved as a package." }
    }
    if (@($assets.libraries.Values | Where-Object { $_.type -eq 'project' }).Count -ne 0) { throw 'Consumer has a source project reference.' }
    foreach ($rid in 'win-x64','win-x86','win-arm64') {
        foreach ($file in 'libEGL.dll','libGLESv2.dll','SkiaSharp.Views.WinUI.Native.dll') {
            $package = $assets.libraries['SkiaSharp.NativeAssets.WinUI/4.158.1']
            if ($package.files -notcontains "runtimes/$rid/native/$file") { throw "Missing dependency asset: $rid/$file" }
        }
    }
    dotnet build $project -c Release --no-restore "-p:FluentPackageVersion=$version" -p:EnableWindowsTargeting=true
    if ($LASTEXITCODE -ne 0) { throw 'Host package consumer did not compile.' }
    $negative = @(dotnet build $project -c Release --no-restore "-p:FluentPackageVersion=$version" -p:EnableWindowsTargeting=true -p:Negative=true 2>&1)
    $failed = $LASTEXITCODE -ne 0
    $codes = @([regex]::Matches(($negative -join [Environment]::NewLine),'error\s+([A-Z]{2}\d+)\b') | ForEach-Object {$_.Groups[1].Value} | Sort-Object -Unique)
    if (-not $failed -or $codes.Count -ne 1 -or $codes[0] -ne 'FW0010') { throw "Expected only FW0010: $($negative -join ' ')" }
    Write-Output 'PASS. Host NuGet package-only consumer compiled; analyzer transitive; native dependency assets present. Physical WinUI execution is a separate gate.'
    $passed = $true
} finally {
    if ($KeepArtifacts -or -not $passed) { Write-Output "Host package artifacts: $work" }
    else {
        $resolved = (Resolve-Path -LiteralPath $work).Path
        if ([IO.Path]::GetFileName($resolved).StartsWith('fluent-host-package-')) { Remove-Item -LiteralPath $resolved -Recurse -Force }
    }
}
