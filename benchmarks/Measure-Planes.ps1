#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$Soak,
    [switch]$ResultsOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'FluentWinUI/FluentWinUI.csproj'
if (!$ResultsOnly) {
    if (!$IsWindows) { throw 'The TestHost requires Windows.' }
    $null = New-Item -ItemType Directory -Path $OutputDirectory
    $settings = @('-p:Platform=x64','-p:FluentWinUITestHost=true','-p:WindowsPackageType=None',
        '-p:WinAppRunDevTools=off','-p:Configuration=Debug')
    dotnet build $project @settings -v:minimal
    if ($LASTEXITCODE) { throw 'TestHost build failed.' }
    $target = dotnet msbuild $project @settings -getProperty:TargetPath
    if ($LASTEXITCODE) { throw 'Missing TestHost path.' }
    $binary = [IO.Path]::ChangeExtension($target.Trim(),'.exe')
}

function Get-PlanePercentiles([double[]]$Values) {
    [Array]::Sort($Values)
    @(50,95,99) | ForEach-Object { $Values[[int][Math]::Ceiling($_ * $Values.Count / 100) - 1] }
}

foreach ($backend in 'raster','gpu') {
    $raw = Join-Path $OutputDirectory "soak-$backend.csv"
    if (!$ResultsOnly) {
        $arguments = @('--test-motion','--planes',"--$backend")
        if ($Soak) { $arguments += '--soak' }
        $app = Start-Process -FilePath $binary -WindowStyle Hidden -PassThru -ArgumentList $arguments
        if (!$app.WaitForExit(120000)) { throw "Timeout for TestHost $($app.Id)" }
        $prefix = Join-Path ([IO.Path]::GetTempPath()) "FluentWinUI-planes-$($app.Id)"
        $report = Get-Content -LiteralPath "$prefix.txt" -Raw
        if ($app.ExitCode -or $report -notlike "PASS $backend *" -or $report -notmatch '20 pixel comparisons') {
            throw "Invalid backend or verification failure. $report"
        }
        Set-Content -LiteralPath (Join-Path $OutputDirectory "$backend.txt") -Value $report
        Copy-Item -LiteralPath "$prefix.csv" -Destination $raw
    }

    $data = Import-Csv -LiteralPath $raw
    $batches = if ($Soak) { 6 } else { 1 }
    if ($data.Count -ne 180 * (4 + $batches)) { throw "Incomplete $backend series" }
    foreach ($mode in 'flat','projected','incremental','transparent','glass') {
        $count = if ($mode -eq 'glass') { $batches } else { 1 }
        for ($batch = 0; $batch -lt $count; $batch++) {
            $rows = @($data | Where-Object { $_.mode -eq $mode -and [int]$_.batch -eq $batch })
            if ($rows.Count -ne 180) { throw "Incomplete $backend $mode $batch" }
            for ($i = 0; $i -lt $rows.Count; $i++) {
                $r = $rows[$i]
                if ($r.backend -ne $backend -or [int]$r.frame -ne $i -or [double]$r.totalMs -le 0 -or
                    [bool]::Parse($r.partial) -ne ($mode -eq 'incremental')) { throw "Invalid sample $backend $mode $batch $i" }
            }
            $timing = Get-PlanePercentiles $rows.totalMs
            [pscustomobject]@{
                Backend = $backend
                Mode = $mode
                Batch = $batch
                P50 = $timing[0]
                P95 = $timing[1]
                P99 = $timing[2]
                DrawP95 = (Get-PlanePercentiles $rows.drawMs)[1]
                SubmitP95 = (Get-PlanePercentiles $rows.submitMs)[1]
                OverBudget = @($rows | Where-Object { [double]$_.totalMs -gt 1000/60 }).Count
                ManagedBytesPerFrame = ($rows | Measure-Object -Property managedBytes -Average).Average
                PrivateDelta = [long]$rows[0].privateDelta
                SkiaCache = [long]$rows[0].skiaCacheBytes
                GpuCache = [long]$rows[0].gpuCacheBytes
            }
        }
    }
}
