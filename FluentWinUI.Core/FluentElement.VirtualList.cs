namespace FluentWinUI.Core;

internal readonly record struct VirtualListDefinition(int ItemCount, float ItemHeight, Func<int, RenderNode> CreateRow)
{
    internal double Extent => (double)ItemCount * ItemHeight;
}

public partial class FluentElement
{
    private VirtualListDefinition? _virtualList;

    /// <summary>Creates a vertical list of uniform rows and builds items as they approach the viewport.</summary>
    /// <remarks>Each realized row is retained by its item index. Its element ID does not determine its position.</remarks>
    public static FluentElement VirtualList(string id, int itemCount, double itemHeight,
        Func<int, FluentElement> createItem)
    {
        ArgumentNullException.ThrowIfNull(createItem);
        return CreateVirtualList(id, itemCount, itemHeight, index =>
            createItem(index)?.CreateNode() ??
                throw new InvalidOperationException($"The virtual list '{id}' returned a null row at index {index}."));
    }

    /// <summary>Captures one or two plain row designs once. IDs use the template ID plus "-index".
    /// Use VirtualList for nested, stateful or asynchronous controls.</summary>
    /// <remarks>cachePixels opts into bounded raster snapshots. Profile first for short labels.
    /// Row measurement must be stable for a given text, width and measurer.</remarks>
    public static FluentElement VirtualTextList(string id, int itemCount, double itemHeight,
        Func<int, string> label, FluentElement row, FluentElement? alternate = null, Action<int>? onClick = null,
        bool cachePixels = false)
    {
        ArgumentNullException.ThrowIfNull(label);
        var even = Prepare(row);
        var odd = alternate is null ? even : Prepare(alternate);
        return CreateVirtualList(id, itemCount, itemHeight, index =>
            (index % 2 == 0 ? even : odd).BindRow(index, label(index), onClick, cachePixels));

        RenderNode Prepare(FluentElement template)
        {
            ArgumentNullException.ThrowIfNull(template);
            var node = template.CreateNode();
            if (node.Children.Length != 0 || node.TextBox is not null || node.Control is not null ||
                node.IsScrollContainer || node.ChoiceSelection is not null || node.IsCard ||
                template._clickAsync is not null || (onClick is not null && (!node.IsButton || node.Click is not null)))
                throw new ArgumentException("Use a plain label or button with a single click handler.", nameof(template));
            return node;
        }
    }

    private static FluentElement CreateVirtualList(string id, int itemCount, double itemHeight,
        Func<int, RenderNode> createRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        // A list smaller than one DIP per row could materialize millions of subpixel items at once.
        if (itemHeight < 1)
            throw new ArgumentOutOfRangeException(nameof(itemHeight));
        float rowHeight = FluentNumber.Finite(itemHeight, nameof(itemHeight));
        return new FluentElement(id)
        {
            _virtualList = new VirtualListDefinition(itemCount, rowHeight, createRow)
        };
    }
}
