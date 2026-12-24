#requires -Version 7.2
# Export the M8 source tree with only the four documented M7 substitutions.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination, [switch]$Final)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = (New-Item -ItemType Directory -Path $Destination).FullName
$projects = 'FluentWinUI','FluentWinUI.Core','FluentWinUI.Skia','tests','benchmarks'
$versions = @('04baf41')
if (!$Final) { $versions += '88ac033' }
foreach ($version in $versions) {
    $paths = if ($version -eq '04baf41') { $projects } else {
        foreach ($file in 'FluentSurface','FluentSurface.Motion','FluentSurface.Power','AngleGpuSurface') {
            "FluentWinUI/Hosting/$file.cs"
        }
    }
    $archive = [IO.Path]::GetTempFileName()
    try {
        git -C $root archive --format=zip "--output=$archive" $version -- @paths
        if ($LASTEXITCODE) { throw "Cannot export $version. Both historical revisions are required." }
        [IO.Compression.ZipFile]::ExtractToDirectory($archive,$target,$true)
    } finally { Remove-Item -LiteralPath $archive }
}
if (!$Final) {
    $angle = Join-Path $target 'FluentWinUI/Hosting/AngleGpuSurface.cs'
    $source = [IO.File]::ReadAllText($angle).ReplaceLineEndings("`n")
    # Bring back only the guarded test counters, never the display lease.
    $hooks = [ordered]@{
        '    private static readonly Dictionary<nint, int> DisplayOwners = [];' = @'
    private static readonly Dictionary<nint, int> DisplayOwners = [];
#if FLUENT_WINUI_TEST_HOST
    [ThreadStatic] internal static long SwapTicks;
    internal static int ActiveDisplays { get { lock (DisplayOwners) return DisplayOwners.Count; } }
#endif
'@
        '        if (Egl.SwapBuffers(_display, _windowSurface) == 0)' = @'
#if FLUENT_WINUI_TEST_HOST
        long swap = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
        if (Egl.SwapBuffers(_display, _windowSurface) == 0)
'@
        '            throw Failure("presentar el cuadro");' = @'
            throw Failure("presentar el cuadro");
#if FLUENT_WINUI_TEST_HOST
        SwapTicks += System.Diagnostics.Stopwatch.GetTimestamp() - swap;
#endif
'@
    }
    foreach ($anchor in $hooks.Keys) {
        if ($source.IndexOf($anchor) -lt 0 -or $source.IndexOf($anchor) -ne $source.LastIndexOf($anchor)) {
            throw "Unexpected 88ac033 instrumentation point: $anchor"
        }
        $source = $source.Replace($anchor,$hooks[$anchor].ReplaceLineEndings("`n"))
    }
    [IO.File]::WriteAllText($angle,$source)
}
foreach ($tool in 'Run-Comparison','Run-Updates','Run-Lifecycle','TestHost','Measure-Lifecycle','Test-BenchmarkTools') {
    Copy-Item -LiteralPath "$PSScriptRoot/$tool.ps1" -Destination "$target/benchmarks"
}
Write-Output $target
