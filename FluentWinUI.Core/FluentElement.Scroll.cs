namespace FluentWinUI.Core;

public enum ScrollAxis { Vertical }

/// <summary>Stores one scroll container's offset in DIPs across compositions on its UI thread.</summary>
public sealed class ScrollPosition
{
    public ScrollPosition(double offset = 0)
    {
        if (!double.IsFinite(offset) || offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));
        Offset = offset;
    }

    public double Offset { get; internal set; }
    internal double MaximumOffset { get; set; }
}

public partial class FluentElement
{
    private bool _scrolls;
    private ScrollPosition? _scrollPosition;

    public FluentElement Scroll(ScrollPosition? position = null) => Scroll(ScrollAxis.Vertical, position);

    /// <summary>Makes ordinary children scroll inside a vertical viewport.</summary>
    /// <param name="axis">The supported scroll axis.</param>
    /// <param name="position">Optional state to reuse when rebuilding this container.</param>
    public FluentElement Scroll(ScrollAxis axis, ScrollPosition? position = null)
    {
        if (axis != ScrollAxis.Vertical)
            throw new ArgumentOutOfRangeException(nameof(axis));
        if (_virtualList is not null)
            throw new InvalidOperationException("A virtual list already scrolls.");

        _scrolls = true;
        _scrollPosition = position;
        return this;
    }
}
