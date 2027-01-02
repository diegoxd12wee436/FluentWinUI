namespace FluentWinUI.Core;

public static partial class Fluent
{
    /// <summary>Equal columns fit the current width; the minimum is soft for a narrow single column.</summary>
    public static FluentElement AutoGrid(params ReadOnlySpan<FluentElement> children) =>
        Panel().AutoGrid().Child(children);

    public static FluentElement AutoGrid(double minTileWidth, double gap, params ReadOnlySpan<FluentElement> children) =>
        Panel().AutoGrid(minTileWidth, gap).Child(children);

    public static FluentElement AutoGrid(string id, double minTileWidth, double gap, params ReadOnlySpan<FluentElement> children) =>
        Panel(id).AutoGrid(minTileWidth, gap).Child(children);

    /// <summary>Creates only the visible rows of equal-sized tiles and one extra row on either side.</summary>
    public static FluentElement VirtualGrid(string id, int count, double minTileWidth, double tileHeight,
        Func<int, FluentElement> createItem, double gap = 8) =>
        FluentElement.VirtualGrid(id, count, minTileWidth, tileHeight, createItem, gap).WithCompactDefaults();

    /// <summary>Virtualized grid whose item keys retain identity across changes of order.</summary>
    public static FluentElement GridItems<T, TKey>(string id, IEnumerable<T> items, Func<T, FluentElement> tile,
        double minTileWidth, double tileHeight, Func<T, TKey> key, double gap = 8) where TKey : notnull =>
        FluentElement.GridItems(id, items, tile, minTileWidth, tileHeight, key, gap).WithCompactDefaults();
}
