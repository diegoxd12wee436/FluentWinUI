# Text cache budgets

Ordinary text, badges, and rich inline fragments share one renderer-owned cache: at most 512 runs and an estimated 4 MiB of UTF-16 key, line and glyph storage; width-fitting entries have a separate estimated 512 KiB limit and at most 128 entries. `SkiaRenderer.EstimatedTextCacheBytes` reports the sum of these estimates. It is **not** a measurement of process private bytes, native Skia allocations, installed fonts, or GPU memory.

An ordinary label above 4096 UTF-16 code units still measures and draws with the same text layout and font logic, but its run/fit key is not retained. The temporary line data and native text blobs are scoped to measurement/drawing; a large paste no longer leaves a large cached label resident. For a document with frequently changing long paragraphs, use the native multiline editor or separate paragraphs; those longer transient labels cost additional layout/shaping when redrawn. The existing font and HarfBuzz source-cache limits remain independent of this estimate.

Run `dotnet run -c Release --project tests/FluentWinUI.TextCache.Tests` to verify bounds, repeated oversized raster equality and zero allocations on the warmed ordinary short-label draw path.
