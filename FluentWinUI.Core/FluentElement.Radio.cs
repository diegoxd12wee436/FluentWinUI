namespace FluentWinUI.Core;

public partial class FluentElement
{
    private (string[] Labels, int SelectedIndex, Action<int>? Changed)? _radioGroup;

    /// <summary>Creates an independent radio button. Activating it selects it.</summary>
    public static FluentRadio Radio(string id, bool isSelected = false)
    {
        var element = new FluentRadio(id);
        element.UseButtonTheme().TextAlign(TextAlignment.Left);
        element._controlFactory = () => new(ControlKind.Radio, default, 0, 1, 1, isSelected ? 1 : 0, element._valueChanged);
        return element;
    }

    /// <summary>Creates radio buttons with one selected option and arrow-key navigation.</summary>
    /// <param name="id">The group's ID.</param>
    /// <param name="labels">The labels of the options, in navigation order.</param>
    /// <param name="selectedIndex">The zero-based index of the initially selected option.</param>
    /// <param name="selectionChanged">Called with the new zero-based index after a selection change.</param>
    public static FluentSelection RadioGroup(string id, ReadOnlySpan<string> labels, int selectedIndex = 0,
        Action<int>? selectionChanged = null)
    {
        var options = labels.ToArray();
        if (options.Length == 0 || Array.Exists(options, string.IsNullOrWhiteSpace))
            throw new ArgumentException("A radio group needs at least one option and every option needs a label.", nameof(labels));
        ArgumentOutOfRangeException.ThrowIfNegative(selectedIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedIndex, options.Length);
        var element = new FluentSelection(id);
        element._radioGroup = (options, selectedIndex, selectionChanged);
        return element;
    }

    private RenderNode CreateRadioGroup(string[] labels, int selectedIndex, Action<int>? changed, bool asTemplate)
    {
        var selection = new ChoiceSelection(labels.Length, selectedIndex, changed);
        for (int i = 0; i < labels.Length; i++)
        {
            var option = Radio($"option-{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}").Text(labels[i]).CreateNode();
            option.Control!.JoinChoiceGroup(selection, i);
            selection.Options[i] = option;
        }

        var children = new List<RenderNode>(selection.Options);
        AddExtraChildren(children, asTemplate);
        return selection.Owner = CreateNode(children.ToArray(), selection);
    }

    private void AddExtraChildren(List<RenderNode> children, bool asTemplate)
    {
        if (_children is null)
            return;

        foreach (var child in _children)
            RenderNode.AddChild(children, asTemplate ? child : child.CopyForMount());
    }
}

internal sealed class ChoiceSelection(int optionCount, int selectedIndex, Action<int>? changed)
{
    public RenderNode? Owner { get; set; }
    public RenderNode[] Options { get; } = new RenderNode[optionCount];
    public RenderNode[]? TabPanels { get; init; }
    public int SelectedIndex { get; private set; } = selectedIndex;
    public RenderNode Selected => Options[SelectedIndex];

    internal ChoiceSelection CopyEmpty() =>
        new(Options.Length, SelectedIndex, changed)
        {
            TabPanels = TabPanels is null ? null : new RenderNode[TabPanels.Length]
        };

    public void Select(int index)
    {
        if (index == SelectedIndex) return;
        Selected.Control!.MarkValueChanged();
        SelectedIndex = index;
        Selected.Control!.MarkValueChanged();
    }
    public void NotifyChanged(int index) => changed?.Invoke(index);
}
