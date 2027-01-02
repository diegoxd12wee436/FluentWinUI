using System.Runtime.CompilerServices;
using FluentWinUI.Core;
using SkiaSharp;

[assembly: InternalsVisibleTo("FluentWinUI.Presets")]

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    internal readonly record struct CaptureSlot(int First, int End, SKRect Rect, int Width, int Height, long Version);

    // The source can be the live arranged WinUI scene (including scroll and text edits).
    // Refuse unsupported captures rather than substituting a different-looking node.
    internal static string? FindShared(RenderScene scene, string id, float width, float height, float scale,
        out CaptureSlot slot)
    {
        slot = default;
        if (scene.HasCompositingGroups) return "shared-compositing-group";
        if (scene.IsPopupOpen || scene.IsTooltipOpen || !scene.ProjectedOrder.IsEmpty) return "shared-layer-order";
        var boxes = scene.Boxes;
        if (boxes.Length > 4096) return "shared-command-budget";
        int match = -1;
        for (int i = 0; i < boxes.Length; i++)
        {
            ref readonly var box = ref boxes[i];
            if (!box.IsHidden && box.Node.Particles != null) return "shared-procedural";
            if (!box.IsHidden && box.Node.TextBox != null) return "native-editor-or-surface";
            // A recorded background has no readable surface; backdrop sampling elsewhere on
            // the page would silently degrade to a different appearance during the flight.
            if (!box.IsHidden && box.Node.Style.Backdrop.HasBlur) return "shared-backdrop";
            if (!StringComparer.Ordinal.Equals(box.Node.Id, id)) continue;
            if (match >= 0) return "shared-duplicate-id";
            match = i;
        }
        if (match < 0) return "shared-missing-id";
        var root = boxes[match];
        if (root.IsHidden || root.EffectiveOpacity <= 0 || !root.Node.IsPlaneVisible) return "shared-hidden";
        if (root.Bounds.Width <= 0 || root.Bounds.Height <= 0) return "shared-hidden";
        // Ancestor opacity/group effects cannot be split across two independent recordings.
        for (int i = 0; i < match; i++)
            if (boxes[i].LastDescendantIndex >= match &&
                (boxes[i].LayerOpacity != 1 || boxes[i].Node.Paint is { Opacity: not null } or { OpacityMotion: not null }))
                return "shared-ancestor-effect";

        var viewport = SKRect.Create(width, height);
        var union = SKRect.Empty;
        for (int i = match; i <= root.LastDescendantIndex; i++)
        {
            ref readonly var box = ref boxes[i];
            if (box.IsHidden) continue;
            var node = box.Node;
            if (node.HasProjection || node.Paint?.ChangesGeometry == true || !node.Transform.IsIdentity ||
                node.BadgeText != null) return "shared-unsupported-effect";
            var style = node.Style;
            var state = scene.GetVisualState(node);
            if (style.InteractionScale(state) != 1 || (style.HoverElevation > 0 && state.Hover > 0))
                return "shared-interaction-transform";
            var bounds = PaintBounds(RectOf(box.Bounds), style);
            if (box.ClipBounds is { } clip) bounds = SKRect.Intersect(bounds, RectOf(clip));
            bounds = SKRect.Intersect(bounds, viewport);
            if (!bounds.IsEmpty) union = union.IsEmpty ? bounds : SKRect.Union(union, bounds);
        }
        if (union.IsEmpty) return "shared-hidden";
        // Align the capture on device pixels, then keep its actual DIP bounds for replay.
        double l = Math.Floor(union.Left * (double)scale), t = Math.Floor(union.Top * (double)scale);
        double r = Math.Ceiling(union.Right * (double)scale), b = Math.Ceiling(union.Bottom * (double)scale);
        double w = r-l, h = b-t;
        if (!double.IsFinite(w+h) || w <= 0 || h <= 0 || w > 8192 || h > 8192 || w*h > 1_048_576)
            return "shared-element-budget";
        slot = new(match, root.LastDescendantIndex,
            new((float)(l/scale),(float)(t/scale),(float)(r/scale),(float)(b/scale)),(int)w,(int)h,scene.LayoutVersion);
        return null;
    }

    internal SKImage? SharedPixels(RenderScene scene, CaptureSlot slot, float scale)
    {
        if (scene.LayoutVersion != slot.Version) return null;
        using var surface = SKSurface.Create(new SKImageInfo(slot.Width,slot.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
        if (surface == null) return null;
        var canvas=surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        canvas.Translate(-slot.Rect.Left,-slot.Rect.Top);
        DrawCore(canvas, scene, null, new(slot.First,slot.End,false,true));
        return scene.LayoutVersion == slot.Version ? surface.Snapshot() : null;
    }

    // Store the rest of the destination as drawing commands, not a full-window bitmap.
    // No page factories, text shaping or scene callbacks run while the animation replays.
    internal SKPicture? SharedBackground(RenderScene scene, CaptureSlot slot, float width, float height, float scale)
    {
        if (scene.LayoutVersion != slot.Version) return null;
        using var recorder=new SKPictureRecorder();
        var canvas=recorder.BeginRecording(SKRect.Create(width*scale,height*scale));
        canvas.Scale(scale);
        DrawCore(canvas, scene, null, new(slot.First,slot.End,true,true));
        var picture = recorder.EndRecording();
        if (scene.LayoutVersion == slot.Version && picture.ApproximateBytesUsed <= 4 * 1024 * 1024)
            return picture;
        picture.Dispose();
        return null;
    }
}
