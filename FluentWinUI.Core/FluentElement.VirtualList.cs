namespace FluentWinUI.Core;

internal readonly record struct VirtualListDefinition(int ItemCount, float ItemHeight, Func<int, RenderNode> CreateRow)
{
    internal Dictionary<string, int>? Indices { get; init; }
    internal bool ValidateRowIds { get; init; }
    internal float MinTileWidth { get; init; }
    internal bool IsGrid => MinTileWidth > 0;
}

public partial class FluentElement
{
    private VirtualListDefinition? _virtualList;

    /// <summary>Snapshots the items and their unique keys. Only realized rows invoke the row factory.</summary>
    public static FluentElement List<T, TKey>(string id, IEnumerable<T> items, Func<T, FluentElement> row,
        double height, Func<T, TKey> key) where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(key);
        var snapshot = items.ToArray();
        var keys = new string[snapshot.Length];
        var indices = new Dictionary<string, int>(snapshot.Length, StringComparer.Ordinal);
        for (int i = 0; i < snapshot.Length; i++)
        {
            var value = Convert.ToString(key(snapshot[i]), System.Globalization.CultureInfo.InvariantCulture);
            ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(key));
            if (!indices.TryAdd(value, i))
                throw new ArgumentException($"Duplicate row key '{value}'.", nameof(key));
            keys[i] = value;
        }
        return CreateVirtualList(id, snapshot.Length, height, index =>
        {
            var element = row(snapshot[index]) ?? throw new InvalidOperationException($"Null row for '{keys[index]}'.");
            var node = element.CreateNode();
            node.SetRowKey(keys[index]);
            RenderScene.ValidateRoot(node); // virtual row roots have no Overlay parent
            return node;
        }, indices);
    }

    /// <summary>Snapshots plain, read-only labels and virtualizes uniform rows by position.
    /// Repeated labels are allowed. Each nonblank label supplies its accessible name.
    /// Use List with a stable key when state must follow a reordered item.</summary>
    public static FluentElement TextRows(string id, IEnumerable<string> items, double height)
    {
        ArgumentNullException.ThrowIfNull(items);
        var labels = items.ToArray();
        if (Array.IndexOf(labels, null) >= 0)
            throw new ArgumentException("Row labels cannot be null.", nameof(items));
        return VirtualTextList(id, labels.Length, height, index => labels[index], UI.Text("", id));
    }

    public static FluentElement TextList(string id, int count, double height, Func<int, string> label,
        FluentElement row, FluentElement? alternate = null, Action<int>? onClick = null) =>
        VirtualTextList(id, count, height, label, row, alternate, onClick);

    /// <summary>Creates a vertical list of uniform rows and builds items as they approach the viewport.</summary>
    /// <remarks>Give each row a unique explicit ID within the list. Realized rows are checked for
    /// duplicates. Rows are retained by index. Use List for reorderable data.</remarks>
    public static FluentElement VirtualList(string id, int itemCount, double itemHeight,
        Func<int, FluentElement> createItem)
    {
        ArgumentNullException.ThrowIfNull(createItem);
        return CreateVirtualList(id, itemCount, itemHeight, index =>
        {
            var element = createItem(index) ??
                throw new InvalidOperationException($"The virtual list '{id}' returned a null row at index {index}.");
            if (element._id is null)
                throw new InvalidOperationException($"Row {index} in '{id}' needs an explicit ID. Use List for keyed rows.");
            var node = element.CreateNode();
            // Reject before the realized row is retained, so a corrected factory
            // is retried rather than leaving an invalid snapshot in the cache.
            RenderScene.ValidateRoot(node);
            return node;
        }, validateRowIds: true);
    }

    /// <summary>A width-adaptive, vertically scrolling grid with uniform tile heights.
    /// Items are realized directly by index, not by building nested rows of elements.</summary>
    public static FluentElement VirtualGrid(string id, int count, double minTileWidth, double tileHeight,
        Func<int, FluentElement> createItem, double gap = 8)
    {
        float minimum = ValidateTileWidth(minTileWidth);
        if (FluentNumber.Finite(tileHeight, nameof(tileHeight)) < 1)
            throw new ArgumentOutOfRangeException(nameof(tileHeight));
        FluentNumber.NonNegative(gap, nameof(gap));
        return VirtualList(id, count, tileHeight, createItem).AsVirtualGrid(minimum, gap);
    }

    /// <summary>Use stable keys when tiles can be inserted, removed or reordered.</summary>
    public static FluentElement GridItems<T, TKey>(string id, IEnumerable<T> items, Func<T, FluentElement> tile,
        double minTileWidth, double tileHeight, Func<T, TKey> key, double gap = 8) where TKey : notnull
    {
        float minimum = ValidateTileWidth(minTileWidth);
        if (FluentNumber.Finite(tileHeight, nameof(tileHeight)) < 1)
            throw new ArgumentOutOfRangeException(nameof(tileHeight));
        FluentNumber.NonNegative(gap, nameof(gap));
        return List(id, items, tile, tileHeight, key).AsVirtualGrid(minimum, gap);
    }

    private static float ValidateTileWidth(double minTileWidth)
    {
        float minimum = FluentNumber.Finite(minTileWidth, nameof(minTileWidth));
        if (minimum < 1) throw new ArgumentOutOfRangeException(nameof(minTileWidth));
        return minimum;
    }

    private FluentElement AsVirtualGrid(float minimum, double gap)
    {
        _virtualList = _virtualList!.Value with { MinTileWidth = minimum };
        return Gap(gap);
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
            RenderScene.ValidateRoot(node);
            if (node.Rich is not null || node.Children.Length != 0 || node.TextBox is not null || node.Control is not null ||
                node.IsScrollContainer || node.ChoiceSelection is not null || node.IsCard ||
                template._clickAsync is not null || node.Bindings is not null ||
                (onClick is not null && (!node.IsButton || node.Click is not null)))
                throw new ArgumentException("Use a plain label or button with a single click handler.", nameof(template));
            return node;
        }
    }

    private static FluentElement CreateVirtualList(string id, int itemCount, double itemHeight,
        Func<int, RenderNode> createRow, Dictionary<string, int>? indices = null, bool validateRowIds = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        // A list smaller than one DIP per row could materialize millions of subpixel items at once.
        if (itemHeight < 1)
            throw new ArgumentOutOfRangeException(nameof(itemHeight));
        float rowHeight = FluentNumber.Finite(itemHeight, nameof(itemHeight));
        return new FluentElement(id)
        {
            _virtualList = new VirtualListDefinition(itemCount, rowHeight, createRow) { Indices = indices, ValidateRowIds = validateRowIds }
        };
    }
}
