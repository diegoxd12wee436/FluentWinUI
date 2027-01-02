namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private const int DropdownOptionHeight = 36;
    private const int DropdownMaxVisibleOptions = 7;

    private DropdownMenu? ActiveDropdown => _popups.Count == 0 ? null : _popups[^1].Dropdown;

    public bool IsDropdownOpen(RenderNode node)
    {
        foreach (var popup in _popups)
            if (popup.Dropdown?.Owner == node)
                return true;
        return false;
    }

    private bool CanExpandDropdown(RenderNode node) =>
        node.Control?.DropdownItems is not null && !IsDropdownOpen(node) && TryGetInteractiveBox(node, out _);

    public bool ExpandDropdown(RenderNode node)
    {
        if (!CanExpandDropdown(node))
            return false;
        ChangeComposition(() => ExpandDropdownCore(node));
        return true;
    }

    private void ExpandDropdownCore(RenderNode node)
    {
        // A deferred request may no longer belong to the active, enabled view.
        if (!CanExpandDropdown(node)) return;
        var control = node.Control!;
        var labels = control.DropdownItems!;
        int selected = (int)control.Value;
        var position = new ScrollPosition();
        var menu = FluentElement.Panel("dropdown-menu").VStack(0).Height(Math.Min(labels.Length, DropdownMaxVisibleOptions) * DropdownOptionHeight)
            .Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).BorderRadius(6).Scroll(ScrollAxis.Vertical, position);
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            FluentElement.Button($"option-{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}").Text(labels[index])
                .TextAlign(TextAlignment.Left).Height(DropdownOptionHeight)
                .UseButtonTheme(index == selected ? FluentButtonVariant.Accent : FluentButtonVariant.Standard)
                .OnClick(() => SelectDropdownOption(node, index)).Apply(menu);
        }

        var content = menu.CreateNode();
        foreach (var option in content.Children)
            option.DropdownOwner = node;

        PushPopup(new(content, node, node, new(node, content.Children, position, selected)));
    }

    public bool CollapseDropdown(RenderNode node)
    {
        if (ActiveDropdown?.Owner != node) return false;
        ChangeComposition(() =>
        {
            // Do not dismiss a different popup that was opened while queued.
            if (ActiveDropdown?.Owner == node) DismissPopupCore();
        });
        return true;
    }

    /// <summary>Gets the trigger even while its own popup is capturing interaction.</summary>
    public bool TryGetDropdownBox(RenderNode node, out LayoutBox box)
    {
        if (ActiveDropdown?.Owner == node)
        {
            foreach (var candidate in _boxes)
            {
                if (candidate.Node == node && IsVisible(candidate, candidate.Bounds))
                {
                    box = candidate;
                    return true;
                }
            }
        }

        box = default;
        return false;
    }

    /// <summary>Opens the focused dropdown or moves through its open list. Arrange again after a move.</summary>
    public bool MoveDropdownFocus(bool reverse, bool toEdge = false)
    {
        if (ActiveDropdown is not { } menu)
        {
            bool opened = !toEdge && Focused is { } node && ExpandDropdown(node);
            if (opened) SetFocusIndicatorVisible(true);
            return opened;
        }
        SetFocusIndicatorVisible(true);
        int last = menu.Options.Length - 1;
        int current = menu.PendingIndex ?? Array.IndexOf(menu.Options, Focused);
        if (current < 0)
            current = menu.LastFocusedIndex;
        menu.PendingIndex = toEdge
            ? (reverse ? 0 : last)
            : Math.Clamp(current + (reverse ? -1 : 1), 0, last);
        return true;
    }

    private void ApplyDropdownFocus()
    {
        if (ActiveDropdown is not { PendingIndex: int index } menu)
            return;

        menu.PendingIndex = null;
        if (FocusNodeCore(menu.Options[index]))
            menu.LastFocusedIndex = index;
    }

    private void SelectDropdownOption(RenderNode owner, int index)
    {
        // A selection requested by an arrangement callback must close and
        // commit after that layout; do not commit behind a still-active modal.
        if (SceneChangeInProgress)
        {
            (_pendingCompositionChanges ??= []).Enqueue(() => SelectDropdownOption(owner, index));
            return;
        }

        // Dismissal runs focus/popup handlers. They may replace or disable
        // this trigger, or open another modal. Let their queued scene changes
        // complete before revalidating the original owner for selection.
        if (!CollapseDropdown(owner)) return;
        if (_drainingSceneChanges)
            (_pendingCompositionChanges ??= []).Enqueue(() => SetControlValue(owner, index));
        else
            SetControlValue(owner, index);
    }

    private sealed class DropdownMenu(RenderNode owner, RenderNode[] options, ScrollPosition scroll, int selected)
    {
        public RenderNode Owner { get; } = owner;
        public RenderNode[] Options { get; } = options;
        public int? PendingIndex { get; set; } = selected;
        public int LastFocusedIndex { get; set; } = selected;

        public void RevealPendingOption(float height)
        {
            if (PendingIndex is not int index || height <= 0)
                return;

            double top = (double)index * DropdownOptionHeight;
            double bottom = top + DropdownOptionHeight;
            if (top < scroll.Offset || height < DropdownOptionHeight)
                scroll.Offset = top;
            else if (bottom > scroll.Offset + height)
                scroll.Offset = bottom - height;
        }
    }
}
