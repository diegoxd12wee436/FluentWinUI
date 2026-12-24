using Microsoft.Windows.System.Power;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private FluentRenderProfile _renderProfile;
    private bool _observingEnergySaver;

    internal FluentRenderProfile RenderProfile
    {
        get => _renderProfile;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_renderProfile == value)
                return;

            bool reselect = _renderProfile == FluentRenderProfile.Performance || value == FluentRenderProfile.Performance;
            _renderProfile = value;
            if (reselect && _renderBackend != FluentRenderBackend.Raster)
                ResetGpuSelection();
            ObserveEnergySaver(_renderer != null && value == FluentRenderProfile.Auto);
            ApplyPowerProfile();
            RequestFrame();
        }
    }

    internal bool IsBatterySaving { get; private set; }

    private void ObserveEnergySaver(bool observe)
    {
        if (_observingEnergySaver == observe) return;
        if (observe)
            PowerManager.EnergySaverStatusChanged += OnEnergySaverChanged;
        else
            PowerManager.EnergySaverStatusChanged -= OnEnergySaverChanged;
        _observingEnergySaver = observe;
    }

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
