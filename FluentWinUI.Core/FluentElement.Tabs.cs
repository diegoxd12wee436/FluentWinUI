namespace FluentWinUI.Core;

/// <summary>A tab label and the element displayed when that tab is selected.</summary>
public readonly record struct FluentTab(string Label, FluentElement Content);

public partial class FluentElement
{
    private (FluentTab[] Items, int SelectedIndex, Action<int>? Changed)? _tabs;

    /// <summary>Creates a row of tabs with one visible panel. Switching tabs preserves each panel's mounted state.</summary>
    public static FluentSelection Tabs(string id, ReadOnlySpan<FluentTab> items, int selectedIndex = 0,
        Action<int>? selectionChanged = null)
    {
        var tabs = items.ToArray();
        if (tabs.Length == 0 || Array.Exists(tabs, tab => string.IsNullOrWhiteSpace(tab.Label) || tab.Content is null))
            throw new ArgumentException("Tabs need at least one item and each item needs a label and content.", nameof(items));
        ArgumentOutOfRangeException.ThrowIfNegative(selectedIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selectedIndex, tabs.Length);

        var element = new FluentSelection(id);
        element.VStack(8);
        element._tabs = (tabs, selectedIndex, selectionChanged);
        return element;
    }

    private RenderNode CreateTabs(FluentTab[] items, int selectedIndex, Action<int>? changed, bool asTemplate)
    {
        var panels = new RenderNode[items.Length];
        var selection = new ChoiceSelection(items.Length, selectedIndex, changed) { TabPanels = panels };
        var strip = Panel("tab-strip").HStack(6);
        IFluentParent stripParent = strip;
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            string suffix = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var header = Button($"tab-{suffix}").Text(items[index].Label).UseButtonTheme();
            header._controlFactory = () => new(ControlKind.Tab, default, 0, 1, 1, 0, null);
            var tab = header.CreateNode();
            tab.Control!.JoinChoiceGroup(selection, index);
            selection.Options[index] = tab;
            stripParent.Add(tab);

            var panel = Panel($"tab-panel-{suffix}").VStack(0)
                .Child(items[index].Content).CreateNode(asTemplate);
            panel.TabPanelOwner = tab;
            panels[index] = panel;
        }

        // The tab header nodes were freshly created and joined to this group.
        var children = new List<RenderNode> { strip.CreateNode(selection.Options) };
        children.AddRange(panels);
        AddExtraChildren(children, asTemplate);
        return selection.Owner = CreateNode(children.ToArray(), selection);
    }
}
