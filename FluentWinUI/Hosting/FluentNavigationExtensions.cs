using FluentWinUI.Core;
using Windows.System;
using Microsoft.UI.Xaml.Input;

namespace FluentWinUI.Hosting;

public partial class FluentWindow
{
    /// <summary>Optional UI-thread key filter for an external input adapter that already handles a native key.
    /// Applies to the original and routed key; null preserves the ordinary native path.</summary>
    public Func<VirtualKey, bool>? NavigationKeyFilter
    {
        get => _surface.NavigationKeyFilter;
        set { FluentHost.VerifyThread(DispatcherQueue); _surface.NavigationKeyFilter = value; }
    }

    /// <summary>Routes a navigation command on the UI thread without synthesizing a system key.</summary>
    public bool Navigate(FluentKey key, bool repeat = false)
    {
        FluentHost.VerifyThread(DispatcherQueue);
        return ReferenceEquals(Content, _surface) && _surface.RouteExternalNavigation(key, repeat);
    }
}

public sealed partial class FluentHost
{
    /// <summary>Optional UI-thread native key filter for an external input adapter.</summary>
    public Func<VirtualKey, bool>? NavigationKeyFilter
    {
        get => _surface.NavigationKeyFilter;
        set { VerifyThread(DispatcherQueue); _surface.NavigationKeyFilter = value; }
    }

    /// <summary>Routes a navigation command to this mounted host on its UI thread.</summary>
    public bool Navigate(FluentKey key, bool repeat = false)
    {
        VerifyThread(DispatcherQueue);
        return ReferenceEquals(Content, _surface) && _surface.RouteExternalNavigation(key, repeat);
    }
}

internal sealed partial class FluentSurface
{
    internal Func<VirtualKey, bool>? NavigationKeyFilter { get; set; }

    internal bool RouteExternalNavigation(FluentKey key, bool repeat)
    {
        if (!IsLoaded || !_paintVisible || XamlRoot is not { } root) return false;
        // Do not steal input from a native dialog or another control in an
        // ordinary Window containing a FluentHost.
        var focused = FocusManager.GetFocusedElement(root);
        if (focused is not null && !ReferenceEquals(focused, this) && !IsEditorSource(focused)) return false;
        return RouteNavigation(key, repeat, selectInitial: true);
    }
}
