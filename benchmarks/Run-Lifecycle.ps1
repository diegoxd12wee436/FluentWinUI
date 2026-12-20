# Run in a dedicated PowerShell session on an active desktop.
[CmdletBinding()]
param(
    [ValidateSet('Xaml','Raster','Gpu')][string[]]$Modes = @('Xaml','Raster','Gpu'),
    [switch]$Collect,
    [switch]$ObserveRendered,
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
$env:FluentWinUITestHost = 'true'
$env:FLUENT_LIFE_GC = if ($Collect) { '1' } else { '0' }
$env:FLUENT_LIFE_RENDERED = if ($ObserveRendered) { '1' } else { '0' }
$project = 'FluentWinUI/FluentWinUI.csproj'
$directory = Join-Path ([IO.Path]::GetTempPath()) ("FluentLife-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $directory | Out-Null
Write-Output "Reports $directory"
if (!$NoBuild) {
    dotnet build $project -c Release --nologo -v:q
    if ($LASTEXITCODE) { throw 'Test build failed.' }
}
$target = dotnet msbuild $project -p:Configuration=Release -getProperty:TargetPath -nologo
if ($LASTEXITCODE) { throw 'Cannot resolve test host.' }
$exe = [IO.Path]::ChangeExtension(@($target)[-1], '.exe')
$flags = @{ Xaml = ''; Raster = ' --raster'; Gpu = ' --gpu' }
$scales = $null
foreach ($mode in $Modes) {
    $env:FLUENT_LIFE_REPORT = Join-Path $directory "$mode.json"
    $test = Start-Process -FilePath $exe -ArgumentList ('--compare-lifecycle' + $flags[$mode]) -WindowStyle Hidden -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(180)
    $counters = '\GPU Process Memory(*)\Dedicated Usage', '\GPU Process Memory(*)\Shared Usage'
    $gpuSamples = if ($Collect) {
        while (!$test.WaitForExit(750)) {
            if ([DateTime]::UtcNow -gt $deadline) { throw "$mode timeout $($test.Id)" }
            $sample = Get-Counter -Counter $counters -ErrorAction SilentlyContinue
            foreach ($item in $sample.CounterSamples) {
                if ($item.InstanceName -like "pid_$($test.Id)_*" -and $item.Status -in 0,1) {
                    [pscustomobject]@{ utc=$item.Timestamp.ToUniversalTime().ToString('o')
                        adapter=$item.InstanceName; counter=$item.Path.Split('\')[-1]; bytes=$item.CookedValue }
                }
            }
        }
    }
    if (!$test.WaitForExit(180000)) { throw "$mode timeout $($test.Id)" }
    if ($gpuSamples) { $gpuSamples | Export-Csv -LiteralPath (Join-Path $directory "$mode-memory.csv") }
    if ($test.ExitCode) { throw "$mode exit $($test.ExitCode)" }
    $data = Get-Content -LiteralPath $env:FLUENT_LIFE_REPORT -Raw | ConvertFrom-Json
    $cycles = $data.cycles
    if ($data.error) { throw "$mode cycle $($cycles.Count) $($data.error)" }
    if ($cycles.Count -ne 20 -or $data.pid -ne $test.Id -or $data.mode -ne $mode -or $data.collect -ne [bool]$Collect -or
        $data.observeRendered -ne [bool]$ObserveRendered -or $data.restDisplays -ne 0) {
        throw "$mode invalid series"
    }
    $path = ($cycles | ForEach-Object { "$($_.scale)/$($_.restoreScale)/$($_.resizedScale)" }) -join ','
    if (!$scales) { $scales = $path }
    if ($path -ne $scales) { throw "$mode screen scales changed" }
    foreach ($i in 0..19) {
        $c = $cycles[$i]
        if ($c.cycle -ne ($i+1) -or $c.automation -ne [bool]($i % 2) -or $c.beforeCloseEditors -ne 50 -or
            $c.yields -lt 2 -or $c.maxSliceMs -le 0 -or $c.openMs -le 0 -or $c.restoreMs -le 0 -or $c.minFrames -gt 0 -or $c.scale -le 0 -or
            ($ObserveRendered -and ($null -eq $c.idleRendered -or $null -eq $c.minRendered -or $null -eq $c.closedRendered)) -or
            ($mode -eq 'Gpu' -and (!$c.gpu -or $c.gpu -match 'WARP|SwiftShader|Basic Render' -or $c.gpu -ne $cycles[0].gpu -or
                $c.adapter -ne $cycles[0].adapter -or $c.displays -ne 1))) {
            throw "$mode invalid sample $($c.cycle), minimized frames $($c.minFrames), GPU $($c.gpu)"
        }
    }
    $warm = @($cycles[1..19].openMs | Sort-Object)
    Write-Output ("{0} first {1:F2} ms, warm median {2:F2} ms, rest {3:F2} MiB, roots {4}, editor/peer refs {5}" -f
        $mode,$cycles[0].openMs,$warm[9],($data.restPrivate / 1MB),$data.restRoots,$data.survivors.Count)
}
