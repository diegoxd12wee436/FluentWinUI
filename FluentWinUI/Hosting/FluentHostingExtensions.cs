using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

/// <summary>Installs or reuses one FluentHost in a native WinUI destination.</summary>
public static class FluentHostingExtensions
{
    /// <summary>Appends to an empty window, an empty Grid placeholder, or an existing host.</summary>
    public static AppliedElement Apply(this FluentElement element, Window target)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if (target is FluentWindow) throw Legacy();
        return Append(element, target.Content, host => target.Content = host);
    }

    public static AppliedElement Apply(this FluentElement element, Page target)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if (target is FluentPage) throw Legacy();
        return Append(element, target.Content, host => target.Content = host);
    }

    public static AppliedElement Apply(this FluentElement element, UserControl target)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if ((object)target is FluentPage) throw Legacy();
        return target is FluentHost host ? host.Append(element) :
            Append(element, target.Content, value => target.Content = value);
    }

    /// <summary>Appends to an explicitly selected Grid slot. Existing native children are never deleted.</summary>
    public static AppliedElement Apply(this FluentElement element, Grid target)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        FluentHost.VerifyThread(target.DispatcherQueue);
        return AppendToGrid(element, target);
    }

    public static AppliedElement Apply(this FluentElement element, FluentHost target)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(target);
        return target.Append(element);
    }

    // Mount/replace is intentionally not an Apply overload. Explicit replacement
    // is the only path permitted to replace nonempty native content.
    public static FluentHost SetFluentContent(this Window target, FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(root);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if (target is FluentWindow) throw Legacy();
        return Replace(root, target.Content, host => target.Content = host);
    }

    public static FluentHost SetFluentContent(this Page target, FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(root);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if (target is FluentPage) throw Legacy();
        return Replace(root, target.Content, host => target.Content = host);
    }

    public static FluentHost SetFluentContent(this UserControl target, FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(root);
        FluentHost.VerifyThread(target.DispatcherQueue);
        if ((object)target is FluentPage) throw Legacy();
        if (target is FluentHost host)
        {
            host.Mount(root);
            return host;
        }
        return Replace(root, target.Content, value => target.Content = value);
    }

    private static AppliedElement Append(FluentElement element, object? content, Action<FluentHost> attach)
    {
        if (content is FluentHost host) return host.Append(element);
        if (content is Grid grid) return AppendToGrid(element, grid);
        if (content is not null) throw Occupied();

        var node = FluentHost.CaptureRoot(element);
        host = new FluentHost();
        var result = host.Append(node);
        attach(host);
        return result;
    }

    private static bool IsSimpleSlot(Grid grid) =>
        grid.RowDefinitions.Count == 0 && grid.ColumnDefinitions.Count == 0;

    private static AppliedElement AppendToGrid(FluentElement element, Grid grid)
    {
        if (grid is FluentSurface) throw Legacy();
        if (!IsSimpleSlot(grid)) throw Occupied();
        if (grid.Children.Count == 1 && grid.Children[0] is FluentHost existing)
            return existing.Append(element);
        if (grid.Children.Count != 0) throw Occupied();

        var node = FluentHost.CaptureRoot(element);
        var host = new FluentHost();
        var result = host.Append(node);
        grid.Children.Add(host); // Preserve the Grid, its XAML identity, and attached properties.
        return result;
    }

    private static FluentHost Replace(FluentElement root, object? content, Action<FluentHost> attach)
    {
        if (content is FluentSurface) throw Legacy();
        var node = FluentHost.CaptureRoot(root);
        if (content is FluentHost host)
        {
            host.MountSnapshot(node);
            return host;
        }
        if (content is Grid grid && IsSimpleSlot(grid) && grid.Children.Count <= 1)
        {
            if (grid.Children.Count == 1 && grid.Children[0] is FluentHost previous)
            {
                previous.MountSnapshot(node);
                return previous;
            }
            if (grid.Children.Count == 0)
            {
                host = new FluentHost();
                host.MountSnapshot(node);
                grid.Children.Add(host);
                return host;
            }
        }

        host = new FluentHost();
        host.MountSnapshot(node); // Invalid snapshots fail before the native content is replaced.
        attach(host);
        return host;
    }

    private static InvalidOperationException Legacy() => new(
        "This destination uses FluentWindow or FluentPage. Use the original Apply(IFluentParent) or Mount API.");

    private static InvalidOperationException Occupied() => new(
        "The destination already contains native content or Grid definitions. Select an empty Grid slot or FluentHost, " +
        "or explicitly call SetFluentContent to replace a Window, Page, or UserControl's content.");
}
