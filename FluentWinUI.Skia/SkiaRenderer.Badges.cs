using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private static readonly TextStyle BadgeTypography = new() { Size = 11, Weight = TextWeight.SemiBold };
    private readonly Stack<PendingBadge> _badges = new();

    private void DrawTrailingDecorations(SKCanvas canvas, RenderScene scene, int index, ref int nextScrollbar,
        ref float inheritedOpacity)
    {
        var boxes = scene.Boxes;
        var scrollbars = scene.PaintedScrollbars;
        while (true)
        {
            bool hasScrollbar = nextScrollbar < scrollbars.Length && scrollbars[nextScrollbar].PaintAfterBoxIndex == index;
            // Paint the deepest owner first so its opacity layer is still active.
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
        var run = GetTextRun(box.Node.BadgeText!, BadgeTypography);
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

    private readonly record struct PendingBadge(int Owner, int End, ElementTransform Transform, float Scale);
}
