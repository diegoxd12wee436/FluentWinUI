# R10 host floor (isolated experiments, not product host)

Base ce458cc, Windows 11 at 125% DPI / 120Hz, Visual Studio 18 MSBuild
Release x64. 480×400 DIP viewport; 720 successive 38-DIP offsets,
ending 27360 (visible indices 720–730). Process CPU, not GPU or DWM
CPU. Private bytes are process commit; WS includes shared pages.
No XAML denominator was rerun.

| proof | CPU ms (median of 3 unless noted) | p95 ms | private peak MiB |
|---|---:|---:|---:|
| WinUI compositor row-pool floor, no glyphs | 671.875 | 8.5105 | 32.92 |
| C# Win32/GDI row-paint floor, no glyphs | 343.75 | 8.7671 | 8.11 |
| C# Win32 + existing Fluent/Skia text rows, one run | 984.375 | 8.8121 | 18.68 |

See R10-HOST-FLOOR.csv for all seven raw metric rows.
All 720 logical offsets validated; WinUI counted unique composition
timestamps (~120.215Hz), Win32 counted 720 WM_PAINTs and 720 unique
DWM refresh opportunities (no missed/duplicate refreshes). These are
not necessarily unique per-window displayed frames. Real-content proof
119.12 opportunities/second, 705208 UI bytes, WS 46.57 MiB, three
exact CPU backing-buffer comparisons to fresh full render (0, 43, 720).
It does not certify compositor pixel readback, pointer/keyboard, UIA,
IME, window accessibility, packaged deployment, GPU drawing, or a
complete Win32 host. No production source path uses these probes.

Prior archived XAML scroll CPU was 2640.625ms; aspirational target
528.125ms. The WinUI synthetic floor exceeds the target in all repeats.
The lighter Win32 synthetic floor leaves ~184ms CPU for content, but
its actual full-content proof exceeded target by ~456ms. Do not claim
5×. The next candidate is retained row strips with exact pixel phases
(38 DIP = 47.5 px at 125%, two steps = 95 px), fallback for arbitrary
layout/effects, before a real optional accessible host. Keep WinUI.

Run the WinUI test-only probe using the existing benchmark test host:
```powershell
. ./benchmarks/TestHost.ps1
$exe = Get-BenchmarkHost
$env:FLUENT_COMPOSITION_FLOOR_REPORT = "$env:TEMP/fluent-composition-floor.json"
& $exe --test-composition-scroll-floor
```

Run the standalone Win32 floor or exact Fluent-content proof:
```powershell
$env:FLUENT_WIN32_FLOOR_REPORT = "$env:TEMP/fluent-win32-floor.json"
dotnet run -c Release --project tests/FluentWinUI.Win32Floor.Tests
$env:FLUENT_WIN32_FLOOR_REPORT = "$env:TEMP/fluent-win32-content.json"
dotnet run -c Release --project tests/FluentWinUI.Win32Floor.Tests -- --fluent
```
