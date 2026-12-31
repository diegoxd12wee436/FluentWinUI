using System.Buffers;
using System.Runtime.CompilerServices;

namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private static bool UsesGridCells(ElementLayout layout, RenderNode[] nodes) =>
        layout.Rows is not null || Array.Exists(nodes, static node => node.Layout.Cell.HasValue);

    // Child arrays are immutable snapshots. Reflow may change the number of
    // implicit columns, but widths and text never change the placement itself.
    private readonly ConditionalWeakTable<RenderNode[], GridPlan> _gridPlans = new();

    private sealed class GridPlan
    {
        internal readonly int RequestedColumns, ColumnCount, RowCount;
        internal readonly GridCell[] Cells;
        internal readonly int[] ByColumnSpan, ByRowSpan;

        internal GridPlan(RenderNode[] nodes, int columns)
        {
            RequestedColumns = columns;
            Cells = PlaceGridCells(nodes, ref columns, out RowCount);
            ColumnCount = columns;
            // Stable ordering matters when equal spans compete for the same Auto tracks.
            ByColumnSpan = Enumerable.Range(0, Cells.Length).OrderBy(i => Cells[i].ColumnSpan).ToArray();
            ByRowSpan = Enumerable.Range(0, Cells.Length).OrderBy(i => Cells[i].RowSpan).ToArray();
        }
    }

    private GridPlan GetGridPlan(RenderNode[] nodes, int columns)
    {
        if (_gridPlans.TryGetValue(nodes, out var plan) && plan.RequestedColumns == columns)
            return plan;
        plan = new GridPlan(nodes, columns);
        _gridPlans.AddOrUpdate(nodes, plan);
        return plan;
    }

    private static UiRect ColumnSlot(UiRect area, ReadOnlySpan<double> x, GridCell cell, double gap) =>
        new(Position(area.X + x[cell.Column]), area.Y,
            Coordinate(x[cell.ColumnEnd] - x[cell.Column] - gap), 0);

    private float ArrangeGridCells(RenderNode[] nodes, UiRect area, ElementLayout layout, int columnCount,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight)
    {
        var plan = GetGridPlan(nodes, columnCount);
        columnCount = plan.ColumnCount;
        int rowCount = Math.Max(plan.RowCount, layout.Rows?.Length ?? 0);
        ValidateGridTracks(rowCount, columnCount);
        double columnGap = GridGap(layout.Gap, columnCount, area.Width);
        double rowGap = GridGap(layout.Gap, rowCount, availableHeight);
        int length = checked(columnCount + rowCount + 2);
        double[]? rented = null;
        Span<double> work = length <= 64 ? stackalloc double[length] :
            (rented = ArrayPool<double>.Shared.Rent(length)).AsSpan(0, length);
        try
        {
            var x = work[..(columnCount + 1)];
            var y = work[(columnCount + 1)..];
            MeasureGridTracks(plan, nodes, layout.Columns, x, columnGap, area.Width, textMeasurer);
            MeasureGridTracks(plan, nodes, layout.Rows, y, rowGap, availableHeight, textMeasurer, x, columnGap, area, clip);
            // A measurement consumes only the outer height. The tracks already
            // include all intrinsic contributions, including spanning children.
            if (_measuring)
                return Coordinate(y[^1] - rowGap);
            for (int index = 0; index < nodes.Length; index++)
            {
                var cell = plan.Cells[index];
                var slot = ColumnSlot(area, x, cell, columnGap) with { Y = Position(area.Y + y[cell.Row]) };
                float height = Coordinate(y[cell.RowEnd] - y[cell.Row] - rowGap);
                ArrangeNode(nodes[index], slot, textMeasurer, clip, fillWidth: true, alignmentHeight: height,
                    containerWidth: area.Width, defaultVerticalAlignment: Align.Stretch);
            }
            return Coordinate(y[^1] - rowGap);
        }
        finally
        {
            if (rented is not null)
                ArrayPool<double>.Shared.Return(rented);
        }
    }

    private double PreferredGridCellWidth(RenderNode[] nodes, GridTrack[] columns, float gap, ITextMeasurer? textMeasurer)
    {
        var plan = GetGridPlan(nodes, columns.Length);
        int length = checked(plan.ColumnCount + 1);
        double[]? rented = null;
        Span<double> edges = length <= 64 ? stackalloc double[length] :
            (rented = ArrayPool<double>.Shared.Rent(length)).AsSpan(0, length);
        try
        {
            MeasureGridTracks(plan, nodes, columns, edges, gap, null, textMeasurer);
            return edges[^1] - gap;
        }
        finally
        {
            if (rented is not null)
                ArrayPool<double>.Shared.Return(rented);
        }
    }

    private static GridCell[] PlaceGridCells(RenderNode[] nodes, ref int columnCount, out int rowCount)
    {
        ValidateGridTracks(0, columnCount);
        var cells = new GridCell[nodes.Length];
        var reserved = new List<GridCell>();
        rowCount = 0;
        for (int index = 0; index < nodes.Length; index++)
        {
            if (nodes[index].Layout.Cell is not { } cell)
                continue;
            cells[index] = cell;
            reserved.Add(cell);
            columnCount = Math.Max(columnCount, cell.ColumnEnd);
            rowCount = Math.Max(rowCount, cell.RowEnd);
        }

        int row = 0;
        int column = 0;
        for (int index = 0; index < nodes.Length; index++)
        {
            if (cells[index].ColumnSpan != 0)
                continue;

            while (true)
            {
                if (column == columnCount)
                {
                    column = 0;
                    row = checked(row + 1);
                    ValidateGridTracks(row + 1, columnCount);
                }

                int nextColumn = column;
                foreach (var cell in reserved)
                {
                    if (cell.Contains(row, column))
                        nextColumn = Math.Max(nextColumn, cell.ColumnEnd);
                }
                if (nextColumn == column)
                    break;
                column = nextColumn;
            }

            cells[index] = new(row, column++, 1, 1);
            rowCount = Math.Max(rowCount, checked(row + 1));
            ValidateGridTracks(rowCount, columnCount);
        }
        return cells;
    }

    private static void ValidateGridTracks(int rowCount, int columnCount)
    {
        if (rowCount > GridCell.MaximumTracks || columnCount > GridCell.MaximumTracks)
            throw new ArgumentOutOfRangeException(nameof(rowCount), $"A cell grid supports at most {GridCell.MaximumTracks} tracks per axis.");
    }

    private static double GridGap(float gap, int count, float? available) => count <= 1 ? 0
        : available is { } limit ? Math.Min(gap, limit / (count - 1d)) : gap;

    // Reuse the size buffer for starts and a final edge including the trailing gap.
    private void MeasureGridTracks(GridPlan plan, RenderNode[] nodes, GridTrack[]? tracks,
        Span<double> edges, double gap, float? available, ITextMeasurer? textMeasurer,
        ReadOnlySpan<double> x = default, double columnGap = 0, UiRect area = default, UiRect? clip = null)
    {
        bool vertical = !x.IsEmpty;
        var fallback = vertical ? new GridTrack(GridTrackKind.Auto, 0) : new GridTrack(GridTrackKind.Star, 1);
        GridTrack Track(int i) => tracks is not null && i < tracks.Length ? tracks[i] : fallback;
        var sizes = edges[..^1];
        sizes.Clear();
        double remaining = available is { } limit ? Math.Max(0, limit - (sizes.Length - 1d) * gap) : double.PositiveInfinity;
        double starWeight = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            var track = Track(i);
            if (track.Kind == GridTrackKind.Fixed)
            {
                sizes[i] = Math.Min(remaining, track.Value);
                remaining -= sizes[i];
            }
            else if (track.Kind == GridTrackKind.Star)
                starWeight += track.Value;
        }

        // Resolve one-track contributions before distributing extra size from spans.
        foreach (int index in vertical ? plan.ByRowSpan : plan.ByColumnSpan)
        {
            var cell = plan.Cells[index];
            int start = vertical ? cell.Row : cell.Column;
            int end = vertical ? cell.RowEnd : cell.ColumnEnd;
            double current = (end - start - 1d) * gap;
            int autoCount = 0;
            double spanStarWeight = 0;
            for (int i = start; i < end; i++)
            {
                current += sizes[i];
                var track = Track(i);
                if (track.Kind == GridTrackKind.Auto)
                    autoCount++;
                else if (track.Kind == GridTrackKind.Star)
                    spanStarWeight += track.Value;
            }

            // Finite star tracks take their share of remaining space. Give natural size to Auto tracks
            // only when they are the flexible tracks in the span.
            if ((available is not null && spanStarWeight > 0) || (autoCount == 0 && spanStarWeight == 0))
                continue;

            double preferred = vertical
                ? MeasureSlotHeight(nodes[index], ColumnSlot(area, x, cell, columnGap), textMeasurer, clip,
                    fillWidth: true, area.Width)
                : PreferredWidth(nodes[index], textMeasurer);
            double deficit = Math.Max(0, preferred - current);
            for (int i = start; i < end; i++)
            {
                var track = Track(i);
                if (track.Kind == GridTrackKind.Auto && autoCount > 0)
                    sizes[i] += deficit / autoCount;
                else if (track.Kind == GridTrackKind.Star && autoCount == 0)
                    sizes[i] += deficit * (track.Value / spanStarWeight);
            }
        }

        double autoSize = 0;
        double starUnit = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            var track = Track(i);
            if (track.Kind == GridTrackKind.Auto)
                autoSize += sizes[i];
            else if (track.Kind == GridTrackKind.Star)
                starUnit = Math.Max(starUnit, sizes[i] / track.Value);
        }

        double autoScale = autoSize > remaining ? remaining / autoSize : 1;
        if (available is not null && starWeight > 0)
            starUnit = (remaining - Math.Min(autoSize, remaining)) / starWeight;
        double offset = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            var track = Track(i);
            double size = track.Kind switch
            {
                GridTrackKind.Auto => sizes[i] * autoScale,
                GridTrackKind.Star => starUnit * track.Value,
                _ => sizes[i]
            };
            edges[i] = offset;
            offset = offset + size + gap;
        }
        edges[^1] = offset;
    }
}
