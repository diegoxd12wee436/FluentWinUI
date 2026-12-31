using System;
using System.Globalization;

namespace FluentWinUI.Core;

internal enum GridTrackKind { Fixed, Auto, Star }

// Linked into the analyzer so the compiler and layout engine accept the same trimmed tracks.
internal static class GridTrackSyntax
{
    internal const int MaximumCellTracks = 32768;
    internal static bool TryParse(string token, out GridTrackKind kind, out double value)
    {
        if (token.Equals("Auto", StringComparison.OrdinalIgnoreCase))
        {
            kind = GridTrackKind.Auto;
            value = 0;
            return true;
        }

        bool star = token.EndsWith("*", StringComparison.Ordinal);
        kind = star ? GridTrackKind.Star : GridTrackKind.Fixed;
        string number = !star ? token : token == "*" ? "1" : token.Substring(0, token.Length - 1);
        return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            value >= (star ? float.Epsilon : 0) && value <= float.MaxValue;
    }
}
