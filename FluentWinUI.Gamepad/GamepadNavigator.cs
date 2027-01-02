using FluentWinUI.Core;

namespace FluentWinUI.Gamepad;

[Flags]
public enum GamepadButton { None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Accept = 16, Back = 32 }

/// <summary>Provider-independent digital buttons and left thumbstick (positive Y is up).</summary>
public readonly record struct GamepadState(GamepadButton Buttons, double X = 0, double Y = 0);

/// <summary>Provider supplies one snapshot; false means no active controller.</summary>
public interface IGamepadSource
{
    bool TryRead(out GamepadState state);
}

/// <summary>Opt-in controller navigation. The owner drives Update only while connected and active.</summary>
public sealed class GamepadNavigator
{
    private const double EnterDeadzone = .55;
    private const double ExitDeadzone = .4;
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(350);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(95);
    private readonly Action<FluentKey, bool> _dispatch;
    private readonly TimeProvider _clock;
    private bool _enabled, _armed, _dispatching;
    private GamepadButton _buttons;
    private FluentKey? _direction;
    private long _last;
    private bool _repeating;

    public GamepadNavigator(Action<FluentKey, bool> dispatch, TimeProvider? clock = null)
    {
        _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Disabled by default. Disabling never reads the provider and clears all held input.</summary>
    public bool Enabled
    {
        get => _enabled;
        set { if (_enabled != value) { _enabled = value; Reset(); } }
    }

    /// <summary>Require neutral input after enabling, deactivation, or a controller change.</summary>
    public void Reset()
    {
        _armed = _repeating = false;
        _buttons = GamepadButton.None;
        _direction = null;
        _last = 0;
    }

    /// <summary>Poll an enabled provider once; disconnection clears held edges and repeat.</summary>
    public bool Poll(IGamepadSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!_enabled) return false;
        if (!source.TryRead(out var state)) { Reset(); return false; }
        Update(state);
        return true;
    }

    /// <summary>Consume one snapshot. A hitch skips missed repeats, never drains a backlog of actions.</summary>
    public void Update(GamepadState state)
    {
        if (!_enabled || _dispatching) return;
        var nextDirection = Direction(state);
        if (!_armed)
        {
            _armed = state.Buttons == GamepadButton.None &&
                Math.Abs(Axis(state.X)) < ExitDeadzone && Math.Abs(Axis(state.Y)) < ExitDeadzone;
            return;
        }

        var pressed = state.Buttons & ~_buttons;
        _buttons = state.Buttons;
        bool blocked = (_buttons & (GamepadButton.Accept | GamepadButton.Back)) != 0;
        if (blocked)
        {
            _direction = null;
            _repeating = false;
            if ((pressed & GamepadButton.Back) != 0) Dispatch(FluentKey.Escape, false);
            else if ((pressed & GamepadButton.Accept) != 0 && (_buttons & GamepadButton.Back) == 0)
                Dispatch(FluentKey.Enter, false);
            return;
        }

        if (nextDirection is null)
        {
            _direction = null;
            _repeating = false;
            return;
        }

        var now = _clock.GetTimestamp();
        if (nextDirection != _direction)
        {
            _direction = nextDirection;
            _last = now;
            _repeating = false;
            Dispatch(nextDirection.Value, false);
        }
        else if (_clock.GetElapsedTime(_last, now) >= (_repeating ? Interval : Delay))
        {
            _last = now;
            _repeating = true;
            Dispatch(nextDirection.Value, true);
        }
    }

    private FluentKey? Direction(GamepadState state)
    {
        const GamepadButton dpad = GamepadButton.Up | GamepadButton.Down | GamepadButton.Left | GamepadButton.Right;
        var b = state.Buttons;
        if ((b & dpad) != 0)
        {
            int h = ((b & GamepadButton.Right) != 0 ? 1 : 0) - ((b & GamepadButton.Left) != 0 ? 1 : 0);
            int v = ((b & GamepadButton.Up) != 0 ? 1 : 0) - ((b & GamepadButton.Down) != 0 ? 1 : 0);
            return v != 0 ? (v > 0 ? FluentKey.Up : FluentKey.Down) :
                h != 0 ? (h > 0 ? FluentKey.Right : FluentKey.Left) : null;
        }

        double x = Axis(state.X), y = Axis(state.Y);
        // Hold the previously selected axis through small jitter. A clear new
        // dominant direction wins, otherwise repeats share one hysteresis band.
        double dx = Math.Abs(x), dy = Math.Abs(y);
        const double crossover = .12;
        if (_direction is FluentKey.Left or FluentKey.Right && dx + crossover >= dy &&
            (_direction == FluentKey.Left ? x <= -ExitDeadzone : x >= ExitDeadzone)) return _direction;
        if (_direction is FluentKey.Up or FluentKey.Down && dy + crossover >= dx &&
            (_direction == FluentKey.Down ? y <= -ExitDeadzone : y >= ExitDeadzone)) return _direction;
        if (dx < EnterDeadzone && dy < EnterDeadzone) return null;
        return dy >= dx ? (y > 0 ? FluentKey.Up : FluentKey.Down) :
            (x > 0 ? FluentKey.Right : FluentKey.Left);
    }

    private static double Axis(double value) => double.IsFinite(value) ? Math.Clamp(value,-1,1) : 0;

    private void Dispatch(FluentKey key, bool repeat)
    {
        _dispatching = true;
        try { _dispatch(key, repeat); }
        finally { _dispatching = false; }
    }
}
