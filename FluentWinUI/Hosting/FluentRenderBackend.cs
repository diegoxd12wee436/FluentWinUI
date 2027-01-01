namespace FluentWinUI.Hosting;

/// <summary>Selects the rendering surface used for a Fluent scene.</summary>
public enum FluentRenderBackend
{
    /// <summary>Uses raster unless visible content requests backdrop blur or hardware GPU cards.</summary>
    Auto,
    Raster,
    Gpu
}

internal static class RenderBackendPolicy
{
    internal static bool UseGpu(FluentRenderBackend backend, bool backdrop, bool hardwareCard) =>
        backend == FluentRenderBackend.Gpu ||
        (backend == FluentRenderBackend.Auto && (backdrop || hardwareCard));
}
