namespace FluentWinUI.Core;

/// <summary>An editable field backed by the host's native text input control.</summary>
public sealed class FluentTextBox : FluentElement
{
    private string _value = "";

    internal FluentTextBox(string id, string label) : base(id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Label = label;
    }

    public string Label { get; }
    public string PlaceholderText { get; private set; } = "";
    public bool AcceptsReturn { get; private set; }
    public bool IsReadOnly { get; private set; }

    /// <summary>Gets or sets the value. Access mounted fields on their owning UI thread.</summary>
    public new string Text
    {
        get => _value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (StringComparer.Ordinal.Equals(_value, value))
                return;

            _value = value;
            TextChanged?.Invoke(value);
        }
    }

    public event Action<string>? TextChanged;

    internal void RestoreText(string value) => _value = value;

    public FluentTextBox OnTextChanged(Action<string> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        TextChanged += handler;
        return this;
    }

    public FluentTextBox Multiline(bool enabled = true)
    {
        AcceptsReturn = enabled;
        return this;
    }

    public FluentTextBox ReadOnly(bool enabled = true)
    {
        IsReadOnly = enabled;
        return this;
    }

    public FluentTextBox Placeholder(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        PlaceholderText = text;
        return this;
    }

    public new FluentTextBox AutomationName(string? name) { base.AutomationName(name); return this; }
    public new FluentTextBox Tooltip(string? text) { base.Tooltip(text); return this; }
    public new FluentTextBox Enabled(bool enabled) { base.Enabled(enabled); return this; }
    public new FluentTextBox Enabled(Func<bool> enabled) { base.Enabled(enabled); return this; }
    public new FluentTextBox Badge(string? text) { base.Badge(text); return this; }
    public new FluentTextBox TabIndex(int index) { base.TabIndex(index); return this; }
    public new FluentTextBox TabIndex(Func<int> index) { base.TabIndex(index); return this; }
    public new FluentTextBox Style(Action<FluentElement> configure) { base.Style(configure); return this; }
    public new FluentTextBox OnKey(FluentKey key, Action action) { base.OnKey(key, action); return this; }
    public new FluentTextBox Size(double width, double height) { base.Size(width, height); return this; }
    public new FluentTextBox Width(double width) { base.Width(width); return this; }
    public new FluentTextBox Height(double height) { base.Height(height); return this; }
    public new FluentTextBox MinWidth(double width) { base.MinWidth(width); return this; }
    public new FluentTextBox MaxWidth(double width) { base.MaxWidth(width); return this; }
    public new FluentTextBox MinHeight(double height) { base.MinHeight(height); return this; }
    public new FluentTextBox MaxHeight(double height) { base.MaxHeight(height); return this; }
    public new FluentTextBox HAlign(Align alignment) { base.HAlign(alignment); return this; }
    public new FluentTextBox VAlign(Align alignment) { base.VAlign(alignment); return this; }
    public new FluentTextBox Background(string color) { base.Background(color); return this; }
    public new FluentTextBox Background(Func<UiColor> color) { base.Background(color); return this; }
    public new FluentTextBox Border(string color, double width = 1) { base.Border(color, width); return this; }
    public new FluentTextBox BorderRadius(double radius) { base.BorderRadius(radius); return this; }
    public new FluentTextBox BorderRadius(double topLeft, double topRight, double bottomRight, double bottomLeft)
    {
        base.BorderRadius(topLeft, topRight, bottomRight, bottomLeft);
        return this;
    }
    public new FluentTextBox TextColor(string color) { base.TextColor(color); return this; }
    public new FluentTextBox TextColor(Func<UiColor> color) { base.TextColor(color); return this; }
    public new FluentTextBox Font(string family, double? size = null) { base.Font(family, size); return this; }
    public new FluentTextBox FontSize(double size) { base.FontSize(size); return this; }
    public new FluentTextBox Margin(double all) { base.Margin(all); return this; }
    public new FluentTextBox Margin(double horizontal, double vertical) { base.Margin(horizontal, vertical); return this; }
    public new FluentTextBox Margin(double left, double top, double right, double bottom)
    {
        base.Margin(left, top, right, bottom);
        return this;
    }
    public new FluentTextBox Visibility(ElementVisibility visibility) { base.Visibility(visibility); return this; }
    public new FluentTextBox Visibility(Func<ElementVisibility> visibility) { base.Visibility(visibility); return this; }
    public new FluentTextBox VisibleWhen(Func<double, bool> condition) { base.VisibleWhen(condition); return this; }
    public new FluentTextBox Opacity(double value) { base.Opacity(value); return this; }
    public new FluentTextBox Opacity(Func<double> value) { base.Opacity(value); return this; }
    public new FluentTextBox Opacity(Motion motion) { base.Opacity(motion); return this; }
    public new FluentTextBox Padding(double all) { base.Padding(all); return this; }
    public new FluentTextBox Padding(double horizontal, double vertical) { base.Padding(horizontal, vertical); return this; }
    public new FluentTextBox Padding(double left, double top, double right, double bottom)
    {
        base.Padding(left, top, right, bottom);
        return this;
    }
}
