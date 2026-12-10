namespace FluentWinUI.Core;

public enum ToggleVariant { Classic, Compact, Pill, Square, Outline, Soft, Bold, Minimal, Segmented, Contrast }
public enum ControlKind { Toggle, Slider }

public sealed partial class FluentElement
{
    private Func<ElementControl>? _controlFactory;
    private Action<double>? _valueChanged;
    private ToggleVariant _variant;
    private UiColor? _rippleColor;

    public static FluentElement Toggle(string id, bool isOn = false)
    {
        var element = Button(id);
        element._controlFactory = () => new(ControlKind.Toggle, element._variant, 0, 1, 1,
            isOn ? 1 : 0, element._valueChanged);
        return element;
    }

    public static FluentElement Slider(string id, double minimum, double maximum, double step, double value)
    {
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum - minimum) || maximum <= minimum)
            throw new ArgumentOutOfRangeException(nameof(maximum));
        if (!double.IsFinite(step) || step <= 0 || !double.IsFinite((maximum - minimum) / step))
            throw new ArgumentOutOfRangeException(nameof(step));
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value));
        var element = Button(id);
        element._controlFactory = () => new(ControlKind.Slider, default, minimum, maximum, step, value,
            element._valueChanged);
        return element;
    }

    public FluentElement Variant(ToggleVariant variant)
    {
        if (!Enum.IsDefined(variant))
            throw new ArgumentOutOfRangeException(nameof(variant));
        _variant = variant;
        return this;
    }

    public FluentElement OnValueChanged(Action<double> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _valueChanged = handler;
        return this;
    }

    public FluentElement OnToggled(Action<bool> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return OnValueChanged(value => handler(value != 0));
    }

    public FluentElement Ripple(string color = "#42FFFFFF")
    {
        _rippleColor = UiColor.Parse(color);
        return this;
    }
}

public sealed class ElementControl
{
    private readonly Action<double>? _changed;

    internal ElementControl(ControlKind kind, ToggleVariant variant, double minimum, double maximum, double step,
        double value, Action<double>? changed)
    {
        Kind = kind;
        Variant = variant;
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        Value = Snap(value);
        _changed = changed;
    }

    public ControlKind Kind { get; }
    public ToggleVariant Variant { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public double Step { get; }
    public double Value { get; private set; }

    internal bool SetValue(double value)
    {
        value = Snap(value);
        if (value == Value)
            return false;
        Value = value;
        _changed?.Invoke(value);
        return true;
    }

    private double Snap(double value)
    {
        if (value <= Minimum)
            return Minimum;
        if (value >= Maximum)
            return Maximum;
        return Math.Clamp(Minimum + Math.Round((value - Minimum) / Step) * Step, Minimum, Maximum);
    }
}
