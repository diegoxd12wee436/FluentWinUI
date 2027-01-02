namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    // Layout versions also change on scroll, remount and disposal.
    private long _particleLayoutVersion = -1;
    private bool _hasParticles;
    private float _particleScale;

    /// <summary>Indicates that the arranged scene requests a visible particle layer. Hosts may
    /// use it to select hardware rendering in Performance mode; this does not create a clock.</summary>
    public bool HasVisibleParticles(float deviceScale = 1)
    {
        if (!_paintMotionEnabled || Palette.IsHighContrast || !float.IsFinite(deviceScale) || deviceScale <= 0)
            return false;
        if (_particleLayoutVersion == LayoutVersion && deviceScale == _particleScale && !_hasPlanes)
            return _hasParticles;
        _particleScale = deviceScale;
        _hasParticles = false;
        _particleLayoutVersion = LayoutVersion;
        foreach (ref readonly var box in Boxes)
        {
            if (box.Node.Particles is null || box.IsHidden || box.EffectiveOpacity <= 0 || !box.Node.IsPlaneVisible)
                continue;
            var visible = VisibleBounds(box, box.Bounds);
            double pixels = Math.Ceiling(visible.Width * (double)deviceScale + 2)
                * Math.Ceiling(visible.Height * (double)deviceScale + 2);
            if (pixels <= 1_048_576 && visible.Width > 0 && visible.Height > 0 && !IsClippedByPlaneAncestor(box, visible) && !IsCompletelyCovered(box, visible))
                return _hasParticles = true;
        }
        return false;
    }

    internal bool IsParticleVisible(in LayoutBox box) => IsExposed(box, box.Bounds);

    // Called only after the hardware renderer accepted the region and shader.
    internal double ParticleTime(in LayoutBox box)
    {
        if (!_paintMotionEnabled || box.Node.Particles is not { Speed: > 0 }) return 0;
        if (!_paintTimeSampled)
        {
            _paintMotionTime = _clock.GetTimestamp();
            _paintTimeSampled = true;
        }
        long start = _paintMotionClocks.TryGetValue(box.Node, out var clock) ? clock.Start : _paintMotionTime;
        _paintMotionClocks[box.Node] = (start, _paintMotionFrame);
        _hasPaintMotion = true;
        return _clock.GetElapsedTime(start, _paintMotionTime).TotalSeconds;
    }
}
