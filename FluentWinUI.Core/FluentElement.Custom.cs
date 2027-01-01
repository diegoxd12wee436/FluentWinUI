using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("FluentWinUI.Skia")]
[assembly: InternalsVisibleTo("FluentWinUI")]
[assembly: InternalsVisibleTo("FluentWinUI.Hosting.WinUI")]

namespace FluentWinUI.Core;

// Only drawings owned by the renderer can promise bounded, versioned replay.
internal interface IVersionedDrawing
{
    long Revision { get; }
}

/// <summary>A point in element-local DIPs and the current size of the element.</summary>
public readonly record struct ElementPointerPosition(float X, float Y, float Width, float Height);

public enum ElementPointerEventKind { Entered, Moved, Exited, Pressed, Released, Canceled }

/// <summary>System pointer shapes for a rendered element.</summary>
public enum CursorKind { Arrow, Hand, IBeam, Crosshair, ResizeEW, ResizeNS, ResizeNE_SW, ResizeNW_SE, Move, Wait }

/// <summary>A pointer event. IsOver indicates whether this element is the topmost hit.</summary>
public readonly record struct ElementPointerEvent(
    ElementPointerEventKind Kind, ElementPointerPosition Position, bool IsOver)
{
    /// <summary>Horizontal position in scene coordinates, independent of element movement.</summary>
    public float SceneX { get; internal init; }

    /// <summary>Vertical position in scene coordinates, independent of element movement.</summary>
    public float SceneY { get; internal init; }
}

public partial class FluentElement
{
    private Func<ElementPointerPosition, bool>? _containsPoint;
    private Action<ElementPointerEvent>? _pointerHandler;
    private CursorKind? _cursor;
    internal Delegate? Drawing { get; set; }

    /// <summary>
    /// Restricts the pointer target to a custom shape within the element's bounds and ancestor clips.
    /// The predicate can run during layout and should only inspect geometry or state.
    /// </summary>
    public FluentElement HitTest(Func<ElementPointerPosition, bool> containsPoint)
    {
        ArgumentNullException.ThrowIfNull(containsPoint);
        _containsPoint = containsPoint;
        return this;
    }

    /// <summary>
    /// Handles pointer events in local DIPs. After a press, moves and the release follow the
    /// pressed element outside its bounds. Capture loss sends Canceled. The host redraws on input.
    /// </summary>
    public FluentElement OnPointer(Action<ElementPointerEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _pointerHandler = handler;
        return this;
    }

    /// <summary>Sets the cursor over this element. Pass null to restore the host default.</summary>
    public FluentElement Cursor(CursorKind? kind)
    {
        if (kind is { } value && !Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(kind));

        _cursor = kind;
        return this;
    }
}
