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
                FinishAnimations();
        }
    }

    public void BeginPaintMotionFrame()
    {
        _paintMotionFrame++;
        _hasPaintMotion = false;
    }

    public TimeSpan GetPaintMotionElapsed(in LayoutBox box)
    {
        bool hasMotion = box.Node.Paint is { HasMotion: true } || box.Node.Style.GradientFill is { HasMotion: true } ||
            box.Node.Style.Border is { IsVisible: true, Gradient.HasMotion: true };
        var control = box.Node.Control;
        bool progress = control?.IsProgressIndicator == true;
        if ((!hasMotion && !progress) || !IsVisible(box, box.Bounds))
            return default;

        if (progress)
        {
            if (control!.ProgressSource is { } sample)
            {
                double? previous = control.ProgressValue;
                double? current = ElementControl.NormalizeProgress(sample());
                control.ProgressValue = current;
                if (previous is double from && current is double to && from != to)
                    ControlValueChanged?.Invoke(box.Node, from, to);
            }
            hasMotion |= control!.ProgressValue is null;
        }

        if (!_paintMotionEnabled || !hasMotion)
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
