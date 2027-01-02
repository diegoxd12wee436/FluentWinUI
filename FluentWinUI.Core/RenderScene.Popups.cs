namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private readonly List<PopupEntry> _popups = [];
    private RenderNode? _arrangingPopup;
    private RenderNode? ActivePopup => _popups.Count == 0 ? null : _popups[^1].Content;

    public bool IsPopupOpen => _popups.Count > 0;

    /// <summary>Raised when a popup opens or closes. Arrange the scene again to update its layout.</summary>
    public event EventHandler? PopupChanged;

    /// <summary>Opens a modal popup on the scene's top layer. An optional anchor places it next to a rendered element.</summary>
    /// <remarks>Popups are stacked. The topmost popup captures focus and closes when a pointer presses outside it.</remarks>
    public void ShowPopup(FluentElement content, RenderNode? anchor = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ShowPopupSnapshot(content.CreateNode(), anchor);
    }

    // The debug host captures popup content during Compose, then commits it
    // only after the replacement composition succeeds.
    internal void ShowPopupSnapshot(RenderNode content, RenderNode? anchor)
    {
        ValidateRoot(content);
        ChangeComposition(() => PushPopup(new(content, anchor, Focused)));
    }

    private void PushPopup(PopupEntry entry)
    {
        entry.Content.SetActionsAttached(!_bindingsDetached);
        _popups.Add(entry);
        ClearFocus();
        CancelPointer();
        PopupChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Closes the topmost popup and restores the previous focus when it is still available.</summary>
    /// <remarks>Requests made inside an active scene transaction are queued in order.</remarks>
    public bool DismissPopup()
    {
        if (_popups.Count == 0)
            return false;
        ChangeComposition(DismissPopupCore);
        return true;
    }

    private void DismissPopupCore()
    {
        if (_popups.Count == 0)
            return;
        var dismissed = _popups[^1];
        _popups.RemoveAt(_popups.Count - 1);
        TrimDismissedPopupGeometry(dismissed.Content);
        DetachSubtree(dismissed.Content);
        ClearFocus();
        if (dismissed.PreviousFocus is { } previous)
            FocusNodeCore(previous);
        CancelPointer();
        PopupChanged?.Invoke(this, EventArgs.Empty);
    }

    private void TrimDismissedPopupGeometry(RenderNode content)
    {
        int start = _boxes.FindIndex(box => box.PopupRoot == content);
        if (start < 0) return;
        // Topmost popup and its tooltip are the tail of paint order. No root
        // or earlier popup shifts, so surviving viewport/descendant indices stay valid.
        for (int i = start; i < _boxes.Count; i++)
        {
            _disabledNodes.Remove(_boxes[i].Node);
            _nextDisabledNodes.Remove(_boxes[i].Node);
        }
        _boxes.RemoveRange(start, _boxes.Count - start);
        _scrollViewports.RemoveAll(viewport => viewport.OwnerBoxIndex >= start);
        _scrollbarPaintOrder.RemoveAll(viewport => viewport.OwnerBoxIndex >= start);
        if (_hasPlanes)
        {
            // The dismissed tail may contain complete plane groups. Retire them
            // now, not on a later layout, so painting/input cannot sample stale
            // box indices or leave an invisible popup's animation running.
            _hasPlanes = false;
            foreach (ref readonly var box in Boxes)
                if (box.Node.InPlaneGroup) { _hasPlanes = true; break; }
            PreparePlanes();
        }
        _lastTextIndex = -1;
        _regionSafe = null;
        LayoutVersion++;
        InvalidateInputGeometry();
    }

    private bool IsInPopupScope(in LayoutBox box) => box.PopupRoot == ActivePopup;

    private bool ContainsActivePopup(float x, float y)
    {
        foreach (var box in _boxes)
        {
            if (IsInPopupScope(box) && IsVisible(box, box.Bounds) && ContainsPoint(box, x, y))
                return true;
        }
        return false;
    }

    private void ArrangePopups(ITextMeasurer? textMeasurer)
    {
        foreach (var popup in _popups)
        {
            int start = _boxes.Count;
            ArrangeTopLayer(popup.Content, GetPopupAnchor(popup.Anchor), gap: 0, textMeasurer, popup.Dropdown);
            if (_boxes.Count != start) RegisterPlanesFrom(start);
        }
    }

    private void ArrangeTopLayer(RenderNode content, UiRect? anchorBounds, float gap, ITextMeasurer? textMeasurer,
        DropdownMenu? dropdown = null)
    {
        _arrangingPopup = content;
        try
        {
            if (ResolveVisibility(content, _viewport.Width) == ElementVisibility.Collapsed)
                return;

            float preferred = Coordinate(PreferredWidth(content, textMeasurer));
            float width = preferred > 0 ? Math.Min(preferred, _viewport.Width) : _viewport.Width;
            if (dropdown is not null && anchorBounds is { } dropdownAnchor)
                width = Math.Max(width, dropdownAnchor.Width);
            var slot = _viewport with { Width = width };
            float height = Math.Min(_viewport.Height, MeasureSlotHeight(content, slot, textMeasurer, _viewport,
                fillWidth: true, _viewport.Width));
            float x = (_viewport.Width - width) / 2;
            float y = (_viewport.Height - height) / 2;
            if (anchorBounds is { } anchor)
            {
                x = Math.Clamp(anchor.X, 0, _viewport.Width - width);
                float below = anchor.Bottom + gap;
                float availableBelow = Math.Max(0, _viewport.Height - below);
                float availableAbove = Math.Max(0, anchor.Y - gap);
                if (dropdown is not null && (availableBelow > 0 || availableAbove > 0))
                {
                    bool placeBelow = height <= availableBelow || availableBelow >= availableAbove;
                    height = Math.Min(height, placeBelow ? availableBelow : availableAbove);
                    y = placeBelow ? below : anchor.Y - gap - height;
                }
                else
                {
                    float above = anchor.Y - height - gap;
                    y = height <= availableBelow || above < 0 ? Math.Min(below, _viewport.Height - height) : above;
                }
            }

            dropdown?.RevealPendingOption(height);
            ArrangeNode(content, slot with { X = x, Y = y }, textMeasurer, _viewport,
                fillWidth: true, alignmentHeight: height, containerWidth: _viewport.Width,
                defaultVerticalAlignment: Align.Stretch);
        }
        finally
        {
            _arrangingPopup = null;
        }
    }

    private UiRect? GetPopupAnchor(RenderNode? anchor, bool requireActiveScope = false)
    {
        if (anchor is null)
            return null;

        foreach (var box in _boxes)
        {
            if (box.Node == anchor && (!requireActiveScope || IsInPopupScope(box)) && IsVisible(box, box.Bounds))
                return VisibleBounds(box, box.Bounds);
        }
        return null;
    }

    private sealed record PopupEntry(RenderNode Content, RenderNode? Anchor, RenderNode? PreviousFocus, DropdownMenu? Dropdown = null);
}
