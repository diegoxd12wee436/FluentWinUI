using Microsoft.Windows.System.Power;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private FluentRenderProfile _renderProfile;

    internal FluentRenderProfile RenderProfile
    {
        get => _renderProfile;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_renderProfile == value)
                return;

            _renderProfile = value;
            ApplyPowerProfile();
            RequestFrame();
        }
    }

    internal bool IsBatterySaving { get; private set; }

    private long GpuResourceCacheLimit => (IsBatterySaving ? 24L : 48L) * 1024 * 1024;

    private void OnEnergySaverChanged(object? sender, object args) =>
        DispatcherQueue.TryEnqueue(ApplyPowerProfile);

    private void ApplyPowerProfile()
    {
        bool saving = _renderProfile == FluentRenderProfile.BatterySaver ||
            (_renderProfile == FluentRenderProfile.Auto && _renderer is not null &&
                PowerManager.EnergySaverStatus == EnergySaverStatus.On);
        if (IsBatterySaving == saving)
            return;

        IsBatterySaving = saving;
        RequestFrame();
    }
}
