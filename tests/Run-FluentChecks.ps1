[CmdletBinding()]
param([switch]$BuildWinUI)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    # Check-FluentApi also runs AnalyzerTests and compiles the five guide views.
    & (Join-Path $PSScriptRoot 'Check-FluentApi.ps1')
    & (Join-Path $PSScriptRoot 'Check-FluentPackage.ps1')

    dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.Smoke/FluentWinUI.Smoke.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI.Smoke failed.' }

    if ($BuildWinUI) {
        if (-not $IsWindows) { throw 'The WinUI host build gate requires Windows.' }
        dotnet build (Join-Path $root 'FluentWinUI/FluentWinUI.csproj') -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
        if ($LASTEXITCODE -ne 0) { throw 'WinUI x64 build failed.' }
    }
    Write-Output 'PASS. Requested FluentWinUI compile, API, package and engine gates.'
}
finally { Pop-Location }
