namespace FluentWinUI.Core;

public enum FluentKey { Enter, Space, Escape, Left, Right, Up, Down, Home, End, PageUp, PageDown }

public partial class FluentElement
{
    private int _tabIndex;
    private Func<int>? _resolveTabIndex;
    private Dictionary<FluentKey, Action>? _keyHandlers;

    /// <summary>Orders the focusable element by index, then layout order. Use -1 to skip Tab and Shift+Tab.</summary>
    public FluentElement TabIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, -1);
        _tabIndex = index;
        _resolveTabIndex = null;
        return this;
    }

    /// <summary>Reads the tab index when navigating. A negative index skips sequential focus.</summary>
    public FluentElement TabIndex(Func<int> index)
    {
        ArgumentNullException.ThrowIfNull(index);
        _resolveTabIndex = index;
        return this;
    }

    /// <summary>Handles a scene key while this element has focus.</summary>
    public FluentElement OnKey(FluentKey key, Action action)
    {
        if (!Enum.IsDefined(key))
            throw new ArgumentOutOfRangeException(nameof(key));
        ArgumentNullException.ThrowIfNull(action);
        (_keyHandlers ??= [])[key] = action;
        return this;
    }
}
