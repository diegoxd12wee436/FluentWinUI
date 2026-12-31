namespace FluentWinUI.Core;

internal readonly record struct GridCell(int Row, int Column, int RowSpan, int ColumnSpan)
{
    public int RowEnd => Row + RowSpan;
    public int ColumnEnd => Column + ColumnSpan;

    public bool Contains(int row, int column) => row >= Row && row < RowEnd && column >= Column && column < ColumnEnd;
}

internal readonly record struct GridTrack(GridTrackKind Kind, double Value)
{
    internal static GridTrack[] Parse(string template, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template, parameterName);
        var tokens = template.Split(',', StringSplitOptions.TrimEntries);
        var tracks = new GridTrack[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (!GridTrackSyntax.TryParse(token, out var kind, out double value))
                throw new ArgumentException($"Invalid grid track '{token}'. Use a size in DIPs, Auto, * or a positive star weight.", parameterName);
            tracks[i] = new(kind, value);
        }
        return tracks;
    }
}
