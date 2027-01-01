namespace FluentWinUI.Hosting;

/// <summary>Controls animation cadence and power budgets independently of rendering backend.</summary>
public enum FluentRenderProfile
{
    /// <summary>Legacy value; normalized to Performance. Kept for binary/source compatibility.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    Auto = 0,

    /// <summary>Paint at compositor cadence while an animation is active; render on demand otherwise.</summary>
    Performance = 1,

    /// <summary>Target 30 animation frames per second and a smaller GPU budget without reducing resolution.</summary>
    BatterySaver = 2
}
