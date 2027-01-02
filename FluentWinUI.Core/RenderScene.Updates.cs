namespace FluentWinUI.Core;

/// <summary>After a changed update, arrange the whole scene if Damage is null.
/// Otherwise the new layout is ready and Damage encloses the old and new content.</summary>
public readonly record struct SceneUpdate(bool Changed, UiRect? Damage, int ArrangedBoxes);

public sealed partial class RenderScene
{
    private int _lastTextIndex = -1;
    internal event Action<RenderNode, string, string>? NodeNameChanged;

    private void SetNodeText(RenderNode node, string text)
    {
        if (node.Text == text) return;
        if (NodeNameChanged is not { } notify)
        {
            node.Text = text;
            return;
        }

        string Name() => node.AutomationName ?? node.TabPanelOwner?.Text ??
            (string.IsNullOrWhiteSpace(node.Text) ? node.Id : node.Text);
        string before = Name();
        node.Text = text;
        string after = Name();
        if (!StringComparer.Ordinal.Equals(before, after)) notify(node, before, after);
    }
    private bool? _regionSafe;

    /// <summary>Changes when arranged geometry is rebuilt or cleared, including scroll, resize and replacement.</summary>
    public long LayoutVersion { get; private set; }

    /// <summary>True when the renderer can replay a clip including moving leaves.</summary>
    public bool CanRedrawRegion => _drop is null && _ripple is null && !IsPopupOpen && !IsTooltipOpen &&
        (_regionSafe ??= CheckRegionSafety());

    private bool _hasPaintSources;
    private bool _hasShadows;
    private bool _hasLayers;

    // A changed clip can shift the origin of an opacity layer or round transformed edges differently.
    internal bool CanRedrawFocus => !_hasLayers && !_hasShadows && !HasDynamicPaint;

    /// <summary>Retaining a second GPU surface for shadowed cards can cost more
    /// than replaying their already baked textures. Raster can still reuse pixels.</summary>
    public bool CanRedrawGpuRegion => CanRedrawRegion && !_hasShadows;
    public bool HasDynamicPaint => _hasPlanes || _hasPaintSources || _transitions.Count != 0 ||
        Hovered != null || Pressed != null;

    public bool NeedsPaintSample(RenderNode node) => node.HasProjection || node.Paint is not null || !node.Transform.IsIdentity ||
        node == Hovered || node == Pressed || _transitions.ContainsKey(node);

    private bool CheckRegionSafety()
    {
        if (_orderLayers || HasCompositingGroups) return false;
        _hasPaintSources = false;
        _hasShadows = _hasLayers = false;
        var boxes = Boxes;
        for (int i = 0; i < boxes.Length; i++)
        {
            ref readonly var box = ref boxes[i];
            var node = box.Node;
            var style = node.Style;
            if (node.Geometry is { } geometry)
            {
                var h = geometry.Matrix;
                var b = box.Bounds;
                if (h.W(h.G < 0 ? b.Right : b.X, h.H < 0 ? b.Bottom : b.Y) < PlaneProjection.Near ||
                    box.LayerOpacity != 1 || node.CanFlip) return false;
            }
            bool sampled = node.Paint is not null || !node.Transform.IsIdentity;
            bool versioned = node.Drawing?.Target is IVersionedDrawing;
            _hasPaintSources |= sampled || versioned;
            _hasLayers |= box.LayerOpacity != 1;
            bool shadows = HasShadows(style);
            _hasShadows |= shadows;
            // Opacity on a group needs its complete SaveLayer and all descendants.
            if ((box.LastDescendantIndex != i && (box.LayerOpacity != 1 || sampled)) || (node.Drawing is not null && !versioned) ||
                node.TextBox is not null || node.Control is not null || node.BadgeText is not null ||
                node.Particles is not null || node.IsScrollContainer || (node.IsCard && !node.HasProjection) || style.HoverElevation != 0 || style.Backdrop.HasBlur ||
                (box.LastDescendantIndex != i && shadows) ||
                style.GradientFill is { HasMotion: true } || style.Border.Gradient is { HasMotion: true })
                return false;
        }
        return true;
    }

    private static bool HasShadows(ElementStyle style) => style.Shadow != default || !style.AdditionalShadows.IsEmpty;

    /// <summary>Changes an arranged label or button without replacing the composition.
    /// The ID must be unique in the current layout. Use the same measurer as Arrange.</summary>
    public SceneUpdate UpdateText(string id, string text, ITextMeasurer? measurer = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(text);
        int index = _lastTextIndex;
        if ((uint)index >= _boxes.Count || _boxes[index].Node.Id != id)
        {
            index = -1;
            for (int i = 0; i < _boxes.Count; i++)
            {
                if (_boxes[i].Node.Id != id)
                    continue;
                if (index >= 0)
                    throw new InvalidOperationException($"Multiple arranged elements have ID '{id}'.");
                index = i;
            }
            if (index < 0)
                throw new ArgumentException($"No arranged element has ID '{id}'.", nameof(id));
            _lastTextIndex = index;
        }

        var target = _boxes[index].Node;
        if (target.Rich is not null || IsRichLink(index, target))
            throw new InvalidOperationException("RichText paragraphs and their inline links are read-only. Mount a new paragraph to change its text.");
        if (target.Control is not null || target.TextBox is not null || target.IsScrollContainer)
            throw new InvalidOperationException($"'{id}' is not a label or plain button.");
        if (target.Text == text)
            return default;

        SetNodeText(target, text);
        // A fixed panel isolates intrinsic size changes from its ancestors. Its
        // children are clipped by ArrangeNode even when their content overflows.
        if (!HasCompositingGroups && !_hasPlanes && !IsPopupOpen && _tooltipContent is null && !_hasEnabledRules)
        {
            for (int first = index; first >= 0; first--)
            {
                var box = _boxes[first];
                if (box.LastDescendantIndex < index)
                    continue;
                var layout = box.Node.Layout;
                if (layout.Width is null || layout.Height is null || layout.Margin != default)
                    continue;
                int count = box.LastDescendantIndex - first + 1;
                if (TryArrangePanel(first, box, count, measurer, index, out var damage))
                    return new(true, damage, count);
                break;
            }
        }
        return new(true, null, 0);
    }

    // Generated links are ordinary hit/focus nodes, not labels. Avoid adding
    // state to every node: only inspect the actual rich parent's children for
    // an ID that could belong to an inline link.
    private bool IsRichLink(int index, RenderNode target)
    {
        if (!target.Id.StartsWith("inline-link-", StringComparison.Ordinal)) return false;
        for (int i = index - 1; i >= 0; i--)
        {
            var box = _boxes[i];
            if (box.Node.Rich is not null && box.LastDescendantIndex >= index &&
                Array.IndexOf(box.Node.Children, target) >= 0) return true;
        }
        return false;
    }

    private bool TryArrangePanel(int first, LayoutBox panel, int count, ITextMeasurer? measurer,
        int target, out UiRect damage)
    {
        damage = _boxes[target].Bounds;
        if (panel.IsHidden || panel.GpuCard is not null || panel.EffectiveOpacity != 1 ||
            (count > 1 && (_pointerInScene || _customCapture is not null || _pressed is not null)) ||
            !IsLocalTree(panel.Node))
            return false;

        // Append a provisional subtree using the normal layout algorithm. No
        // sibling indices, focus targets or input state change on the fast path.
        int start = _boxes.Count;
        try
        {
            ArrangeNode(panel.Node, panel.Bounds, measurer, panel.ClipBounds, true, panel.Bounds.Height);
            if (_boxes.Count - start != count || _boxes[start].Bounds != panel.Bounds)
                return false;
            for (int i = 0; i < count; i++)
            {
                var old = _boxes[first + i];
                var next = _boxes[start + i];
                // A moving shadow can reach outside the layout damage. A changed
                // focused slot also needs full layout to revalidate its exposure.
                if (old.Node != next.Node || ((old.Bounds != next.Bounds || old.ClipBounds != next.ClipBounds) &&
                    (old.Node == Focused || HasShadows(old.Node.Style))))
                    return false;
            }
            for (int i = 0; i < count; i++)
            {
                var box = _boxes[start + i];
                var old = _boxes[first + i];
                // Intrinsic text can move siblings. Keep the unchanged prefix of
                // a row out of the damage, including when the text shrinks.
                if (old.Bounds != box.Bounds || old.ContentBounds != box.ContentBounds || old.ClipBounds != box.ClipBounds)
                {
                    InvalidateInputGeometry();
                    float x = Math.Min(damage.X, Math.Min(old.Bounds.X, box.Bounds.X));
                    float y = Math.Min(damage.Y, Math.Min(old.Bounds.Y, box.Bounds.Y));
                    damage = new(x, y, Math.Max(damage.Right, Math.Max(old.Bounds.Right, box.Bounds.Right)) - x,
                        Math.Max(damage.Bottom, Math.Max(old.Bounds.Bottom, box.Bounds.Bottom)) - y);
                }
                _boxes[first + i] = box with { LastDescendantIndex = box.LastDescendantIndex - start + first };
            }
            damage = damage.Intersect(panel.Bounds);
            return true;
        }
        finally
        {
            _boxes.RemoveRange(start, _boxes.Count - start);
        }

        static bool IsLocalTree(RenderNode node)
        {
            var layout = node.Layout;
            if (node.IsScrollContainer || node.TextBox is not null || node.IsCard ||
                layout.ResolveVisibility is not null || layout.WidthVisibility is not null ||
                layout.ResponsiveRules is not null || layout.Placement is not null || layout.Mode == LayoutMode.CenteredStrip)
                return false;
            foreach (var child in node.Children)
                if (!IsLocalTree(child))
                    return false;
            return true;
        }
    }
}
