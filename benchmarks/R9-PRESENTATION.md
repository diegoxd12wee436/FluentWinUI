# R9: host/presentation, decision record

Windows 11, VS18/.NET Release x64 unpackaged, 125% DPI, 120 Hz, GTX 1650.
The January 1, 2027 paired XAML reference was reused (not rerun). CPU is
**process CPU milliseconds**, not wall time or GPU time.

| workload | previous XAML CPU (ms) | aspirational CPU target (5x) |
|---|---:|---:|
| 720 scroll steps, 480x400 DIP | 2640.625 | 528.125 |
| 120 text updates | 2031.25 | 406.25 |
| 120 image updates | 328.125 | 65.625 |

The R9 experimental host (not part of this branch) measured scroll GPU
1562.5ms, raster 2281.25ms medians (3 runs), same 720 steps. An idle
720-callback diagnostic with no new paint cost 468.75ms GPU and 484.375ms
raster. Repaint-only (identical static scene) cost 1562.5ms GPU and 2281.25ms
raster. These are different workloads, not values to subtract for claims.

Alternating three native pairs, identical 720/120 update fixtures and GPU.
All pixel sentinel checks passed in a dedicated readback run, which was
excluded from timing. The surface reported EGL_BUFFER_PRESERVED and
EGL_NV_post_sub_buffer; however, successful full posts do not themselves
prove compositor visibility.

| scenario | CPU swap→NV (ms) | p95 swap→NV (ms) | private commit peak (MiB) |
|---|---:|---:|---:|
| scroll | 1906.25 → 1828.125 | 8.477 → 8.516 | 119.77 → 121.73 |
| images | 609.375 → 625 | 8.445 → 8.628 | 125.57 → 126.85 |

Reject NV full post: inconsistent CPU, worse tails/memory, no verified
advantage. WDDM dedicated/shared snapshot varied, not a memory win.
Do not enable an extra ~30 MiB preserved-GPU direct cache; offscreen
experiments do not establish native performance. Reject forced persistent
raster: ~54% fewer UI managed bytes, but ~22% higher CPU in the paired
initial diagnostic. No experimental graphics code has entered this branch.

Reproduce normal Fluent-only workloads with the existing verified test-host
builder, preserving identical DPI, scene, steps and backend:

```powershell
pwsh -File benchmarks/Run-Comparison.ps1 -FluentOnly -Rounds 3
pwsh -File benchmarks/Run-Updates.ps1 -FluentOnly -Text -NoBuild -Rounds 3
pwsh -File benchmarks/Run-Updates.ps1 -FluentOnly -Images -NoBuild -Rounds 3
```

No fresh XAML denominator is implied by `-FluentOnly`. Use previous raw
results only when dimensions, refresh rate, quality and steps match.
Further 5x work needs fewer full compositor submissions or small,
pixel-exact scroll-strip updates, rather than lower resolution or FPS.

## Mixed text gate

The separate megacook/texto branch (e71e412) passes 520 Windows checks
and restores native 120fps cadence, but M5 exact-output CPU remains
22.7% higher in raster and 11.5% higher on the GTX 1650, with higher
private commit. It is not merged into this integration; the existing
text renderer and all previously certified text/Unicode paths remain
unchanged. See the candidate branch for its additional bidi and visible
format glyph corrections and outstanding performance work.
