namespace FluentWinUI.Core;

public partial class FluentElement
{
    /// <summary>Creates a dropdown that selects one of the supplied labels.</summary>
    /// <param name="id">The element ID.</param>
    /// <param name="items">The labels to display, in menu order.</param>
    /// <param name="selectedIndex">The zero-based initial selection.</param>
    /// <param name="selectionChanged">Called with the new index after a selection change.</param>
    /// <remarks>Use Text to provide an accessible name. The button displays the selected item.</remarks>
    public static FluentSelection Dropdown(string id, ReadOnlySpan<string> items, int selectedIndex = 0,
        Action<int>? selectionChanged = null)
    {
        var labels = items.ToArray();
        if (labels.Length == 0 || Array.Exists(labels, string.IsNullOrWhiteSpace))
            throw new ArgumentException("A dropdown needs at least one item and every item needs a label.", nameof(items));
        ArgumentOutOfRangeException.ThrowIfNegative(selectedIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedIndex, labels.Length);

        var element = new FluentSelection(id);
        element.UseButtonTheme().TextAlign(TextAlignment.Left);
        element._controlFactory = () => new(ControlKind.Dropdown, default, 0, labels.Length - 1, 1,
            selectedIndex, element._valueChanged) { DropdownItems = labels };
        if (selectionChanged is not null)
            element.OnValueChanged(index => selectionChanged((int)index));
        return element;
    }
}
