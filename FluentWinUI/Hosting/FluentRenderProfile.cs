namespace FluentWinUI.Hosting;

/// <summary>Controls rendering work and resource budgets. Windows selects the graphics adapter.</summary>
public enum FluentRenderProfile
{
    /// <summary>Renders on demand and follows Windows Energy Saver.</summary>
    Auto,

    /// <summary>Prefers a GPU surface even for simple scenes when the backend is Auto.</summary>
    Performance,

    /// <summary>Reduces the GPU cache budget and limits animation repaints.</summary>
    BatterySaver
}
