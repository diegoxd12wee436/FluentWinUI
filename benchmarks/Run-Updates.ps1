# Run from the repo root in a dedicated PowerShell process.
[CmdletBinding()]
param([ValidateRange(1, 100)][int]$Rounds = 3)
$ErrorActionPreference = 'Stop'
$project = 'FluentWinUI/FluentWinUI.csproj'
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
$env:FluentWinUITestHost = 'true'
$directory = Join-Path ([IO.Path]::GetTempPath()) ("FluentUpdates-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $directory | Out-Null
Write-Output "Reports $directory"
dotnet build $project -c Release --nologo -v:q
if ($LASTEXITCODE) { throw 'Test build failed.' }
$target = dotnet msbuild $project -p:Configuration=Release -getProperty:TargetPath -nologo
if ($LASTEXITCODE) { throw 'Cannot resolve test host.' }
$exe = [IO.Path]::ChangeExtension(@($target)[-1], '.exe')
$modes = 'Xaml', 'Raster', 'Gpu'
$flags = @{ Xaml = ''; Raster = ' --raster'; Gpu = ' --gpu' }
$scale = $null
$gpu = $null
for ($i = 0; $i -lt $Rounds; $i++) {
    for ($j = 0; $j -lt 3; $j++) {
        $mode = $modes[($i + $j) % 3]
        $env:FLUENT_UPDATE_REPORT = Join-Path $directory "$($i+1)-$mode.json"
        $process = Start-Process -FilePath $exe -ArgumentList ("--compare-updates" + $flags[$mode]) -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(60000)) { throw "Probe $($process.Id) timed out." }
        if ($process.ExitCode -ne 0) { throw "$mode exit $($process.ExitCode)." }
        $data = Get-Content -LiteralPath $env:FLUENT_UPDATE_REPORT -Raw | ConvertFrom-Json
        if ($data.Count -ne 2 -or $data[0].case -ne 'fixed' -or $data[1].case -ne 'variable') {
            throw "$mode invalid report: $data"
        }
        foreach ($p in $data) {
            if (!$scale) { $scale = $p.scale }
            if ($p.mode -ne $mode -or $p.steps -ne 120 -or $scale -ne $p.scale -or $p.cpuMs -le 0) {
                throw "Invalid $mode sample: $p"
            }
            if ($mode -eq 'Gpu') {
                if (!$gpu) { $gpu = $p.gpu }
                if (!$gpu -or $p.gpu -ne $gpu -or $gpu -match 'WARP|SwiftShader|Basic Render') {
                    throw "Unexpected GPU $($p.gpu)"
                }
            }
            Write-Output "$mode $($p.case) CPU $($p.cpuMs) ms, P95 $([math]::Round($p.p95Ms,2)) ms, painted $($p.painted)"
        }
    }
}
