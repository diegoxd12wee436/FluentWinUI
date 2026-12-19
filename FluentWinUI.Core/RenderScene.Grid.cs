namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private static bool UsesGridCells(ElementLayout layout, RenderNode[] nodes) =>
        layout.Rows is not null || Array.Exists(nodes, static node => node.Layout.Cell.HasValue);

    private float ArrangeGridCells(RenderNode[] nodes, UiRect area, ElementLayout layout, int columnCount,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight)
    {
        var cells = PlaceGridCells(nodes, ref columnCount, out int rowCount);
        rowCount = Math.Max(rowCount, layout.Rows?.Length ?? 0);
        var columns = CompleteGridTracks(layout.Columns, columnCount, new(GridTrackKind.Star, 1));
        var rows = CompleteGridTracks(layout.Rows, rowCount, new(GridTrackKind.Auto, 0));
        double columnGap = GridGap(layout.Gap, columnCount, area.Width);
        double rowGap = GridGap(layout.Gap, rowCount, availableHeight);
        var x = MeasureGridTracks(cells, columns, columnGap, area.Width, vertical: false,
            index => PreferredWidth(nodes[index], textMeasurer));

        UiRect ColumnSlot(GridCell cell) => new(Position(area.X + x[cell.Column]), area.Y,
            Coordinate(x[cell.ColumnEnd] - x[cell.Column] - columnGap), 0);

        var y = MeasureGridTracks(cells, rows, rowGap, availableHeight, vertical: true,
            index => MeasureSlotHeight(nodes[index], ColumnSlot(cells[index]), textMeasurer, clip,
                fillWidth: true, area.Width));

        for (int index = 0; index < nodes.Length; index++)
        {
            var cell = cells[index];
            var slot = ColumnSlot(cell) with { Y = Position(area.Y + y[cell.Row]) };
            float height = Coordinate(y[cell.RowEnd] - y[cell.Row] - rowGap);
            ArrangeNode(nodes[index], slot, textMeasurer, clip, fillWidth: true, alignmentHeight: height,
                containerWidth: area.Width, defaultVerticalAlignment: Align.Stretch);
        }

        return Coordinate(y[^1] - rowGap);
    }

    private double PreferredGridCellWidth(RenderNode[] nodes, GridTrack[] columns, float gap, ITextMeasurer? textMeasurer)
    {
        int columnCount = columns.Length;
        var cells = PlaceGridCells(nodes, ref columnCount, out _);
        var tracks = CompleteGridTracks(columns, columnCount, new(GridTrackKind.Star, 1));
        var edges = MeasureGridTracks(cells, tracks, gap, null, vertical: false,
            index => PreferredWidth(nodes[index], textMeasurer));
        return edges[^1] - gap;
    }

    private static GridCell[] PlaceGridCells(RenderNode[] nodes, ref int columnCount, out int rowCount)
    {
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
        }
        return cells;
    }

    private static GridTrack[] CompleteGridTracks(GridTrack[]? template, int count, GridTrack fallback)
    {
        if (template?.Length == count)
            return template;

        var tracks = new GridTrack[count];
        int declared = template?.Length ?? 0;
        template?.CopyTo(tracks, 0);
        tracks.AsSpan(declared).Fill(fallback);
        return tracks;
    }

    private static double GridGap(float gap, int count, float? available) => count <= 1 ? 0
        : available is { } limit ? Math.Min(gap, limit / (count - 1d)) : gap;

    // Returns track starts and a final edge including the trailing gap.
    private static double[] MeasureGridTracks(GridCell[] cells, GridTrack[] tracks, double gap, float? available,
        bool vertical, Func<int, double> preferredSize)
    {
        var sizes = new double[tracks.Length];
        double remaining = available is { } limit ? Math.Max(0, limit - (tracks.Length - 1d) * gap) : double.PositiveInfinity;
        double starWeight = 0;
        for (int i = 0; i < tracks.Length; i++)
        {
            var track = tracks[i];
            if (track.Kind == GridTrackKind.Fixed)
            {
                sizes[i] = Math.Min(remaining, track.Value);
                remaining -= sizes[i];
            }
            else if (track.Kind == GridTrackKind.Star)
                starWeight += track.Value;
        }

        // Resolve one-track contributions before distributing extra size from spans.
        foreach (int index in Enumerable.Range(0, cells.Length).OrderBy(index => vertical ? cells[index].RowSpan : cells[index].ColumnSpan))
        {
            var cell = cells[index];
            int start = vertical ? cell.Row : cell.Column;
            int end = vertical ? cell.RowEnd : cell.ColumnEnd;
            double current = (end - start - 1d) * gap;
            int autoCount = 0;
            double spanStarWeight = 0;
            for (int i = start; i < end; i++)
            {
                current += sizes[i];
                if (tracks[i].Kind == GridTrackKind.Auto)
                    autoCount++;
                else if (tracks[i].Kind == GridTrackKind.Star)
                    spanStarWeight += tracks[i].Value;
            }

            // Finite star tracks take their share of remaining space. Give natural size to Auto tracks
            // only when they are the flexible tracks in the span.
            if ((available is not null && spanStarWeight > 0) || (autoCount == 0 && spanStarWeight == 0))
                continue;

            double deficit = Math.Max(0, preferredSize(index) - current);
            for (int i = start; i < end; i++)
            {
                if (tracks[i].Kind == GridTrackKind.Auto && autoCount > 0)
                    sizes[i] += deficit / autoCount;
                else if (tracks[i].Kind == GridTrackKind.Star && autoCount == 0)
                    sizes[i] += deficit * (tracks[i].Value / spanStarWeight);
            }
        }

        double autoSize = 0;
        double starUnit = 0;
        for (int i = 0; i < tracks.Length; i++)
        {
            if (tracks[i].Kind == GridTrackKind.Auto)
                autoSize += sizes[i];
            else if (tracks[i].Kind == GridTrackKind.Star)
                starUnit = Math.Max(starUnit, sizes[i] / tracks[i].Value);
        }

        double autoScale = autoSize > remaining ? remaining / autoSize : 1;
        if (available is not null && starWeight > 0)
            starUnit = (remaining - Math.Min(autoSize, remaining)) / starWeight;
        var offsets = new double[checked(tracks.Length + 1)];
        for (int i = 0; i < tracks.Length; i++)
        {
            double size = tracks[i].Kind switch
            {
                GridTrackKind.Auto => sizes[i] * autoScale,
                GridTrackKind.Star => starUnit * tracks[i].Value,
                _ => sizes[i]
            };
            offsets[i + 1] = offsets[i] + size + gap;
        }
        return offsets;
    }
}
