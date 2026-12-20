# Run from the repo root in a dedicated PowerShell process.
[CmdletBinding()]
param([ValidateRange(1, 100)][int]$Rounds = 3, [switch]$Images, [switch]$Text, [switch]$InputTest, [switch]$HostTest,
      [switch]$InspectHost)
if ($InspectHost) {
    $HostTest = $true
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes -ErrorAction Stop
}
if (@($Images, $Text, $InputTest, $HostTest).Where({ $_ }).Count -gt 1) { throw 'Choose one scenario.' }
$ErrorActionPreference = 'Stop'
$project = 'FluentWinUI/FluentWinUI.csproj'
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
$env:FluentWinUITestHost = 'true'
$scenario = if ($HostTest) { 'Host' } elseif ($InputTest) { 'Input' } elseif ($Text) { 'Text' } elseif ($Images) { 'Images' } else { 'Updates' }
$directory = Join-Path ([IO.Path]::GetTempPath()) ("Fluent$scenario-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $directory | Out-Null
Write-Output "Reports $directory"
dotnet build $project -c Release --nologo -v:q
if ($LASTEXITCODE) { throw 'Test build failed.' }
$target = dotnet msbuild $project -p:Configuration=Release -getProperty:TargetPath -nologo
if ($LASTEXITCODE) { throw 'Cannot resolve test host.' }
$exe = [IO.Path]::ChangeExtension(@($target)[-1], '.exe')
$modes = 'Xaml', 'Raster', 'Gpu'
$flags = @{ Xaml = ''; Raster = ' --raster'; Gpu = ' --gpu' }
$timeout = if ($InputTest) { 120000 } else { 60000 }
$scale = $null
$gpu = $null
for ($i = 0; $i -lt $Rounds; $i++) {
    for ($j = 0; $j -lt 3; $j++) {
        $mode = $modes[($i + $j) % 3]
        $env:FLUENT_UPDATE_REPORT = Join-Path $directory "$($i+1)-$mode.json"
        if ($InspectHost) { $env:FLUENT_HOST_INSPECT = "$env:FLUENT_UPDATE_REPORT.ready" }
        $process = Start-Process -FilePath $exe -ArgumentList ("--compare-" + $scenario.ToLowerInvariant() + $flags[$mode]) -WindowStyle Hidden -PassThru
        if ($InspectHost) {
            try {
                $deadline = [DateTime]::UtcNow.AddSeconds(45)
                do {
                    if ($process.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "Missing $mode inspection window." }
                    Start-Sleep -Milliseconds 100
                } until (Test-Path -LiteralPath $env:FLUENT_HOST_INSPECT)
                $handle = [long](Get-Content -LiteralPath $env:FLUENT_HOST_INSPECT -Raw)
                $window = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$handle)
                $condition = [System.Windows.Automation.PropertyCondition]::new(
                    [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'field0')
                $field = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
                $value = $field.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                $textPattern = $field.GetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern)
                if ($field.Current.Name -ne 'Campo 1' -or !$field.Current.HasKeyboardFocus -or
                    $field.Current.ControlType -ne [System.Windows.Automation.ControlType]::Edit -or
                    $value.Current.Value -ne 'Edición 日 🧭 119' -or $textPattern.GetSelection()[0].GetText(-1) -ne 'dic') {
                    throw "Invalid UIA editor in $mode. Name $($field.Current.Name), focus $($field.Current.HasKeyboardFocus), value $($value.Current.Value), selection $($textPattern.GetSelection()[0].GetText(-1))"
                }
                Write-Output "$mode UIA PASS (Edit, name, focus, Value, Text selection)"
            } finally {
                if (Test-Path -LiteralPath $env:FLUENT_HOST_INSPECT) { Remove-Item -LiteralPath $env:FLUENT_HOST_INSPECT }
                Remove-Item Env:FLUENT_HOST_INSPECT
            }
        }
        if (!$process.WaitForExit($timeout)) { throw "Probe $($process.Id) timed out." }
        if ($process.ExitCode -ne 0) { throw "$mode exit $($process.ExitCode)." }
        $data = Get-Content -LiteralPath $env:FLUENT_UPDATE_REPORT -Raw | ConvertFrom-Json
        $valid = if ($HostTest) {
                     $cases = if ($mode -eq 'Xaml') { 'open,edit,focus,scroll,peers,remove,close' }
                              else { 'open,edit,focus,scroll,peers,arrange,remove,close' }
                     ($data.case -join ',') -eq $cases
                 }
                 elseif ($InputTest) { $data.Count -eq 5 -and ($data.case -join ',') -eq 'tab,reverse,arrows,pointer,paint' }
                 elseif ($Text) { $data.Count -eq 1 -and $data[0].case -eq 'text' -and $data[0].firstMs -gt 0 }
                 elseif ($Images) { $data.Count -eq 1 -and $data[0].case -eq 'images' -and $data[0].firstMs -gt 0 }
                 else { $data.Count -eq 2 -and $data[0].case -eq 'fixed' -and $data[1].case -eq 'variable' }
        if (!$valid) {
            throw "$mode invalid report: $data"
        }
        foreach ($p in $data) {
            if (!$scale) { $scale = $p.scale }
            $batch = ($InputTest -and $p.case -ne 'paint') -or ($HostTest -and $p.case -in 'peers','arrange')
            $expected = if ($batch) { 512 } elseif ($HostTest -and $p.case -in 'open','close') { 1 }
                        elseif ($HostTest -and $p.case -eq 'remove') { 10 } else { 120 }
            if ($p.mode -ne $mode -or $p.steps -ne $expected -or $scale -ne $p.scale -or
                $p.cpuMs -lt 0 -or (!$batch -and !$HostTest -and $p.cpuMs -eq 0) -or $p.elapsedMs -le 0) {
                throw "Invalid $mode sample: $p"
            }
            if ($batch -and ($p.yields -lt 15 -or $p.maxSliceMs -le 0)) { throw "Missing UI yields: $p" }
            if ($mode -eq 'Gpu') {
                if (!$gpu) { $gpu = $p.gpu }
                if (!$gpu -or $p.gpu -ne $gpu -or $gpu -match 'WARP|SwiftShader|Basic Render') {
                    throw "Unexpected GPU $($p.gpu)"
                }
            }
            $detail = if ($HostTest -and $p.case -eq 'close') {
                if ($p.editors -or $p.peers) {
                    Write-Warning "$mode after close: $($p.remainingIds), late editors $($p.lateEditors), late peers $($p.latePeers)"
                }
                "editors $($p.editors), peers $($p.peers)"
            } elseif ($HostTest -and $batch) {
                "yields $($p.yields), longest batch $($p.maxSliceMs) ms"
            } elseif ($HostTest) { "UI bytes $($p.bytes)" } else { "painted $($p.painted)" }
            Write-Output "$mode $($p.case) CPU $($p.cpuMs) ms, P95 $([math]::Round($p.p95Ms,5)) ms, $detail"
        }
    }
}
