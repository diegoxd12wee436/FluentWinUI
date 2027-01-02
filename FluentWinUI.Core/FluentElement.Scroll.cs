namespace FluentWinUI.Core;

public enum ScrollAxis { Vertical, Horizontal }

/// <summary>Stores one scroll container's offset in DIPs across compositions on its UI thread.</summary>
public sealed class ScrollPosition : StateSource
{
    public ScrollPosition(double offset = 0)
    {
        if (!double.IsFinite(offset) || offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));
        Offset = offset;
    }

    public double Offset { get; internal set; }
    public double MaximumOffset { get; internal set; }
    private double _published;

    /// <summary>Scroll fraction from 0 to 1, or zero if content fits. Observable in Fluent text/visibility bindings.</summary>
    public double Progress
    {
        get { RecordRead(); return Fraction; }
    }

    private double Fraction => MaximumOffset > 0 ? Math.Clamp(Offset / MaximumOffset, 0, 1) : 0;
    internal bool HasProgressChange => _published != Fraction;
    internal void PublishProgress()
    {
        double fraction = Fraction;
        if (_published == fraction) return;
        _published = fraction;
        Notify();
    }
}

public partial class FluentElement
{
    private bool _scrolls;
    private ScrollAxis _scrollAxis;
    private ScrollPosition? _scrollPosition;

    public FluentElement Scroll(ScrollPosition? position = null) => Scroll(ScrollAxis.Vertical, position);

    /// <summary>Makes ordinary children scroll inside a viewport along the specified axis.</summary>
    /// <param name="axis">The supported scroll axis.</param>
    /// <param name="position">Optional state to reuse when rebuilding this container.</param>
    public FluentElement Scroll(ScrollAxis axis, ScrollPosition? position = null)
    {
        if (axis is not (ScrollAxis.Vertical or ScrollAxis.Horizontal))
            throw new ArgumentOutOfRangeException(nameof(axis));
        if (_virtualList is not null)
            throw new InvalidOperationException("A virtual list already scrolls.");

        _scrolls = true;
        _scrollAxis = axis;
        _scrollPosition = position;
        return this;
    }
}
