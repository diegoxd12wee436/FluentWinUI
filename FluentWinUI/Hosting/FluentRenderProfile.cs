namespace FluentWinUI.Hosting;

/// <summary>Controls rendering work, resource budgets and performance adapter selection.</summary>
public enum FluentRenderProfile
{
    /// <summary>Renders on demand and follows Windows Energy Saver.</summary>
    Auto,

    /// <summary>Tries discrete then integrated graphics, even for simple scenes when the backend is Auto.</summary>
    Performance,

    /// <summary>Reduces the GPU cache budget and limits animation repaints.</summary>
    BatterySaver
}
