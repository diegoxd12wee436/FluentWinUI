namespace FluentWinUI.Core;

public partial class FluentElement
{
    private DragPayload? _dragSource;
    private DropBinding? _dropTarget;

    /// <summary>Moves typed data inside this surface. Optional preview is a small label following the pointer.
    /// The data is delivered only by a completed drop; onCancel runs for a recognized drag which did not drop.
    /// Space starts a keyboard drag; Enter/Space drops and Escape cancels.</summary>
    public FluentElement DragSource<T>(T data, string? preview = null, Action? onCancel = null,
        float threshold = 8)
    {
        if (!float.IsFinite(threshold) || threshold < 1)
            throw new ArgumentOutOfRangeException(nameof(threshold));
        _dragSource = new DragPayload<T>(data, preview, onCancel, threshold);
        return this;
    }

    /// <summary>Accepts matching payload types, including an optional predicate. The action owns application data:
    /// moving a card, swapping slots or reordering items does not mutate the view tree behind the caller.</summary>
    public FluentElement DropTarget<T>(Action<T> onDrop, Func<T, bool>? accepts = null)
    {
        ArgumentNullException.ThrowIfNull(onDrop);
        _dropTarget = new DropBinding<T>(onDrop, accepts);
        return this;
    }

    private void ValidateDragDrop()
    {
        if (_dragSource is null && _dropTarget is null) return;
        if (this is FluentTextBox || _controlFactory is not null || _virtualList is not null ||
            _radioGroup is not null)
            throw new InvalidOperationException("Put DragSource/DropTarget on an ordinary wrapper, not inside a native input, control or virtual-list definition.");
        if (_dragSource is not null && (_drag is not null || _swipes.Length != 0 || _plane?.DragRotate == true))
            throw new InvalidOperationException("DragSource owns the drag gesture. Use a separate handle for OnDrag, OnSwipe or DragRotate.");
    }
}

internal abstract record DragPayload(string? Preview, Action? Cancel, float Threshold);
internal sealed record DragPayload<T>(T Value, string? Label, Action? OnCancel, float Distance)
    : DragPayload(Label, OnCancel, Distance);

internal abstract class DropBinding
{
    internal abstract bool Accepts(DragPayload source);
    internal abstract void Drop(DragPayload source);
}

internal sealed class DropBinding<T>(Action<T> onDrop, Func<T, bool>? accepts) : DropBinding
{
    internal override bool Accepts(DragPayload source) => source is DragPayload<T> value &&
        (accepts?.Invoke(value.Value) ?? true);
    internal override void Drop(DragPayload source) => onDrop(((DragPayload<T>)source).Value);
}

public sealed partial class RenderNode
{
    internal DragPayload? DragSource { get; init; }
    internal DropBinding? DropTarget { get; init; }
}
