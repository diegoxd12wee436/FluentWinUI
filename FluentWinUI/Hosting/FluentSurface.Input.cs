using FluentWinUI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;
using System.Runtime.InteropServices;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private uint? _activePointer;
    private readonly Dictionary<CursorKind, nint> _systemCursors = [];
    private nint _appliedCursor;
    private nint _previousCursor;
    private nint _cursorWindow;
    private CursorWindowProc? _cursorWindowProc;

    private void ApplyPointerCursor(CursorKind? kind)
    {
        if (kind is not { } cursor)
        {
            if (_appliedCursor != 0 && GetCursor() == _appliedCursor)
                SetCursor(_previousCursor);
            _appliedCursor = 0;
            _previousCursor = 0;
            return;
        }

        if (!_systemCursors.TryGetValue(cursor, out var native))
        {
            int resourceId = cursor switch
            {
                CursorKind.Arrow => 32512,       // IDC_ARROW
                CursorKind.Hand => 32649,        // IDC_HAND
                CursorKind.IBeam => 32513,       // IDC_IBEAM
                CursorKind.Crosshair => 32515,   // IDC_CROSS
                CursorKind.ResizeEW => 32644,    // IDC_SIZEWE
                CursorKind.ResizeNS => 32645,    // IDC_SIZENS
                CursorKind.ResizeNE_SW => 32643, // IDC_SIZENESW
                CursorKind.ResizeNW_SE => 32642, // IDC_SIZENWSE
                CursorKind.Move => 32646,        // IDC_SIZEALL
                CursorKind.Wait => 32514,        // IDC_WAIT
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            native = LoadCursor(0, resourceId);
            if (native == 0)
                return;
            _systemCursors.Add(cursor, native);
        }

        ObserveCursorWindow();
        nint previous = SetCursor(native);
        if (_appliedCursor == 0 || previous != _appliedCursor)
            _previousCursor = previous == 0 ? LoadCursor(0, 32512) : previous;
        _appliedCursor = native;
    }

    private void ObserveCursorWindow()
    {
        if (_cursorWindow != 0 || XamlRoot?.ContentIslandEnvironment?.AppWindowId is not { } id ||
            !GetCursorPos(out var position))
            return;

        // WinUI owns the child HWND under the pointer even when the scene handles all its hit testing.
        nint top = Microsoft.UI.Win32Interop.GetWindowFromWindowId(id);
        nint window = WindowFromPoint(position);
        if (top == 0 || window == 0 || (window != top && !IsChild(top, window)))
            return;

        _cursorWindowProc ??= ProcessCursorWindowMessage;
        if (SetWindowSubclass(window, _cursorWindowProc, 1, 0))
            _cursorWindow = window;
    }

    private void StopObservingCursorWindow()
    {
        if (_cursorWindow != 0)
            RemoveWindowSubclass(_cursorWindow, _cursorWindowProc!, 1);
        _cursorWindow = 0;
    }

    private nint ProcessCursorWindowMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        const uint setCursorMessage = 0x20;
        const uint destroyMessage = 0x82;
        const int clientArea = 1;
        if (message == setCursorMessage && (lParam.ToInt64() & 0xffff) == clientArea && _appliedCursor != 0)
        {
            SetCursor(_appliedCursor);
            return 1;
        }
        if (message == destroyMessage)
            StopObservingCursorWindow();
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private delegate nint CursorWindowProc(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint { public int X, Y; }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", EntryPoint = "LoadCursorW", ExactSpelling = true)]
    private static extern nint LoadCursor(nint instance, nint resourceId);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetCursor(nint cursor);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetCursor();

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out CursorPoint point);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint WindowFromPoint(CursorPoint point);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsChild(nint parent, nint window);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, CursorWindowProc proc, nuint id, nuint data);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, CursorWindowProc proc, nuint id);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    private void RegisterPointerHandlers()
    {
        PointerEntered += MovePointer;
        PointerMoved += MovePointer;
        PointerExited += LeavePointer;
        PointerPressed += PressPointer;
        PointerReleased += ReleasePointer;
        PointerCanceled += CancelPointer;
        PointerCaptureLost += CancelPointer;
        PointerWheelChanged += ScrollWheel;
    }

    private void MovePointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer is uint active && active != e.Pointer.PointerId)
            return;

        var point = e.GetCurrentPoint(this);
        if (_activePointer is not null && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased)
        {
            CompletePointer(e, point);
            return;
        }

        if (UpdateScrollGesture(e, (float)point.Position.X, (float)point.Position.Y))
            return;

        ArrangeScene();
        if (_scene.MovePointer((float)point.Position.X, (float)point.Position.Y,
            supportsTooltips: e.Pointer.PointerDeviceType != PointerDeviceType.Touch))
            RequestFrame();
        if (_scene.PointerCursor is { } cursor && e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
            ApplyPointerCursor(cursor);
    }

    private void LeavePointer(object sender, PointerRoutedEventArgs e)
    {
        if ((_activePointer is null || _activePointer == e.Pointer.PointerId) && _scene.LeavePointer())
            RequestFrame();
    }

    private void PressPointer(object sender, PointerRoutedEventArgs e)
    {
        if (IsEditorSource(e.OriginalSource))
        {
            _scene.DismissTooltip();
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (_activePointer is not null || (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed))
        {
            return;
        }

        ArrangeScene();
        if (BeginScrollGesture(e, point))
            return;

        var previous = _scene.Hovered;
        if (!_scene.PressPointer((float)point.Position.X, (float)point.Position.Y))
        {
            if (previous != _scene.Hovered)
                RequestFrame();
            return;
        }

        if (_scene.Focused is not null)
            Focus(Microsoft.UI.Xaml.FocusState.Pointer);
        if (CapturePointer(e.Pointer))
        {
            _activePointer = e.Pointer.PointerId;
            e.Handled = true;
        }
        else
        {
            _scene.CancelPointer();
        }

        RequestFrame();
    }

    private void ReleasePointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer != e.Pointer.PointerId)
            return;
        var point = e.GetCurrentPoint(this);
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased)
        {
            CancelPointer(sender, e);
            return;
        }

        CompletePointer(e, point);
    }

    private void CompletePointer(PointerRoutedEventArgs e, PointerPoint point)
    {
        ArrangeScene();
        var position = point.Position;
        var click = _scrollGesture is { Dragging: true }
            ? null
            : _scene.ReleasePointer((float)position.X, (float)position.Y);
        _scrollGesture = null;
        _activePointer = null;
        ReleasePointerCapture(e.Pointer);
        e.Handled = true;
        RequestFrame();
        click?.Invoke();
    }

    private void CancelPointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer != e.Pointer.PointerId)
            return;

        _activePointer = null;
        _scrollGesture = null;
        if (_scene.CancelPointer())
            RequestFrame();
    }
}
