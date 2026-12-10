namespace FluentWinUI.Hosting;

/// <summary>Selects the rendering surface used for a Fluent scene.</summary>
public enum FluentRenderBackend
{
    /// <summary>Uses raster rendering unless visible content requests backdrop blur.</summary>
    Auto,
    Raster,
    Gpu
}
