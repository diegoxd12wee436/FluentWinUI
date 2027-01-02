namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private readonly Dictionary<RenderNode, (long Start, uint Frame)> _paintMotionClocks = [];
    private uint _paintMotionFrame;
    private long _paintMotionTime;
    private bool _hasPaintMotion;
    private bool _paintTimeSampled;
    private bool _paintMotionEnabled = true;

    /// <summary>Determines whether paint motions play. Disabled finite tracks draw their final pose; loops draw their initial pose.</summary>
    public bool PaintMotionEnabled
    {
        get => _paintMotionEnabled;
        set
        {
            _paintMotionEnabled = value;
            if (!value)
                FinishAnimations();
            if (_hasPlanes) SamplePlanes(_clock.GetTimestamp(), true);
        }
    }

    public void BeginPaintMotionFrame()
    {
        if (_hasPlanes)
        {
            _paintMotionTime = _clock.GetTimestamp();
            SamplePlanes(_paintMotionTime, true);
        }
        _paintMotionFrame++;
        _paintTimeSampled = _hasPlanes;
        _hasPaintMotion = false;
    }

    public TimeSpan GetPaintMotionElapsed(in LayoutBox box)
    {
        if (box.Node.CycleSeconds > 0) box.Node.ElapsedSeconds = 0;
        bool hasMotion = box.Node.CycleSeconds > 0 || box.Node.Paint is { HasMotion: true } || box.Node.Style.GradientFill is { HasMotion: true } ||
            box.Node.Style.Border is { IsVisible: true, Gradient.HasMotion: true };
        var control = box.Node.Control;
        bool progress = control?.IsProgressIndicator == true;
        var stateMotion = box.Node.Paint?.StateMotion;
        if ((!hasMotion && !progress && stateMotion is null) || !IsVisible(box, box.Bounds))
            return default;

        if (stateMotion is not null)
        {
            _sampledStateMotion = true;
            bool play = _paintMotionEnabled && !_bindingsDetached;
            if (play && !_paintTimeSampled && stateMotion.NeedsTimestamp(plane: false))
            {
                _paintMotionTime = _clock.GetTimestamp();
                _paintTimeSampled = true;
            }
            _hasPaintMotion |= stateMotion.Update(plane: false, _clock, _paintMotionTime, play);
        }

        if (progress)
        {
            double? previous = control!.ProgressValue;
            if (control.ProgressSource is { } sample)
            {
                long version = LayoutVersion;
                double? current = ElementControl.NormalizeProgress(sample());
                if (version != LayoutVersion) return default;
                control.ProgressValue = current;
                if (previous is double from && current is double to && from != to)
                    ControlValueChanged?.Invoke(box.Node, from, to);
                if (version != LayoutVersion) return default;
            }
            if (control.ProgressVisual is { Appearance.TrailDuration: > 0 } visual)
            {
                if (_paintMotionEnabled && !_paintTimeSampled && visual.RequiresTimestamp(previous, control.ProgressValue))
                {
                    _paintMotionTime = _clock.GetTimestamp();
                    _paintTimeSampled = true;
                }
                // No extra timer or per-node clock dictionary for the damage trail:
                // it stores only its own retarget timestamp and shares the frame clock.
                _hasPaintMotion |= visual.UpdateTrail(previous, control.ProgressValue, _clock,
                    _paintMotionTime, _paintMotionFrame, _paintMotionEnabled);
            }
            hasMotion |= control.ProgressValue is null;
        }

        if (!_paintMotionEnabled || !hasMotion)
            return default;

        if (!_paintTimeSampled)
        {
            _paintMotionTime = _clock.GetTimestamp();
            _paintTimeSampled = true;
        }
        long start = _paintMotionClocks.TryGetValue(box.Node, out var motion) ? motion.Start :
            KeyframeStart(box.Node);
        _paintMotionClocks[box.Node] = (start, _paintMotionFrame);
        var elapsed = _clock.GetElapsedTime(start, _paintMotionTime);
        if (box.Node.Geometry is { Delay: > 0 } g)
            elapsed = TimeSpan.FromMilliseconds(Math.Max(0, elapsed.TotalMilliseconds - g.Delay));
        box.Node.RecordMotionElapsed(elapsed);
        if (box.Node.CycleSeconds > 0)
            box.Node.ElapsedSeconds = elapsed.TotalSeconds;
        _hasPaintMotion |= box.Node.CycleSeconds > 0 || progress && control!.ProgressValue is null ||
            box.Node.Paint?.NeedsFrames(elapsed, box.Node.CompletedMotionElapsed) == true || box.Node.Style.GradientFill?.NeedsFrames(elapsed, box.Node.CompletedMotionElapsed) == true ||
            box.Node.Style.Border is { IsVisible: true, Gradient: { } border } && border.NeedsFrames(elapsed, box.Node.CompletedMotionElapsed);
        // Keep the clock for visible tracks even after completion, so a later redraw
        // (including a dirty-region repaint) retains their final pose.
        return elapsed;
    }

    private long KeyframeStart(RenderNode node)
    {
        // A projected keyframe's geometry is sampled from its mount timestamp.
        // Use that timestamp for its paint tracks too, avoiding a different phase
        // if Arrange and the first Draw occur on different composition frames.
        // Legacy (non-keyframe) animations keep their first-visible-paint clock.
        if (node.Geometry is { Flat: false } g && (node.Paint?.HasKeyframes == true ||
            node.Style.GradientFill?.HasKeyframes == true || node.Style.Border.Gradient?.HasKeyframes == true ||
            node.Plane?.MotionX?.HasKeyframes == true || node.Plane?.MotionY?.HasKeyframes == true))
            return g.Start;
        return _paintMotionTime;
    }

    // A render callback replaced its geometry. Notify the host only after the
    // renderer has unwound its frame state; never retry synchronously in Draw.
    internal void RequestPaintRestart() => RequestLayout();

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
