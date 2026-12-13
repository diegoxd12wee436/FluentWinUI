using System.Globalization;

namespace FluentWinUI.Core;

internal enum GridTrackKind { Fixed, Auto, Star }

internal readonly record struct GridTrack(GridTrackKind Kind, double Value)
{
    internal static GridTrack[] Parse(string columns)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columns);
        var tokens = columns.Split(',', StringSplitOptions.TrimEntries);
        var tracks = new GridTrack[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (token.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            {
                tracks[i] = new(GridTrackKind.Auto, 0);
                continue;
            }

            bool star = token.EndsWith('*');
            string number = star ? token[..^1] : token;
            if (token == "*")
                number = "1";
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                !double.IsFinite(value) || value > float.MaxValue || value < 0 || (star && value < float.Epsilon))
                throw new ArgumentException($"Invalid grid column '{token}'. Use a width in DIPs, Auto, * or a positive star weight.", nameof(columns));
            tracks[i] = new(star ? GridTrackKind.Star : GridTrackKind.Fixed, value);
        }
        return tracks;
    }
}
