namespace FluentWinUI.Core;

public enum DragAxis { Any, Horizontal, Vertical }
public enum SwipeDirection { Left, Right, Up, Down }

/// <summary>Displacement in DIPs and recent velocity in DIPs per second.
/// On projected elements both endpoints use the current plane's inverse, so rotating the plane
/// beneath a stationary pointer does not create a drag.</summary>
public readonly record struct DragGesture(
    float DeltaX, float DeltaY, float VelocityX, float VelocityY, ElementPointerPosition Position);

public partial class FluentElement
{
    private DragBinding? _drag;
    private SwipeBinding[] _swipes = [];

    /// <summary>
    /// Handles motion once it reaches the threshold on the selected axis. The other axis still
    /// contributes to the reported displacement and velocity. A recognized drag consumes the click.
    /// </summary>
    /// <param name="onMove">Called for pointer moves after recognition.</param>
    /// <param name="onEnd">Called when a recognized drag is released, even outside the element.</param>
    /// <param name="onCancel">Called if a recognized drag loses its target or capture.</param>
    /// <param name="axis">A single-axis drag requires that axis to dominate.</param>
    /// <param name="threshold">Minimum movement on the dominant axis in DIPs.</param>
    public FluentElement OnDrag(Action<DragGesture> onMove, Action<DragGesture>? onEnd = null,
        Action? onCancel = null, DragAxis axis = DragAxis.Any, float threshold = 8)
    {
        ArgumentNullException.ThrowIfNull(onMove);
        if (!Enum.IsDefined(axis))
            throw new ArgumentOutOfRangeException(nameof(axis));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threshold);
        if (!float.IsFinite(threshold))
            throw new ArgumentOutOfRangeException(nameof(threshold));

        _drag = new(onMove, onEnd, onCancel, axis, threshold);
        return this;
    }

    /// <summary>
    /// Invokes an action on release when movement in the registered direction reaches the minimum
    /// distance in DIPs. Registering the same direction again replaces its previous action.
    /// </summary>
    public FluentElement OnSwipe(SwipeDirection direction, Action action, float minimumDistance = 32)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumDistance);
        if (!float.IsFinite(minimumDistance))
            throw new ArgumentOutOfRangeException(nameof(minimumDistance));

        _swipes = [.. _swipes.Where(binding => binding.Direction != direction), new(direction, action, minimumDistance)];
        return this;
    }
}

internal sealed record DragBinding(Action<DragGesture> Move, Action<DragGesture>? End, Action? Cancel,
    DragAxis Axis, float Threshold);

internal readonly record struct SwipeBinding(SwipeDirection Direction, Action Action, float MinimumDistance);
