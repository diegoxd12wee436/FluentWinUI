# Run in a dedicated PowerShell session from the repository root.
[CmdletBinding()]
param([ValidateRange(1, 100)][int]$Rounds = 5, [switch]$NoBuild, [string]$OutputDirectory, [switch]$FluentOnly)
$ErrorActionPreference = 'Stop'
$directory = if ($OutputDirectory) { $OutputDirectory }
             else { Join-Path ([IO.Path]::GetTempPath()) ("FluentComparison-" + [guid]::NewGuid()) }
$directory = (New-Item -ItemType Directory -Path $directory).FullName
Write-Output "Reports $directory"

. "$PSScriptRoot/TestHost.ps1"
$exe = Get-BenchmarkHost -NoBuild:$NoBuild -ReportDirectory $directory
$hasRepo = (git rev-parse --show-toplevel 2>$null) -eq ($PWD.Path -replace '\\','/')
$metadata = [ordered]@{
    revision = if ($hasRepo) { git rev-parse HEAD }
    dirty = if ($hasRepo) { [bool](git status --porcelain) }
    binary = (Get-FileHash -LiteralPath $exe).Hash
    date = [DateTimeOffset]::Now.ToString('o')
    configuration = 'Release x64, unpackaged'
    cpu = $env:PROCESSOR_IDENTIFIER
    displayAdapters = Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue |
        Select-Object Name,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate
    powerPlan = powercfg /getactivescheme
}
$metadata | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $directory 'environment.json') -Encoding utf8

$modes = if ($FluentOnly) { 'Raster', 'Gpu' } else { 'Xaml', 'Raster', 'Gpu' }
$arguments = @{ Xaml = '--test-scroll-xaml'; Raster = '--compare-scroll --raster'; Gpu = '--compare-scroll --gpu' }
$results = @()
$scale = $null
$gpu = $null
for ($i = 0; $i -lt $Rounds; $i++) {
    for ($j = 0; $j -lt $modes.Count; $j++) {
        $mode = $modes[($i + $j) % $modes.Count]
        $env:FLUENT_SCROLL_REPORT = Join-Path $directory "$($i+1)-$mode.json"
        $process = Start-Process -FilePath $exe -ArgumentList $arguments[$mode] -WindowStyle Hidden -PassThru
        if (-not $process.WaitForExit(90000)) { throw "Probe $($process.Id) timed out." }
        if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $env:FLUENT_SCROLL_REPORT)) {
            throw "Probe $mode failed. Exit $($process.ExitCode)."
        }
        $p = Get-Content -LiteralPath $env:FLUENT_SCROLL_REPORT -Raw | ConvertFrom-Json
        if ($p.error) { throw $p.error }
        if ($null -eq $scale) { $scale = $p.scale }
        if ($mode -eq 'Gpu') {
            if (!$gpu) { $gpu = $p.gpu }
            if (!$gpu -or $p.gpu -ne $gpu -or $gpu -match 'WARP|SwiftShader|Basic Render') {
                throw "Invalid or changed GPU $($p.gpu)"
            }
        }
        if ($p.pid -ne $process.Id -or $p.mode -ne $mode -or $p.scale -ne $scale -or
            $p.width -ne 480 -or $p.height -ne 400 -or $p.offset -ne 27360 -or
            $p.first -ne 720 -or $p.last -ne 730 -or $p.stepMs.Count -ne 720 -or $p.cpuMs -le 0 -or
            ($mode -ne "Xaml" -and $p.renderedFrames -lt 720)) {
            throw "Incomparable sample $($env:FLUENT_SCROLL_REPORT)"
        }
        $times = @($p.stepMs | Sort-Object)
        $row = [pscustomobject]@{
            round = $i+1; mode = $mode; cpuMs = $p.cpuMs; elapsedMs = $p.elapsedMs
            p50 = $times[359]; p95 = $times[683]; p99 = $times[712]
            uiBytes = $p.uiBytes; initialMiB = $p.initialBytes / 1MB; peakMiB = $p.peakBytes / 1MB
            realized = $p.realizedPeak; extra = $p.extraTicks; renderedFrames = $p.renderedFrames
        }
        $results += $row
        Write-Output ("Round {0} {1} CPU {2:F1} ms, elapsed {3:F1} ms" -f $row.round,$mode,$p.cpuMs,$p.elapsedMs)
    }
}
$results | Export-Csv -LiteralPath (Join-Path $directory 'steps.csv') -Encoding utf8
function Get-ComparisonMedian($values) {
    $sorted = @($values | Sort-Object)
    ($sorted[[int][math]::Floor(($sorted.Count - 1)/2)] + $sorted[[int][math]::Floor($sorted.Count/2)]) / 2
}
$summary = foreach ($mode in $modes) {
    $samples = @($results | Where-Object mode -eq $mode)
    $stats = [ordered]@{ mode = $mode }
    foreach ($key in 'cpuMs','elapsedMs','p50','p95','p99','uiBytes','initialMiB','peakMiB','realized','extra') {
        $stats[$key] = Get-ComparisonMedian $samples.$key
    }
    if ($mode -eq 'Xaml') { $reference = $stats }
    if (!$FluentOnly) {
        $stats.cpuRatio = $reference.cpuMs / $stats.cpuMs
        $stats.elapsedRatio = $reference.elapsedMs / $stats.elapsedMs
    }
    [pscustomobject]$stats
}
$summary | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $directory 'summary.json') -Encoding utf8
$summary | Format-Table mode,cpuMs,elapsedMs,cpuRatio,elapsedRatio,peakMiB
