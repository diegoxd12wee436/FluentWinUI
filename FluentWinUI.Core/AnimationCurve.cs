namespace FluentWinUI.Core;

public readonly record struct AnimationCurve
{
    private enum CurveKind { Linear, Bezier, Spring }

    private readonly CurveKind _kind;
    private readonly float _x1;
    private readonly float _y1;
    private readonly float _x2;
    private readonly float _y2;

    private AnimationCurve(CurveKind kind, float x1 = 0, float y1 = 0, float x2 = 0, float y2 = 0)
    {
        _kind = kind;
        _x1 = x1;
        _y1 = y1;
        _x2 = x2;
        _y2 = y2;
    }

    public static AnimationCurve Linear => default;
    public static AnimationCurve Ease { get; } = CubicBezier(.25f, .1f, .25f, 1);
    public static AnimationCurve EaseIn { get; } = CubicBezier(.42f, 0, 1, 1);
    public static AnimationCurve EaseOut { get; } = CubicBezier(0, 0, .58f, 1);
    public static AnimationCurve EaseInOut { get; } = CubicBezier(.42f, 0, .58f, 1);
    public static AnimationCurve Spring { get; } = new(CurveKind.Spring);

    public static AnimationCurve CubicBezier(float x1, float y1, float x2, float y2)
    {
        ValidateBezierCoordinate(x1, nameof(x1), 0, 1);
        ValidateBezierCoordinate(x2, nameof(x2), 0, 1);
        ValidateBezierCoordinate(y1, nameof(y1), float.MinValue, float.MaxValue);
        ValidateBezierCoordinate(y2, nameof(y2), float.MinValue, float.MaxValue);
        return new(CurveKind.Bezier, x1, y1, x2, y2);
    }

    internal float Evaluate(float progress)
    {
        if (progress <= 0)
            return 0;
        if (progress >= 1)
            return 1;

        return _kind switch
        {
            CurveKind.Bezier => EvaluateBezier(progress),
            CurveKind.Spring => 1 - MathF.Exp(-7 * progress) * MathF.Cos(10 * progress),
            _ => progress
        };
    }

    private float EvaluateBezier(float progress)
    {
        // Time is the x coordinate. Find the curve parameter before sampling y.
        double low = 0;
        double high = 1;
        for (int i = 0; i < 18; i++)
        {
            double mid = (low + high) / 2;
            if (Coordinate(mid, _x1, _x2) < progress)
                low = mid;
            else
                high = mid;
        }

        return (float)Coordinate((low + high) / 2, _y1, _y2);
    }

    private static double Coordinate(double t, float p1, float p2)
    {
        double inverse = 1 - t;
        return t * (3 * inverse * inverse * p1 + t * (3 * inverse * p2 + t));
    }

    private static void ValidateBezierCoordinate(float value, string name, float min, float max)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new ArgumentOutOfRangeException(name);
    }
}
