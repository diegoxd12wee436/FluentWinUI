# Mixed text candidate: correctness passed, performance gate pending

This branch is intentionally separate from megacook/integration. Mixed
bidirectional/fallback rendering improves correct fitting labels and
preserves visible Unicode format signs. Paragraph-level mixed overflow
remains outside the certified scope.

Windows Release (125% DPI, 120Hz, GTX 1650), identical 24-label M5 fixture,
120 steps and 4440 painted boxes. Three alternating pairs per backend.
The old-overflow fixture has exact raster parity in the portable oracle;
therefore the remaining cold CPU/memory cost is not an acceptable speed
tradeoff for the default integration. No XAML was rerun.

| backend | Original CPU ms | Final B CPU ms | Private commit peak MiB old → B |
|---|---:|---:|---:|
| Raster | 687.50 | 843.75 (+22.7%) | 47.27 → 51.43 |
| GTX 1650 | 812.50 | 906.25 (+11.5%) | 136.57 → 147.07 |

Median p95 remains near 8.4ms and wall time near 1003ms. The first mixed
candidate had 2.5x+ CPU regression; bounded shaping scratch and exact
width proofs recover cadence. Stage B also corrects the control-format
defect from Stage A. Windows 520/520 independent glyph/cache/fit checks
(521 on Linux due a Linux-only emoji assertion).

Keep this as an opt-in research branch pending further general performance
work. Main/integration keep previous text implementation and do not ship
mixed bidi support prematurely.
