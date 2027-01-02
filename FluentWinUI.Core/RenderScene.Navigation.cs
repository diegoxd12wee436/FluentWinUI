namespace FluentWinUI.Core;

/// <summary>Work a host must perform after routing a semantic navigation key.</summary>
public enum NavigationResult { None, Frame, Layout, Focus, FocusLayout, Choice, Popup, Handled }

public sealed partial class RenderScene
{
    /// <summary>Routes navigation through the same controls, focus and modal rules for keyboards and optional input adapters.</summary>
    public NavigationResult Navigate(FluentKey key, bool repeat = false, bool selectInitial = false)
    {
        if (!Enum.IsDefined(key)) return NavigationResult.None;
        if (key == FluentKey.Escape)
        {
            // Escape first ends the innermost drag interaction. A later key
            // press can dismiss the modal without losing the source's focus.
            if (IsDragging)
            {
                SetFocusIndicatorVisible(true);
                HandleDragDropKey(key, repeat);
                return NavigationResult.Frame;
            }
            if (IsPopupOpen)
            {
                bool changed = SetFocusIndicatorVisible(true);
                if (!repeat && DismissPopup()) return NavigationResult.Popup;
                return changed ? NavigationResult.Frame : NavigationResult.Handled;
            }
            if (DismissTooltip()) return NavigationResult.Handled;
        }
        SetFocusIndicatorVisible(true);
        if (HandleKey(key, repeat)) return NavigationResult.Frame;
        if (key is FluentKey.PageUp or FluentKey.PageDown && ScrollFocusedPage(key == FluentKey.PageDown))
            return NavigationResult.FocusLayout;
        if (Focused is not { } node)
            return selectInitial && key is not FluentKey.Escape && MoveFocus(false) ? NavigationResult.Focus : NavigationResult.None;
        if (key is FluentKey.Enter or FluentKey.Space)
            return ActivateFocused(key, repeat) ? NavigationResult.Frame : NavigationResult.None;
        if (key is FluentKey.Up or FluentKey.Down or FluentKey.Home or FluentKey.End &&
            MoveDropdownFocus(key is FluentKey.Up or FluentKey.Home, key is FluentKey.Home or FluentKey.End))
            return NavigationResult.Layout;
        if (key is FluentKey.Left or FluentKey.Right or FluentKey.Home or FluentKey.End &&
            MoveTabFocus(key is FluentKey.Left or FluentKey.Home, key is FluentKey.Home or FluentKey.End))
            return NavigationResult.Choice;
        if (key is FluentKey.Left or FluentKey.Up or FluentKey.Right or FluentKey.Down &&
            MoveRadioFocus(key is FluentKey.Left or FluentKey.Up))
            return NavigationResult.Choice;
        if (node.Control is { Kind: ControlKind.Slider } slider &&
            key is FluentKey.Left or FluentKey.Right or FluentKey.Up or FluentKey.Down or FluentKey.Home or FluentKey.End)
        {
            SetControlValue(node, key switch
            {
                FluentKey.Home => slider.Minimum,
                FluentKey.End => slider.Maximum,
                FluentKey.Right or FluentKey.Up => slider.Value + slider.Step,
                _ => slider.Value - slider.Step
            });
            return NavigationResult.Frame;
        }
        if (key is FluentKey.Left or FluentKey.Right or FluentKey.Home or FluentKey.End &&
            TryGetScrollViewport(node, out var viewport) && viewport.Axis == ScrollAxis.Horizontal &&
            ScrollTo(node, key switch
            {
                FluentKey.Home => 0,
                FluentKey.End => viewport.MaximumOffset,
                FluentKey.Left => viewport.Offset - 32,
                _ => viewport.Offset + 32
            })) return NavigationResult.Layout;
        return MoveFocus(key) ? NavigationResult.Focus : NavigationResult.None;
    }
}
