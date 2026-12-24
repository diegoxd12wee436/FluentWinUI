#requires -Version 7.2
# Run from an exported copy after the four series. Does not launch UI or change the reports.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$After, [switch]$CheckHost)
$ErrorActionPreference = 'Stop'
function Assert-Equal($actual,$expected,$label) {
    if ($actual -ne $expected) { throw "$label expected $expected, got $actual" }
}
function Assert-Rejected([scriptblock]$Action, $pattern) {
    try { & $Action | Out-Null } catch {
        if ($_.Exception.Message -notmatch $pattern) { throw }
        return
    }
    throw "Expected rejection matching $pattern"
}

$tables = . "$PSScriptRoot/Measure-Lifecycle.ps1" -After $After
$expectedTables = if (@($tables -match '^Sin muestras de contadores').Count) { 14 } else { 15 }
Assert-Equal @($tables -match '^\| Motor ').Count $expectedTables 'table count'
$normalOnly = & "$PSScriptRoot/Measure-Lifecycle.ps1" -After $After -Include Normal
Assert-Equal @($normalOnly -match '^\| Motor ').Count 6 'separate normal series'
$sample = Read-Data "$After/Normal/Xaml.json"
# Replace values in memory only. Deliberate outliers distinguish the first
# observation, nearest-rank P95, mean, median and extrema over all 20 cycles.
foreach ($c in $sample.cycles) {
    $n = $c.cycle
    $c.openMs = if ($n -eq 1) { 900 } elseif ($n -eq 20) { 39 } else { $n - 1 }
    $c.maxSliceMs = if ($n -eq 1) { 42 } else { 2 }
    $c.openPrivate = if ($n -eq 1) { 90MB } else { $n * 1MB }
    $c.after = 80MB
    $c.settled = 3MB
    $c.focusPending = ($n -in 1,20)
    $c.liveFocusIds = if ($n -in 1,2,4) { 'field0,field1,field2,field3,field4' } else { '' }
}
$sample.survivors = '1:field0','1:field1','2:peer0'
$metrics = Get-LifeMetrics $sample Xaml Normal
$expected = @{firstMs=900;openMs=10;p95=39;openPrivate=11;peak=90;settled=3;maxSlice=42
    pending=2;fiveWith=2;fiveWithout=1;editors=2;peers=1}
foreach ($key in $expected.Keys) { Assert-Equal $metrics[$key] $expected[$key] $key }
Assert-Equal ([math]::Round($metrics.mean,5)) ([math]::Round(210/19,5)) 'mean'
Assert-Rejected { Get-LifeMetrics $sample Xaml GC } 'mismatched'
Assert-Rejected { Get-LifeMetrics $sample Gpu Normal } 'mismatched'
$sample.cycles = $sample.cycles[0..18]
Assert-Rejected { Get-LifeMetrics $sample Xaml Normal } 'Incomplete'
Assert-Rejected { & "$PSScriptRoot/Measure-Lifecycle.ps1" -Before $After -After $After } 'identical source'
Write-Output 'PASS M8 tables, sample windows, controls and invalid inputs'

if ($CheckHost) {
    . "$PSScriptRoot/TestHost.ps1"
    $exe = Get-BenchmarkHost -NoBuild
    $saved = $env:FLUENT_EXPECT_BUILD
    try {
        $env:FLUENT_EXPECT_BUILD = [guid]::NewGuid().ToString()
        Assert-Rejected { Get-BenchmarkHost -NoBuild } 'changed or damaged'
    } finally { $env:FLUENT_EXPECT_BUILD = $saved }
    # Use a unique, empty source in the exported copy. Never replace an existing file.
    $probe = Join-Path $PSScriptRoot "../FluentWinUI.Core/Stale-$([guid]::NewGuid()).cs"
    $file = [IO.File]::Open($probe,'CreateNew','Write')
    $file.Dispose()
    try {
        Assert-Rejected { Get-BenchmarkHost -NoBuild } 'Stale test host'
    } finally { Remove-Item -LiteralPath $probe }
    Assert-Equal (Get-BenchmarkHost -NoBuild) $exe 'verified host after restoration'
    Write-Output 'PASS wrong build ID, stale source and restored identity'
}
