namespace FluentWinUI.Core;

internal static class FluentNumber
{
    internal static float Finite(double value, string name)
    {
        if (!double.IsFinite(value) || value < float.MinValue || value > float.MaxValue)
            throw new ArgumentOutOfRangeException(name);
        return (float)value;
    }

    internal static float NonNegative(double value, string name)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(name);
        return Finite(value, name);
    }

    internal static float Positive(double value, string name)
    {
        float result = Finite(value, name);
        if (result <= 0)
            throw new ArgumentOutOfRangeException(name);
        return result;
    }
}
