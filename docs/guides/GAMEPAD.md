# Gamepad (opt-in)

A project that does not use a controller should not reference either gamepad project. Core, Skia, and the WinUI hosting project have no reference back to gamepad support. The host merely exposes the same semantic key navigation used by keyboards.

For a Windows app, explicitly add the project reference to `FluentWinUI.Gamepad.WinUI` and import `FluentWinUI.Gamepad`. No package has been published.

```csharp
using FluentWinUI.Gamepad;

// In the app before Activate():
var window = new FluentWindow();
// Mount ordinary Fluent buttons, controls and menus here.
var gamepad = window.UseGamepad();
window.Activate();

// Close the window to release the adapter automatically,
// or call gamepad.Dispose() on the UI thread to turn it off.
```

A standard WinUI Window with a hosted Fluent scene can also opt in before activation:

```csharp
var gamepad = myFluentHost.UseGamepad(myWindow);
```

Only one target per native window is allowed. For an embedded host, give its Fluent surface focus to direct the controller there. Native dialogs and other native controls retain their keyboard focus; we do not send a key globally. Unloading the embedded host also disposes its adapter.

- D-pad or left thumbstick: directional focus, including standard controls' slider/radio/tab behavior.
- A: Enter/confirm once per press. If there is no Fluent focus yet, the first input selects rather than activating a control.
- B: Escape/dismiss (existing modal precedence and restoration). It does not repeat.
- Analog threshold .55 to engage; .40 to release, with a small diagonal hysteresis. D-pad wins over stick. Initial repeat delay 350ms, subsequent interval 95ms. No backlog after a hitch.
- A new controller, reconnection, and a new window activation must see neutral buttons and stick before responding.
- The WinRT adapter uses Windows.Gaming.Input. It subscribes to connection events only while its native window is active. It creates a 16ms DispatcherQueue timer only if a controller is present and no other adapter owns the native key filter. The timer, filter and native-event subscriptions are released on deactivation/disposal; inactivity sends no controller work to the render loop. This does not alter render profile, GPU mode, or frame pacing.
- There is no global hotkey, OS keyboard injection, extra third-party input library, or virtual gamepad installation.

For another provider/platform, reference only `FluentWinUI.Gamepad`. Its `GamepadNavigator` is a deterministic C# state machine. Implement `IGamepadSource.TryRead`, set `navigator.Enabled = true` explicitly, and call `navigator.Poll(source)` only when appropriate. The callback receives the semantic `FluentKey` and repeat flag. A false read resets input. Setting Enabled to false prevents provider reads. Call `Reset()` when switching controller. Do not create the adapter unless needed.

## Verification

`dotnet run -c Release --project tests/FluentWinUI.Gamepad.Tests` tests actual Core navigation with a fake source/clock: modal focus, disabled controls, one-shot buttons, deadzone/repeat, reconnect, reentrancy, and neutral managed allocations.

`dotnet run -c Release --project tests/FluentWinUI.Gamepad.OptOut` runs normal Core navigation without a gamepad reference and checks loaded assemblies/output.

The WinUI adapter can be compiled against the existing Microsoft Windows App SDK and WinRT references. Physical gamepad input, per-vendor quirks, WinUI event order and activation/deactivation on a real Windows window still need a device smoke test. No claim is made about whole-process RAM or physical Xbox responsiveness.
