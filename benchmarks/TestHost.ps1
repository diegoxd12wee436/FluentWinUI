#requires -Version 7.2
# Dot-source from a benchmark. No configuration is exported to the caller.
function Get-TreeDigest([string]$Root, [string[]]$Paths) {
    $lines = foreach ($relative in ($Paths | Sort-Object -CaseSensitive -Culture en-US -Unique)) {
        $file = Join-Path $Root $relative
        "$relative $((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash)"
    }
    if (!$lines) { throw "Empty input set in $Root" }
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($lines -join "`n")))
}

function Get-HostSources([string]$Root) {
    # Include local changes and untracked inputs, even in an exported source tree.
    $pending = [Collections.Generic.Stack[string]]::new()
    $analyzers = Join-Path $Root 'FluentWinUI.Analyzers'
    if (Test-Path -LiteralPath $analyzers -PathType Container) { $pending.Push($analyzers) }
    foreach ($dir in 'FluentWinUI','FluentWinUI.Core','FluentWinUI.Skia','tests/FluentWinUI.WinUI.Smoke') {
        $pending.Push((Join-Path $Root $dir))
    }
    $files = while ($pending.Count) {
        foreach ($entry in Get-ChildItem -LiteralPath $pending.Pop() -Force) {
            if ($entry.PSIsContainer) {
                if ($entry.Name -notin 'bin','obj','.vs','.git','artifacts','AppPackages') {
                    $pending.Push($entry.FullName)
                }
            } else { [IO.Path]::GetRelativePath($Root,$entry.FullName) }
        }
    }
    $files += 'tests/FluentWinUI.Smoke/Program.ImageBenchmarks.cs','benchmarks/TestHost.ps1'
    foreach ($dir in '.','tests','tests/FluentWinUI.Smoke') {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $Root $dir) -File -Force) {
            if ($file.Name -match '\.(props|targets|rsp)$|^(global\.json|NuGet\.config|\.editorconfig)$') {
                $files += [IO.Path]::GetRelativePath($Root,$file.FullName)
            }
        }
    }
    Get-TreeDigest $Root $files
}

function Get-HostPayload([string]$Directory) {
    foreach ($file in 'FluentWinUI.exe','FluentWinUI.dll','FluentWinUI.Core.dll','FluentWinUI.Skia.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $Directory $file) -PathType Leaf)) { throw "Missing test host file $file" }
    }
    $files = Get-ChildItem -LiteralPath $Directory -Recurse -File -Force |
        ForEach-Object { [IO.Path]::GetRelativePath($Directory,$_.FullName) }
    Get-TreeDigest $Directory $files
}

function Get-BenchmarkHost([switch]$NoBuild, [string]$ReportDirectory) {
    $ErrorActionPreference = 'Stop'
    $root = Split-Path -Parent $PSScriptRoot
    if ((Get-Location).Path -ne $root) { throw "Run from $root" }
    $project = 'FluentWinUI/FluentWinUI.csproj'
    $store = Join-Path $root 'artifacts/benchmark-host'
    $stamp = Join-Path $store 'identity.json'
    $sdk = dotnet --version
    if ($LASTEXITCODE) { throw 'Cannot identify .NET SDK.' }
    $properties = @('-p:Configuration=Release','-p:Platform=x64','-p:RuntimeIdentifier=win-x64',
        '-p:WindowsPackageType=None','-p:EnableWinAppRunSupport=false','-p:FluentWinUITestHost=true',
        "-p:ArtifactsPath=$store",'-p:ArtifactsBinOutputName=out')
    $config = $properties -join ' '
    $source = Get-HostSources $root
    if ($NoBuild) {
        if (!(Test-Path -LiteralPath $stamp -PathType Leaf)) { throw 'No verified test host. Run without -NoBuild.' }
        $identity = Get-Content -LiteralPath $stamp -Raw | ConvertFrom-Json
        if ($identity.source -cne $source -or $identity.config -cne $config -or $identity.sdk -cne $sdk) {
            throw 'Stale test host (sources, SDK or configuration). Run without -NoBuild.'
        }
    } else {
        if (Test-Path -LiteralPath $stamp) { Remove-Item -LiteralPath $stamp }
        dotnet build $project @properties --no-incremental --nologo -v:q | Out-Host
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        $target = dotnet msbuild $project @properties -getProperty:TargetPath -nologo
        if ($LASTEXITCODE) { throw 'Cannot resolve test host.' }
        $identity = [ordered]@{ source=$source; sdk=$sdk; config=$config
            directory=[IO.Path]::GetDirectoryName(@($target)[-1]); build=[guid]::NewGuid().ToString() }
        if ((Get-HostSources $root) -cne $source) { throw 'Build inputs changed during compilation.' }
    }
    $dir = [IO.Path]::GetFullPath($identity.directory)
    if (!$dir.StartsWith("$store\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Test host outside isolated output.' }
    $digest = Get-HostPayload $dir
    if ($NoBuild) {
        if ($identity.payload -cne $digest -or ($env:FLUENT_EXPECT_BUILD -and $identity.build -ne $env:FLUENT_EXPECT_BUILD)) {
            throw 'Test host changed or damaged. Run without -NoBuild.'
        }
    } else {
        $identity.payload = $digest
        $identity | ConvertTo-Json | Set-Content -LiteralPath $stamp
    }
    if ($ReportDirectory) {
        $identity | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $ReportDirectory 'host.identity')
    }
    Write-Host "Test host $($identity.build) (reuse=$($NoBuild.IsPresent))"
    Join-Path $dir 'FluentWinUI.exe'
}
