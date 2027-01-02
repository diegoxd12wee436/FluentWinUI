using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using FluentWinUI.Hosting;
using Windows.Gaming.Input;
using VirtualKey = Windows.System.VirtualKey;

namespace FluentWinUI.Gamepad;

/// <summary>Explicit, scoped Windows gamepad support for a FluentWindow.</summary>
public sealed class GamepadNavigation : IDisposable, IGamepadSource
{
    private static readonly ConditionalWeakTable<Window, GamepadNavigation> Sessions = new();
    private readonly Window _window;
    private readonly FluentWindow? _fluent;
    private readonly FluentHost? _host;
    private readonly DispatcherQueue _dispatcher;
    private readonly GamepadNavigator _navigation;
    private readonly Func<VirtualKey,bool> _filter = IsGamepad;
    private readonly KeyEventHandler _keyUp;
    private Windows.Gaming.Input.Gamepad? _device;
    private DispatcherQueueTimer? _timer;
    private UIElement? _filteredRoot;
    private EventHandler<Windows.Gaming.Input.Gamepad>? _changed;
    private long _generation;
    private bool _active, _disposed;

    private Func<VirtualKey,bool>? Filter
    {
        get => _fluent is { } fluent ? fluent.NavigationKeyFilter : _host!.NavigationKeyFilter;
        set { if (_fluent is { } fluent) fluent.NavigationKeyFilter = value; else _host!.NavigationKeyFilter = value; }
    }

    private GamepadNavigation(Window window, FluentWindow? fluent, FluentHost? host)
    {
        _window = window;
        _fluent = fluent;
        _host = host;
        _dispatcher = window.DispatcherQueue;
        _navigation = new((key, repeat) =>
        {
            if (!_active) return;
            if (_fluent is { } target) target.Navigate(key, repeat);
            else if (_host is { } h && h.XamlRoot is { } root && Equals(root, (_window.Content as FrameworkElement)?.XamlRoot))
                h.Navigate(key, repeat);
        });
        _keyUp = (_, args) => { if (IsGamepad(args.OriginalKey) || IsGamepad(args.Key)) args.Handled = true; };
        window.Activated += Activated;
        window.Closed += Closed;
        if (host is not null) host.Unloaded += HostUnloaded;
    }

    /// <summary>Attach before activating the window. Dispose disables; closing the window disposes automatically.</summary>
    public static GamepadNavigation Attach(FluentWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return AttachCore(window, window, null);
    }

    /// <summary>Attach to a FluentHost in an ordinary WinUI Window before activating the window.</summary>
    public static GamepadNavigation Attach(Window window, FluentHost host)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(host);
        if (!host.DispatcherQueue.HasThreadAccess) throw new InvalidOperationException("Use the host's UI thread.");
        return AttachCore(window, null, host);
    }

    private static GamepadNavigation AttachCore(Window window, FluentWindow? fluent, FluentHost? host)
    {
        if (!window.DispatcherQueue.HasThreadAccess) throw new InvalidOperationException("Use the window's UI thread.");
        if (Sessions.TryGetValue(window, out _)) throw new InvalidOperationException("This window already has gamepad navigation.");
        if ((fluent is { } f ? f.NavigationKeyFilter : host!.NavigationKeyFilter) is not null)
            throw new InvalidOperationException("The target already has an input filter.");
        var session = new GamepadNavigation(window, fluent, host);
        Sessions.Add(window, session);
        return session;
    }

    private void Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) { Deactivate(); return; }
        if (_active || _disposed) return;
        _active = true;
        long token = ++_generation;
        _changed = (_, _) =>
        {
            _dispatcher.TryEnqueue(() => { if (_active && token == _generation) Reconcile(); });
        };
        Windows.Gaming.Input.Gamepad.GamepadAdded += _changed;
        Windows.Gaming.Input.Gamepad.GamepadRemoved += _changed;
        Reconcile();
    }

    private void Reconcile()
    {
        if (!_active) return;
        var pads = Windows.Gaming.Input.Gamepad.Gamepads;
        // Keep the selected device until it leaves. A second pad cannot press A
        // on the same focused control; reconnect must pass through neutral.
        Windows.Gaming.Input.Gamepad? next = null;
        for (int i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            next ??= pad;
            if (ReferenceEquals(_device, pad)) { next = pad; break; }
        }
        if (!ReferenceEquals(next, _device)) _navigation.Reset();
        _device = next;
        if (next is null) { StopPolling(); return; }
        if (_timer is null)
        {
            if (Filter is not null && Filter != _filter)
                return; // Never overwrite another input adapter's filter.
            Filter = _filter;
            if ((_host as UIElement ?? _window.Content as UIElement) is { } root)
            {
                _filteredRoot = root;
                root.PreviewKeyUp += _keyUp;
            }
            _timer = _dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(16);
            _timer.IsRepeating = true;
            _navigation.Enabled = true;
            _timer.Tick += Tick;
            _timer.Start();
        }
    }

    private void Tick(DispatcherQueueTimer sender, object args)
    {
        if (!_active || !ReferenceEquals(sender, _timer)) return;
        if (Filter != _filter)
        {
            // Another explicitly installed adapter owns native key handling.
            // Stop rather than dispatch the same native button twice.
            _device = null;
            StopPolling();
            return;
        }
        if (!_navigation.Poll(this))
        {
            // A removed device may throw once before the device list updates.
            // The connection events alone will start a fresh timer.
            _device = null;
            _navigation.Reset();
            StopPolling();
        }
    }

    bool IGamepadSource.TryRead(out GamepadState state)
    {
        state = default;
        if (!_active || _device is not { } device) return false;
        GamepadReading reading;
        try { reading = device.GetCurrentReading(); }
        catch (COMException) { return false; }
        catch (InvalidOperationException) { return false; }
        GamepadButton pressed = GamepadButton.None;
        if ((reading.Buttons & GamepadButtons.DPadUp) != 0) pressed |= GamepadButton.Up;
        if ((reading.Buttons & GamepadButtons.DPadDown) != 0) pressed |= GamepadButton.Down;
        if ((reading.Buttons & GamepadButtons.DPadLeft) != 0) pressed |= GamepadButton.Left;
        if ((reading.Buttons & GamepadButtons.DPadRight) != 0) pressed |= GamepadButton.Right;
        if ((reading.Buttons & GamepadButtons.A) != 0) pressed |= GamepadButton.Accept;
        if ((reading.Buttons & GamepadButtons.B) != 0) pressed |= GamepadButton.Back;
        state = new(pressed, reading.LeftThumbstickX, reading.LeftThumbstickY);
        return true;
    }

    private static bool IsGamepad(VirtualKey key) =>
        (int)key >= (int)VirtualKey.GamepadA && (int)key <= (int)VirtualKey.GamepadRightThumbstickLeft;

    private void StopPolling()
    {
        _navigation.Enabled = false;
        if (_timer is { } timer)
        {
            timer.Stop();
            timer.Tick -= Tick;
            _timer = null;
        }
        if (_filteredRoot is { } root) { root.PreviewKeyUp -= _keyUp; _filteredRoot = null; }
        if (Filter == _filter) Filter = null;
    }

    private void Deactivate()
    {
        _active = false;
        _generation++;
        if (_changed is { } changed)
        {
            Windows.Gaming.Input.Gamepad.GamepadAdded -= changed;
            Windows.Gaming.Input.Gamepad.GamepadRemoved -= changed;
            _changed = null;
        }
        _device = null;
        _navigation.Reset();
        StopPolling();
    }

    private void Closed(object sender, WindowEventArgs args) => Dispose();
    private void HostUnloaded(object sender, RoutedEventArgs args) => Dispose();

    /// <summary>Stops polling, unregisters native events, and leaves the current Fluent focus unchanged.</summary>
    public void Dispose()
    {
        if (!_dispatcher.HasThreadAccess) throw new InvalidOperationException("Use the window's UI thread.");
        if (_disposed) return;
        _disposed = true;
        Deactivate();
        _window.Activated -= Activated;
        _window.Closed -= Closed;
        if (_host is not null) _host.Unloaded -= HostUnloaded;
        Sessions.Remove(_window);
    }
}

public static class GamepadExtensions
{
    /// <summary>Enable D-pad/left stick navigation, A to confirm and B to dismiss. Call before Activate.</summary>
    public static GamepadNavigation UseGamepad(this FluentWindow window) => GamepadNavigation.Attach(window);

    /// <summary>Enable the same navigation for a FluentHost embedded in an ordinary WinUI Window.</summary>
    public static GamepadNavigation UseGamepad(this FluentHost host, Window owner) => GamepadNavigation.Attach(owner, host);
}
