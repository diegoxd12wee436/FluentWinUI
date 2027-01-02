namespace FluentWinUI.Core;

public enum ToggleVariant { Classic, Compact, Pill, Square, Outline, Soft, Bold, Minimal, Segmented, Contrast, DayNight }
public enum ControlKind { Toggle, Slider, Checkbox, Radio, Dropdown, Tab, ProgressBar, ProgressRing }

internal sealed record DayNightParts(UiColor Sun, UiColor Moon, UiColor Clouds, UiColor Stars)
{
    internal static readonly DayNightParts Default = new(new(255, 201, 52), new(220, 229, 248),
        new(255, 255, 255), new(247, 249, 255));
}

internal readonly record struct ToggleAppearance(UiColor? On, UiColor? Off, UiColor? Thumb,
    float? Width, float? Height, float? Radius, float? ThumbInset)
{
    internal ThemeColor? OnToken { get; init; }
    internal ThemeColor? OffToken { get; init; }
    internal ThemeColor? ThumbToken { get; init; }
}

public partial class FluentElement
{
    private Func<ElementControl>? _controlFactory;
    private Action<double>? _valueChanged;
    private ToggleVariant _variant;
    private ToggleAppearance _toggleAppearance;
    private UiColor? _rippleColor;
    private ThemeColor? _rippleToken;

    public static FluentToggle Toggle(string id, bool isOn = false)
    {
        var element = new FluentToggle(id);
        element.AsButton();
        element._controlFactory = () => new(ControlKind.Toggle, element._variant, 0, 1, 1,
            isOn ? 1 : 0, element._valueChanged)
        {
            ToggleAppearance = element._toggleAppearance,
            DayNight = element.Parts
        };
        return element;
    }

    /// <summary>Creates a checkbox. A null value represents the indeterminate state.</summary>
    /// <remarks>Enable <paramref name="isThreeState"/> to include the indeterminate state when cycling by input.</remarks>
    public static FluentCheckbox Checkbox(string id, bool? isChecked = false, bool isThreeState = false)
    {
        var element = new FluentCheckbox(id);
        element.UseButtonTheme().TextAlign(TextAlignment.Left);
        double initialValue = isChecked switch { false => 0, true => 1, null => 2 };
        element._controlFactory = () => new(ControlKind.Checkbox, default, 0, 2, 1,
            initialValue, element._valueChanged) { IsThreeState = isThreeState };
        return element;
    }

    /// <summary>Creates a slider with the initial value first. Prefer named min, max and step arguments.</summary>
    public static FluentSlider ValueSlider(string id, double value, double min = 0, double max = 100, double step = 1) =>
        Slider(id, min, max, step, value);

    /// <summary>Original positional order. Use ValueSlider for the value-first form.</summary>
    public static FluentSlider Slider(string id, double minimum, double maximum, double step, double value)
    {
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum - minimum) || maximum <= minimum)
            throw new ArgumentOutOfRangeException(nameof(maximum));
        if (!double.IsFinite(step) || step <= 0 || !double.IsFinite((maximum - minimum) / step))
            throw new ArgumentOutOfRangeException(nameof(step));
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value));
        var element = new FluentSlider(id);
        element.AsButton();
        element._controlFactory = () => new(ControlKind.Slider, default, minimum, maximum, step, value,
            element._valueChanged);
        return element;
    }

    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public FluentElement Variant(ToggleVariant variant)
    {
        if (!Enum.IsDefined(variant))
            throw new ArgumentOutOfRangeException(nameof(variant));
        _variant = variant;
        return this;
    }

    /// <summary>Overrides the toggle track colors and optionally its thumb color.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public FluentElement ToggleColors(string on, string off, string? thumb = null)
    {
        _toggleAppearance = _toggleAppearance with
        {
            On = UiColor.Parse(on), Off = UiColor.Parse(off),
            OnToken = null, OffToken = null, ThumbToken = thumb is null ? _toggleAppearance.ThumbToken : null,
            Thumb = thumb is null ? _toggleAppearance.Thumb : UiColor.Parse(thumb)
        };
        return this;
    }

    /// <summary>Sets the toggle track size in DIPs. Optional values override the variant's geometry.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public FluentElement ToggleSize(double width, double height, double? radius = null, double? thumbInset = null)
    {
        float trackHeight = FluentNumber.Positive(height, nameof(height));
        float trackWidth = FluentNumber.Positive(width, nameof(width));
        if (trackWidth <= trackHeight)
            throw new ArgumentOutOfRangeException(nameof(width), "The track must be wider than it is tall.");
        if (thumbInset >= height / 2)
            throw new ArgumentOutOfRangeException(nameof(thumbInset));

        _toggleAppearance = _toggleAppearance with
        {
            Width = trackWidth, Height = trackHeight,
            Radius = radius is double corner ? FluentNumber.NonNegative(corner, nameof(radius)) : null,
            ThumbInset = thumbInset is double inset ? FluentNumber.NonNegative(inset, nameof(thumbInset)) : null
        };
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

    /// <summary>Receives the new checkbox value, including null for indeterminate.</summary>
    public FluentElement OnCheckedChanged(Action<bool?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return OnValueChanged(value => handler(ElementControl.ReadCheckedState(value)));
    }

    private protected void SetToggleColors(ThemeColor on, ThemeColor off, ThemeColor? thumb)
    {
        _toggleAppearance = _toggleAppearance with
        {
            On = null, Off = null, Thumb = thumb.HasValue ? null : _toggleAppearance.Thumb,
            OnToken = RequireThemeColor(on), OffToken = RequireThemeColor(off),
            ThumbToken = thumb is { } color ? RequireThemeColor(color) : _toggleAppearance.ThumbToken
        };
    }

    public FluentElement Ripple(string color = "#42FFFFFF")
    {
        _rippleColor = UiColor.Parse(color);
        _rippleToken = null;
        return this;
    }

    public FluentElement Ripple(ThemeColor color)
    {
        _rippleToken = RequireThemeColor(color);
        _rippleColor = null;
        return this;
    }
}

public sealed class ElementControl
{
    private readonly Action<double>? _changed;
    private double _value;

    internal ElementControl(ControlKind kind, ToggleVariant variant, double minimum, double maximum, double step,
        double value, Action<double>? changed)
    {
        Kind = kind;
        Variant = variant;
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        _value = Snap(value);
        _changed = changed;
    }

    public ControlKind Kind { get; }
    public ToggleVariant Variant { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public double Step { get; }
    public double Value => IsProgressIndicator ? ProgressValue ?? double.NaN :
        ChoiceSelection is { } group ? Convert.ToDouble(group.SelectedIndex == ChoiceIndex) : _value;
    public bool IsThreeState { get; internal init; }
    public bool? IsChecked => Kind is ControlKind.Checkbox or ControlKind.Toggle or ControlKind.Radio ? ReadCheckedState(Value) : null;
    public string? SelectedLabel => DropdownItems?[(int)Value];
    public bool IsProgressIndicator => Kind is ControlKind.ProgressBar or ControlKind.ProgressRing;
    public double? ProgressValue { get; internal set; }
    public string? GetDropdownLabel(int index) => DropdownItems?[index];
    internal Func<double?>? ProgressSource { get; init; }
    internal ProgressVisual? ProgressVisual { get; set; }
    internal ToggleAppearance ToggleAppearance { get; init; }
    internal DayNightParts? DayNight { get; init; }
    internal (float Width, float Height, float Radius, float Inset, bool Outlined) ToggleMetrics => Variant switch
    {
        ToggleVariant.Compact => (31, 16, 8, 2, false),
        ToggleVariant.Pill => (52, 24, 12, 3, false),
        ToggleVariant.Square => (42, 20, 3, 3, false),
        ToggleVariant.Outline => (43, 20, 10, 4, true),
        ToggleVariant.Soft => (48, 22, 8, 5, false),
        ToggleVariant.Bold => (51, 27, 13, 2, false),
        ToggleVariant.Minimal => (34, 12, 6, 1, true),
        ToggleVariant.Segmented => (50, 20, 5, 2, true),
        ToggleVariant.Contrast => (48, 25, 12, 4, true),
        ToggleVariant.DayNight => (72, 32, 16, 3, false),
        _ => (44, 22, 11, 3, false)
    };
    internal string[]? DropdownItems { get; init; }
    internal ChoiceSelection? ChoiceSelection { get; private set; }
    internal int ChoiceIndex { get; private set; }

    internal ElementControl Copy()
    {
        var copy = (ElementControl)MemberwiseClone();
        if (ProgressVisual is { } visual) copy.ProgressVisual = new(visual.Appearance);
        return copy;
    }

    internal void JoinChoiceGroup(ChoiceSelection group, int index)
    {
        ChoiceSelection = group;
        ChoiceIndex = index;
    }

    internal static bool? ReadCheckedState(double value) => value switch { 1 => true, 2 => null, _ => false };
    internal static double? NormalizeProgress(double? value) => value is double number && !double.IsNaN(number)
        ? Math.Clamp(number, 0, 1) : null;

    internal bool SetValue(double value)
    {
        value = Snap(value);
        if (value == Value)
            return false;
        _value = value;
        MarkValueChanged();
        return true;
    }

    // Per option/control, not per scene: a synchronous change to some other
    // control must not cancel an otherwise current notification.
    internal uint ValueRevision { get; private set; }
    internal void MarkValueChanged() => ValueRevision++;

    internal void NotifyValueChanged(double value) => _changed?.Invoke(value);

    private double Snap(double value)
    {
        if (value <= Minimum)
            return Minimum;
        if (value >= Maximum)
            return Maximum;
        return Math.Clamp(Minimum + Math.Round((value - Minimum) / Step) * Step, Minimum, Maximum);
    }
}
