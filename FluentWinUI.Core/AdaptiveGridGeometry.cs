namespace FluentWinUI.Core;

// One column-fit rule for ordinary and virtual grids. All computations preceding
// conversion to DIPs use double so even extreme viewport/count inputs do not wrap.
internal static class AdaptiveGridGeometry
{
    internal static int Columns(float width, float minimum, float gap, int count) =>
        (int)Math.Clamp(Math.Floor((width + (double)gap) / (minimum + (double)gap)), 1, Math.Max(1, count));
}

internal readonly record struct VirtualGridMetrics(int Columns, float TileWidth, int Rows, double RowPitch, float Gap,
    double Extent)
{
    internal static VirtualGridMetrics Create(VirtualListDefinition definition, float width, float requestedGap)
    {
        int columns = definition.IsGrid
            ? AdaptiveGridGeometry.Columns(width, definition.MinTileWidth, requestedGap, definition.ItemCount) : 1;
        float gap = definition.IsGrid ? requestedGap : 0;
        int rows = definition.ItemCount == 0 ? 0 : 1 + (definition.ItemCount - 1) / columns;
        double pitch = (double)definition.ItemHeight + gap;
        float tile = (float)Math.Max(0, (width - (columns - 1d) * gap) / columns);
        // Do not subtract a huge trailing gap: in a single row that would
        // cancel the entire height numerically. Preserve the old list formula.
        double extent = rows == 0 ? 0 : definition.IsGrid
            ? (rows - 1d) * pitch + definition.ItemHeight : (double)rows * definition.ItemHeight;
        return new(columns, tile, rows, pitch, gap, extent);
    }

    internal int Start(double row, int itemCount) => (int)Math.Clamp(row * Columns, 0, itemCount);
}
