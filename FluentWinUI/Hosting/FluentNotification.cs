using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace FluentWinUI.Hosting;

public sealed class FluentNotification : IDisposable
{
    private readonly AppNotificationManager _manager;
    private readonly Action<string> _activated;

    private FluentNotification(AppNotificationManager manager, Action<string> activated)
    {
        _manager = manager;
        _activated = activated;
        manager.NotificationInvoked += OnInvoked;
    }

    public static FluentNotification? Register(Action<string> activated)
    {
        ArgumentNullException.ThrowIfNull(activated);
        if (!AppNotificationManager.IsSupported())
            return null;
        var service = new FluentNotification(AppNotificationManager.Default, activated);
        try
        {
            service._manager.Register();
            return service;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
            service._manager.NotificationInvoked -= service.OnInvoked;
            Trace.TraceWarning("Could not register app notifications: {0}", exception.Message);
            return null;
        }
    }

    public static bool Show(string title, string message, string action)
    {
        if (!AppNotificationManager.IsSupported())
            return false;
        try
        {
            var toast = new AppNotificationBuilder().AddArgument("action", action)
                .AddText(title).AddText(message).BuildNotification();
            AppNotificationManager.Default.Show(toast);
            return toast.Id != 0;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            Trace.TraceWarning("Could not show app notification: {0}", ex.Message);
            return false;
        }
    }

    internal void RouteActivation(AppNotificationActivatedEventArgs args)
    {
        if (args.Arguments.TryGetValue("action", out var action))
            _activated(action);
    }

    private void OnInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args) =>
        RouteActivation(args);

    public void Dispose()
    {
        _manager.NotificationInvoked -= OnInvoked;
        _manager.Unregister();
    }
}
