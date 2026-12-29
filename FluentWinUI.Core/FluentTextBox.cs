namespace FluentWinUI.Core;

/// <summary>An editable field backed by the host's native text input control.</summary>
public sealed class FluentTextBox : FluentControl<FluentTextBox>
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

    public FluentTextBox OnChange(Action<string> handler) => OnTextChanged(handler);
}
