namespace FluentWinUI.Hosting;

public sealed partial class FluentHost
{
    /// <summary>Provides elapsed animation ticks from this host's compositor and effective render profile.
    /// The participant is initially inactive. Dispose it when its view is no longer needed.
    /// Standard Fluent motion and preset adapters already use the host cadence.</summary>
    public AnimationTickLease CreateAnimationTick(Action<TimeSpan> advance) => Surface.CreateAnimationTick(advance);
}
