namespace FluentWinUI.Core;

internal readonly record struct VirtualListDefinition(int ItemCount, float ItemHeight, Func<int, FluentElement> CreateItem)
{
    internal double Extent => (double)ItemCount * ItemHeight;
}

public sealed partial class FluentElement
{
    private VirtualListDefinition? _virtualList;

    /// <summary>Creates a vertical list of uniform rows and builds items as they approach the viewport.</summary>
    /// <remarks>Each realized row is retained by its item index. Its element ID does not determine its position.</remarks>
    public static FluentElement VirtualList(string id, int itemCount, float itemHeight,
        Func<int, FluentElement> createItem)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        // A list smaller than one DIP per row could materialize millions of subpixel items at once.
        if (!float.IsFinite(itemHeight) || itemHeight < 1)
            throw new ArgumentOutOfRangeException(nameof(itemHeight));
        ArgumentNullException.ThrowIfNull(createItem);
        return new FluentElement(id)
        {
            _virtualList = new VirtualListDefinition(itemCount, itemHeight, createItem)
        };
    }
}
