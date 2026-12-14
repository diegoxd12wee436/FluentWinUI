namespace FluentWinUI.Core;

/// <summary>A tab label and the element displayed when that tab is selected.</summary>
public readonly record struct FluentTab(string Label, FluentElement Content);

public partial class FluentElement
{
    private (FluentTab[] Items, int SelectedIndex, Action<int>? Changed)? _tabs;

    /// <summary>Creates a row of tabs with one visible panel. Switching tabs preserves each panel's mounted state.</summary>
    public static FluentElement Tabs(string id, ReadOnlySpan<FluentTab> items, int selectedIndex = 0,
        Action<int>? selectionChanged = null)
    {
        var tabs = items.ToArray();
        if (tabs.Length == 0 || Array.Exists(tabs, tab => string.IsNullOrWhiteSpace(tab.Label) || tab.Content is null))
            throw new ArgumentException("Tabs need at least one item and each item needs a label and content.", nameof(items));
        ArgumentOutOfRangeException.ThrowIfNegative(selectedIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedIndex, tabs.Length);

        var element = Panel(id).VStack(8);
        element._tabs = (tabs, selectedIndex, selectionChanged);
        return element;
    }

    private RenderNode CreateTabs(FluentTab[] items, int selectedIndex, Action<int>? changed)
    {
        var panels = new RenderNode[items.Length];
        var selection = new ChoiceSelection(items.Length, selectedIndex, changed) { TabPanels = panels };
        var strip = Panel("tab-strip").HStack(6);
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            string suffix = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var header = Button($"tab-{suffix}").Text(items[index].Label).UseButtonTheme();
            header._controlFactory = () => new(ControlKind.Tab, default, 0, 1, 1, 0, null);
            var tab = header.CreateNode();
            tab.Control!.JoinChoiceGroup(selection, index);
            selection.Options[index] = tab;
            RenderNode.AddChild(strip._children, tab);

            var panel = Panel($"tab-panel-{suffix}").VStack(0)
                .Visibility(() => selection.SelectedIndex == index ? ElementVisibility.Visible : ElementVisibility.Collapsed)
                .Child(items[index].Content).CreateNode();
            panel.TabPanelOwner = tab;
            panels[index] = panel;
        }

        var children = new List<RenderNode> { strip.CreateNode() };
        children.AddRange(panels);
        foreach (var child in _children)
            RenderNode.AddChild(children, child);
        return selection.Owner = CreateNode(children.ToArray(), selection);
    }
}
