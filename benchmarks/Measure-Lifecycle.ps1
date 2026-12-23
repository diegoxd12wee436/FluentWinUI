#requires -Version 7.2
# Recalculate M8 using only the specified output folders.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$After, [string]$Before,
    [ValidateSet('Normal','GC','Rendered','Scroll')]
    [string[]]$Include = @('Normal','GC','Rendered','Scroll')
)
$ErrorActionPreference = 'Stop'
$engines = 'Xaml','Raster','Gpu'
$culture = [Globalization.CultureInfo]::GetCultureInfo('es-ES')

function Read-Data($path) {
    Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}

function Get-LifeMetrics($report, $engine, $series) {
    $cycles = $report.cycles
    if ($report.error -or $report.mode -ne $engine -or $report.pid -le 0 -or
        $report.collect -ne ($series -eq 'GC') -or $report.observeRendered -ne ($series -eq 'Rendered') -or
        $cycles.Count -ne 20 -or $report.restDisplays -ne 0 -or $null -eq $report.survivors) {
        throw "Incomplete or mismatched $series/$engine"
    }
    foreach ($i in 0..19) {
        $c = $cycles[$i]
        if ($c.cycle -ne ($i+1) -or $c.automation -ne [bool]($i%2) -or $c.beforeCloseEditors -ne 50 -or
            $c.openMs -le 0 -or $c.restoreMs -le 0 -or $c.maxSliceMs -le 0 -or $c.yields -lt 2 -or
            $c.scale -le 0 -or $c.restoreScale -le 0 -or $c.resizedScale -le 0 -or $c.minFrames -gt 0 -or
            ($engine -eq 'Gpu' -and (!$c.gpu -or $c.gpu -match 'WARP|SwiftShader|Basic Render' -or
                $c.displays -ne 1 -or $c.gpu -ne $cycles[0].gpu -or $c.adapter -ne $cycles[0].adapter))) {
            throw "Invalid sample $series/$engine cycle $($i+1)"
        }
    }
    if ($series -eq 'Rendered') {
        $counts = @{}
        foreach ($phase in 'idleRendered','minRendered','closedRendered') {
            $values = @($cycles | ForEach-Object {
                if ($null -eq $_.$phase -or $_.$phase -lt 0) { throw "Missing $phase" }
                $_.$phase
            } | Sort-Object)
            $counts[$phase] = "$($values[0])–$($values[-1])"
        }
        return $counts
    }
    $first = $cycles[0]
    $warm = $cycles[1..19]
    $m = @{
        launchMs=$report.launchMs; launchCpuMs=$report.launchCpuMs; launchPrivate=$report.launchPrivate/1MB
        firstMs=$first.openMs; firstCpu=$first.openCpuMs; before=$first.before/1MB
        restPrivate=$report.restPrivate/1MB; windows=$report.restWindows; roots=$report.restRoots
        editors=@($report.survivors -match '^\d+:field\d+$').Count
        peers=@($report.survivors -match '^\d+:peer\d+$').Count
        fiveWithout=0; fiveWith=0; pending=0
    }
    foreach ($key in 'launchMs','launchCpuMs','launchPrivate','restPrivate','restWindows','restRoots') {
        if ($null -eq $report.$key -or $report.$key -lt 0) { throw "Invalid $key in $series/$engine" }
    }
    foreach ($key in 'openMs','openCpuMs','openBytes','restoreMs','focusReadyMs','closeMs',
        'liveCpuMs','closeCpuMs','idleCpuMs','minCpuMs','openPrivate','minPrivate','settled') {
        $values = foreach ($c in $warm) {
            if ($null -eq $c.$key -or $c.$key -lt 0) { throw "Invalid $key in $series/$engine" }
            $c.$key
        }
        $m[$key] = @($values | Sort-Object)[9]
        if ($key -in 'openPrivate','minPrivate','settled') { $m[$key] /= 1MB }
    }
    $stats = $warm | Measure-Object -Property openMs -Maximum -Average
    $m.p95 = $stats.Maximum # ceil(0.95 * 19) = 19
    $m.mean = $stats.Average
    $m.peak = ($cycles | Measure-Object openPrivate -Maximum).Maximum / 1MB
    $m.maxSlice = ($cycles | Measure-Object maxSliceMs -Maximum).Maximum
    foreach ($c in $cycles) {
        if ($null -eq $c.focusPending -or $null -eq $c.liveFocusIds) { throw 'Missing focus sample' }
        if ($c.focusPending) { $m.pending++ }
        if ($c.liveFocusIds -eq 'field0,field1,field2,field3,field4') {
            if ($c.automation) { $m.fiveWith++ } else { $m.fiveWithout++ }
        }
    }
    return $m
}

function Get-AdapterPeaks($file,$processId) {
    $peaks = @{}
    if (Test-Path -LiteralPath $file) {
        Import-Csv -LiteralPath $file | ForEach-Object {
            if ($_.adapter -notmatch "^pid_$($processId)_luid_(0x[0-9a-f]+_0x[0-9a-f]+)_phys_\d+$") {
                throw "Wrong PID or adapter in $file"
            }
            $key = "$($Matches[1]) $($_.counter)"
            if ($_.counter -notin 'Shared Usage','Dedicated Usage' -or !$_.bytes -or [double]$_.bytes -lt 0) {
                throw "Invalid counter in $file"
            }
            $peaks[$key] = [math]::Max([double]$peaks[$key],([double]$_.bytes/1MB))
        }
    }
    return $peaks
}

function Read-Version($root) {
    $result = @{ Normal=@{}; GC=@{}; Rendered=@{}; Scroll=@{}; Memory=@{} }
    foreach ($series in 'Normal','GC','Rendered','Scroll') {
        if ($series -notin $Include) { continue }
        $dir = Join-Path $root $series
        $id = Read-Data "$dir/host.identity"
        if (!$id.build -or !$id.source -or !$id.payload -or $id.config -notlike '*-p:FluentWinUITestHost=true*') {
            throw "Missing test host identity in $dir"
        }
        if (!$result.identity) { $result.identity = $id }
        foreach ($key in 'build','source','sdk','config','payload') {
            if ($id.$key -cne $result.identity.$key) { throw "Mixed host builds in $root" }
        }
        foreach ($engine in $engines) {
            if ($series -eq 'Scroll') {
                $s = Read-Data "$dir/1-$engine.json"
                if (!$result.scrollScale) { $result.scrollScale=$s.scale }
                if ($s.error -or $s.mode -ne $engine -or $s.stepMs.Count -ne 720 -or $s.offset -ne 27360 -or
                    $s.cpuMs -le 0 -or $s.elapsedMs -le 0 -or $s.scale -le 0 -or $s.scale -ne $result.scrollScale) {
                    throw "Invalid scroll report $engine"
                }
                $result.Scroll[$engine] = @{ cpuMs=$s.cpuMs; elapsedMs=$s.elapsedMs
                    p95=@($s.stepMs | Sort-Object)[683]; arrangeMs=$s.arrangeMs; drawMs=$s.drawMs }
                continue
            }
            $data = Read-Data "$dir/$engine.json"
            $result[$series][$engine] = Get-LifeMetrics $data $engine $series
            $path = ($data.cycles | ForEach-Object { "$($_.scale)/$($_.restoreScale)/$($_.resizedScale)" }) -join ','
            if (!$result.scales) { $result.scales=$path; $result.scrollScale=$data.cycles[0].scale }
            if ($path -ne $result.scales) { throw "Different display scales in $dir" }
            if ($engine -eq 'Gpu') {
                $device = "$($data.cycles[0].gpu) $($data.cycles[0].adapter)"
                if (!$result.device) { $result.device=$device }
                if ($result.device -ne $device) { throw "Different GPU in $dir" }
            }
            if ($series -eq 'GC') { $result.Memory[$engine] = Get-AdapterPeaks "$dir/$engine-memory.csv" $data.pid }
        }
    }
    return $result
}

function Write-Table($series, [System.Collections.IDictionary]$columns) {
    '| Motor | ' + ($columns.Values -join ' | ') + ' |'
    '| --- |' + (' ---: |' * $columns.Count)
    foreach ($engine in $engines) {
        $cells = foreach ($key in $columns.Keys) {
            $pair = foreach ($version in $versions) {
                $value = $version[$series][$engine][$key]
                if ($null -eq $value) { if ($series -eq 'Memory') { 'sin muestra' } else { '—' } }
                elseif ($value -is [string]) { $value }
                elseif ($key -in 'openBytes','pending','windows','roots','editors','peers','fiveWithout','fiveWith') {
                    $value.ToString('F0',$culture)
                } else { $value.ToString('F2',$culture) }
            }
            $pair -join ' → '
        }
        "| $engine | " + ($cells -join ' | ') + ' |'
    }
    ''
}

$versions = @(
    if ($Before) { Read-Version $Before }
    Read-Version $After
)
if ($Before -and ($versions[0].scales -ne $versions[1].scales -or $versions[0].scrollScale -ne $versions[1].scrollScale -or
    $versions[0].device -ne $versions[1].device -or
    $versions[0].identity.sdk -ne $versions[1].identity.sdk -or $versions[0].identity.source -eq $versions[1].identity.source)) {
    throw 'Incomparable runs or identical source trees.'
}
'# M8 · ' + (($versions | ForEach-Object { $_.identity.build }) -join ' → ')
''
foreach ($series in 'Normal','GC') {
    if ($series -notin $Include) { continue }
    "## $series"
    ''
    Write-Table $series ([ordered]@{launchMs='Inicio ms';launchCpuMs='CPU inicio ms';launchPrivate='Privada al iniciar MiB';firstMs='Primera ventana ms';firstCpu='CPU primera ms'})
    Write-Table $series ([ordered]@{openMs='Reapertura ms';p95='P95 ms';openCpuMs='CPU al abrir ms';openBytes='Bytes UI al abrir';restoreMs='Restauración ms';focusReadyMs='Foco verificado ms';closeMs='Cierre ms'})
    Write-Table $series ([ordered]@{liveCpuMs='CPU con ventana';closeCpuMs='CPU cierre';idleCpuMs='CPU reposo';minCpuMs='CPU minimizada';maxSlice='Tanda máxima';pending='Foco pendiente'})
    Write-Table $series ([ordered]@{before='Antes de montar';openPrivate='Al abrir';peak='Máxima al abrir';minPrivate='Minimizada';settled='Tras cerrar';restPrivate='Reposo final'})
    Write-Table $series ([ordered]@{windows='Ventanas finales';roots='Raíces finales';editors='Editores finales';peers='Peers finales';fiveWithout='Cinco sin UIA';fiveWith='Cinco con UIA'})
    Write-Table $series ([ordered]@{mean='Media de reapertura ms'})
}
if ('GC' -in $Include) {
    '## Memoria de adaptador · máximos muestreados en MiB'
    ''
    $counters = [ordered]@{}
    foreach ($version in $versions) {
        foreach ($engine in $engines) {
            foreach ($key in ($version.Memory[$engine].Keys | Sort-Object)) { $counters[$key]=$key }
        }
    }
    if ($counters.Count) { Write-Table Memory $counters } else { 'Sin muestras de contadores.'; '' }
}
if ('Rendered' -in $Include) {
    '## Rendered · mínimo–máximo en 20 ciclos'
    ''
    Write-Table Rendered ([ordered]@{idleRendered='Visible';minRendered='Minimizada';closedRendered='Tras cerrar'})
}
if ('Scroll' -in $Include) {
    '## Scroll · ms'
    ''
    Write-Table Scroll ([ordered]@{cpuMs='CPU';elapsedMs='Duración';p95='P95 de paso';arrangeMs='Layout instrumentado';drawMs='Dibujo'})
}
