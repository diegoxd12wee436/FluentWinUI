namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private FluentRenderProfile _renderProfile = FluentRenderProfile.Performance;

    internal FluentRenderProfile RenderProfile
    {
        get => _renderProfile;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (value == FluentRenderProfile.Auto)
                value = FluentRenderProfile.Performance;
            if (_renderProfile == value)
                return;

            bool reselect = _renderProfile == FluentRenderProfile.Performance || value == FluentRenderProfile.Performance;
            _renderProfile = value;
            // Do not recreate a simple Auto/Raster backing store just to change cadence.
            if (reselect && _renderBackend != FluentRenderBackend.Raster &&
                (ActualRenderBackend == FluentRenderBackend.Gpu ||
                 RenderBackendPolicy.UseGpu(_renderBackend, _hasVisibleBlur, _hasVisibleCards)))
                ResetGpuSelection();
            ApplyPowerProfile();
            RequestFrame();
        }
    }

    internal bool IsBatterySaving { get; private set; }

    private long GpuResourceCacheLimit => (IsBatterySaving ? 24L : 48L) * 1024 * 1024;

    private void ApplyPowerProfile()
    {
        bool saving = _renderProfile == FluentRenderProfile.BatterySaver;
        if (IsBatterySaving == saving)
            return;

        IsBatterySaving = saving;
        RequestFrame();
    }
}
