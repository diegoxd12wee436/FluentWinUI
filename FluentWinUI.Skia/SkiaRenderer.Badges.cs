using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private static readonly TextStyle BadgeTypography = new() { Size = 11, Weight = TextWeight.SemiBold };
    private readonly Stack<PendingBadge> _badges = new();
    // There is at most one visible focused node in a scene.
    private PendingFocus? _pendingFocus;

    private void DrawTrailingDecorations(SKCanvas canvas, RenderScene scene, int index, ref int nextScrollbar,
        ref float inheritedOpacity, PaintSection section = default)
    {
        var scrollbars = scene.PaintedScrollbars;
        while (true)
        {
            bool hasScrollbar = nextScrollbar < scrollbars.Length && scrollbars[nextScrollbar].PaintAfterBoxIndex == index;
            // Paint the deepest owner first so its opacity layer is still active.
            if (_pendingFocus is { } focus && focus.End == index &&
                (!hasScrollbar || focus.Owner >= scrollbars[nextScrollbar].OwnerBoxIndex) &&
                (!_badges.TryPeek(out var nextBadge) || nextBadge.End != index || focus.Owner >= nextBadge.Owner))
            {
                RestoreOpacityLayers(canvas, index, focus.Owner, ref inheritedOpacity);
                CompleteFocus(canvas, scene, index);
                continue;
            }
            if (_badges.TryPeek(out var badge) && badge.End == index &&
                (!hasScrollbar || badge.Owner > scrollbars[nextScrollbar].OwnerBoxIndex))
            {
                _badges.Pop();
                RestoreOpacityLayers(canvas, index, badge.Owner, ref inheritedOpacity);
                DrawBadge(canvas, scene.PaintedBox(badge.Owner), scene.Palette, badge);
                continue;
            }
            if (!hasScrollbar)
                break;

            var viewport = scrollbars[nextScrollbar++];
            RestoreOpacityLayers(canvas, index, viewport.OwnerBoxIndex, ref inheritedOpacity);
            if (!section.Includes(viewport.OwnerBoxIndex)) continue;
            var owner = scene.PaintedBox(viewport.OwnerBoxIndex);
            if (!owner.IsHidden && owner.EffectiveOpacity > 0 && inheritedOpacity > 0 && scene.IsAvailable(viewport.Node))
            {
                if (owner.Node.Geometry is not { } plane) DrawScrollbar(canvas, viewport);
                else
                {
                    int save = canvas.Save();
                    try { ApplyPlane(canvas, plane); DrawScrollbar(canvas, viewport); }
                    finally { canvas.RestoreToCount(save); }
                }
            }
        }
    }

    private void DrawBadge(SKCanvas canvas, in LayoutBox box, FluentPalette palette, PendingBadge badge)
    {
        using var run = GetTextRun(box.Node.BadgeText!, BadgeTypography);
        float height = Math.Max(18, run.Measurement.Height + 4);
        float width = Math.Max(height, run.Measurement.Width + 10);
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.Right + 5 - width, bounds.Y - 5, width, height);

        int saved = canvas.Save();
        try
        {
            ApplyClipAndTransform(canvas, box, badge.Transform);
            if (badge.Scale != 1)
                canvas.Scale(badge.Scale, badge.Scale, bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

            DrawFill(canvas, rect, height / 2, ToSkia(palette[ThemeColor.AccentButton]));
            _paint.Color = ToSkia(palette[ThemeColor.OnAccent]);
            float baseline = rect.Top + (height - run.Measurement.Height) / 2 + run.Baseline;
            foreach (var line in run.Lines ?? [])
            {
                if (line.Blob is not null)
                    canvas.DrawText(line.Blob, rect.MidX - line.Width / 2, baseline, _paint);
                baseline += run.LineHeight;
            }
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    // Paint only after the owner's subtree, not on top of later siblings or popups.
    private void CompleteFocus(SKCanvas canvas, RenderScene scene, int index)
    {
        if (_pendingFocus is not { } focus || focus.End != index) return;
        _pendingFocus = null;
        var box = scene.PaintedBox(focus.Owner);
        var b = box.Bounds;
        var rect = SKRect.Create(b.X, b.Y, b.Width, b.Height);
        int saved = canvas.Save();
        try
        {
            ApplyClipAndTransform(canvas, box, focus.Transform);
            if (focus.Scale != 1)
                canvas.Scale(focus.Scale, focus.Scale, rect.MidX, rect.MidY);
            DrawFocus(canvas, rect, focus.Style, scene.Palette);
        }
        finally { canvas.RestoreToCount(saved); }
    }

    private void DrawFocus(SKCanvas canvas, SKRect rect, ElementStyle style, FluentPalette palette)
    {
        var corners = style.Corners;
        if (style.Border is { IsVisible: true, Gradient.Kind: GradientKind.Conic } border)
        {
            // Leave a DIP between decoration and focus when there is room for both.
            float inset = Math.Clamp(border.Width + 1, 0, Math.Max(0, Math.Min(rect.Width, rect.Height) / 2 - 2));
            corners = InsetCorners(rect, corners, inset);
            rect.Inflate(-inset, -inset);
        }
        DrawBorder(canvas, rect, corners, new ElementBorder(style.FocusColor ?? palette[ThemeColor.Focus], 2));
    }

    private readonly record struct PendingFocus(int Owner, int End, ElementTransform Transform, float Scale, ElementStyle Style);
    private readonly record struct PendingBadge(int Owner, int End, ElementTransform Transform, float Scale);
}
