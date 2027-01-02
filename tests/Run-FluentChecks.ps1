[CmdletBinding()]
param([switch]$BuildWinUI, [switch]$DevTools)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    # Check-FluentApi runs AnalyzerTests, compiles guide examples and verifies the compact API index.
    & (Join-Path $PSScriptRoot 'Check-FluentApi.ps1')
    & (Join-Path $PSScriptRoot 'Check-FluentPackage.ps1')
    & (Join-Path $PSScriptRoot 'Check-CompactPackage.ps1')

    dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.Smoke/FluentWinUI.Smoke.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI.Smoke failed.' }
    dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.Smoke/FluentWinUI.Smoke.csproj') -c Release --no-build --no-restore -- --global-properties
    if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI deterministic property checks failed.' }

    dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.FramePacer.Tests/FluentWinUI.FramePacer.Tests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI frame pacing checks failed.' }

    # Portable regression suites for the optional geometry and motion modules.
    $additionalSuites = @(
        'FluentWinUI.MemoryLifetime.Tests/FluentWinUI.MemoryLifetime.Tests.csproj',
        'FluentWinUI.TextCache.Tests/FluentWinUI.TextCache.Tests.csproj',
        'FluentWinUI.R19Input.Tests/FluentWinUI.R19Input.Tests.csproj',
        'FluentWinUI.HostLifetime.Tests/FluentWinUI.HostLifetime.Tests.csproj',
        'FluentWinUI.AdaptiveGrid.Tests/FluentWinUI.AdaptiveGrid.Tests.csproj',
        'FluentWinUI.CrossGrid.Tests/FluentWinUI.CrossGrid.Tests.csproj',
        'FluentWinUI.AlphaFx.Tests/FluentWinUI.AlphaFx.Tests.csproj',
        'FluentWinUI.RichText.Tests/FluentWinUI.RichText.Tests.csproj',
        'FluentWinUI.DragDrop.Tests/FluentWinUI.DragDrop.Tests.csproj',
        'FluentWinUI.Particles.Tests/FluentWinUI.Particles.Tests.csproj',
        'FluentWinUI.Gamepad.Tests/FluentWinUI.Gamepad.Tests.csproj',
        'FluentWinUI.Gamepad.OptOut/FluentWinUI.Gamepad.OptOut.csproj',
        'FluentWinUI.GamepadVisualCross.Tests/FluentWinUI.GamepadVisualCross.Tests.csproj',
        'FluentWinUI.Projection25D.Tests/FluentWinUI.Projection25D.Tests.csproj',
        'FluentWinUI.LayoutAdversarial.Tests/FluentWinUI.LayoutAdversarial.Tests.csproj',
        'FluentWinUI.PointerReentry.Tests/FluentWinUI.PointerReentry.Tests.csproj',
        'FluentWinUI.ImageRender.Tests/FluentWinUI.ImageRender.Tests.csproj',
        'FluentWinUI.AtlasSlice.Tests/FluentWinUI.AtlasSlice.Tests.csproj',
        'FluentWinUI.ChartRender.Tests/FluentWinUI.ChartRender.Tests.csproj',
        'FluentWinUI.RenderReentry.Tests/FluentWinUI.RenderReentry.Tests.csproj',
        'FluentWinUI.Presets.Tests/FluentWinUI.Presets.Tests.csproj',
        'FluentWinUI.PopupOwnership.Tests/FluentWinUI.PopupOwnership.Tests.csproj',
        'FluentWinUI.ClockOwnership.Tests/FluentWinUI.ClockOwnership.Tests.csproj',
        'FluentWinUI.TextPresets.Tests/FluentWinUI.TextPresets.Tests.csproj',
        'FluentWinUI.ScriptScroll.Tests/FluentWinUI.ScriptScroll.Tests.csproj',
        'FluentWinUI.Presets.Tests/CrossStage/CrossStage.csproj',
        'FluentWinUI.AnimationTicks.Tests/FluentWinUI.AnimationTicks.Tests.csproj',
        'FluentWinUI.Keyframes.Tests/FluentWinUI.Keyframes.Tests.csproj',
        'FluentWinUI.StateMotion.Tests/FluentWinUI.StateMotion.Tests.csproj',
        'FluentWinUI.ProgressHUD.Tests/FluentWinUI.ProgressHUD.Tests.csproj',
        'FluentWinUI.SharedNavigation.Tests/FluentWinUI.SharedNavigation.Tests.csproj',
        'FluentWinUI.HorizontalScroll.Tests/FluentWinUI.HorizontalScroll.Tests.csproj',
        'FluentWinUI.GroupPaint.Tests/FluentWinUI.GroupPaint.Tests.csproj',
        'FluentWinUI.VisualCross.Tests/FluentWinUI.VisualCross.Tests.csproj',
        'FluentWinUI.BlurSharing.Tests/FluentWinUI.BlurSharing.Tests.csproj',
        'FluentWinUI.ThemeStyle.Tests/FluentWinUI.ThemeStyle.Tests.csproj',
        'FluentWinUI.GradientCache.Tests/FluentWinUI.GradientCache.Tests.csproj'
    )
    foreach ($suite in $additionalSuites) {
        dotnet run --project (Join-Path $PSScriptRoot $suite) -c Release
        if ($LASTEXITCODE -ne 0) { throw "$suite failed." }
    }

    if ($DevTools) {
        # Developer tooling is opt-in; never referenced by production applications.
        $tool = Join-Path $root 'tools/FluentWinUI.DevTools/FluentWinUI.DevTools.csproj'
        dotnet build $tool -c Release
        if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI.DevTools build failed.' }
        $toolDll = dotnet msbuild $tool -nologo -getProperty:TargetPath -p:Configuration=Release
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $toolDll -PathType Leaf)) {
            throw 'FluentWinUI.DevTools assembly not found.'
        }
        dotnet run --project (Join-Path $PSScriptRoot 'FluentWinUI.DevTools.Tests/FluentWinUI.DevTools.Tests.csproj') -c Release -- $toolDll
        if ($LASTEXITCODE -ne 0) { throw 'FluentWinUI.DevTools checks failed.' }
    }

    if ($BuildWinUI) {
        if (-not $IsWindows) { throw 'The WinUI host build gate requires Windows.' }
        & (Join-Path $PSScriptRoot 'Check-HostPackage.ps1')
        dotnet build (Join-Path $root 'FluentWinUI.Gamepad.WinUI/FluentWinUI.Gamepad.WinUI.csproj') -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Optional gamepad WinUI adapter failed.' }
        # The Release host enables trimming. A RID alone does not imply a self-contained build.
        dotnet build (Join-Path $root 'FluentWinUI/FluentWinUI.csproj') -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64 -p:SelfContained=true
        if ($LASTEXITCODE -ne 0) { throw 'WinUI x64 build failed.' }
    }
    Write-Output 'PASS. Requested FluentWinUI compile, API, package and engine gates.'
}
finally { Pop-Location }
