namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private readonly Dictionary<RenderNode, (long Start, uint Frame)> _paintMotionClocks = [];
    private uint _paintMotionFrame;
    private long _paintMotionTime;
    private bool _hasPaintMotion;
    private bool _paintMotionEnabled = true;

    /// <summary>Determines whether paint motions play. Disabled motions draw their initial values.</summary>
    public bool PaintMotionEnabled
    {
        get => _paintMotionEnabled;
        set
        {
            _paintMotionEnabled = value;
            if (!value)
                StopPaintMotion();
        }
    }

    public void BeginPaintMotionFrame()
    {
        _paintMotionFrame++;
        _hasPaintMotion = false;
    }

    public TimeSpan GetPaintMotionElapsed(in LayoutBox box)
    {
        if (!_paintMotionEnabled ||
            (box.Node.Paint is not { HasMotion: true } && box.Node.Style.GradientFill is not { HasMotion: true }) ||
            !IsVisible(box, box.Bounds))
            return default;

        if (!_hasPaintMotion)
        {
            _paintMotionTime = _clock.GetTimestamp();
            _hasPaintMotion = true;
        }
        long start = _paintMotionClocks.TryGetValue(box.Node, out var motion) ? motion.Start : _paintMotionTime;
        _paintMotionClocks[box.Node] = (start, _paintMotionFrame);
        return _clock.GetElapsedTime(start, _paintMotionTime);
    }

    public void EndPaintMotionFrame()
    {
        foreach (var (node, motion) in _paintMotionClocks)
            if (motion.Frame != _paintMotionFrame)
                _paintMotionClocks.Remove(node);
    }

    private void StopPaintMotion()
    {
        _paintMotionClocks.Clear();
        _hasPaintMotion = false;
    }
}
