using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private void DrawControl(SKCanvas canvas, SKRect rect, RenderNode node, RenderScene scene, ref SKRect label)
    {
        if (scene.GetRipple(node) is { } ripple && node.RippleColor is { } color)
        {
            canvas.Save();
            _roundedClip.SetRect(rect, node.Style.Radius, node.Style.Radius);
            canvas.ClipRoundRect(_roundedClip, SKClipOperation.Intersect, antialias: true);
            _paint.Color = ToSkia(color).WithAlpha((byte)(color.Alpha * (1 - ripple.Progress)));
            canvas.DrawCircle(ripple.X, ripple.Y, MathF.Sqrt(rect.Width * rect.Width + rect.Height * rect.Height) *
                ripple.Progress, _paint);
            canvas.Restore();
        }

        if (node.Control is { Kind: ControlKind.Toggle } toggle)
        {
            var (width, height, radius, inset, outlined) = toggle.Variant switch
            {
                ToggleVariant.Compact => (31f, 16f, 8f, 2f, false),
                ToggleVariant.Pill => (52f, 24f, 12f, 3f, false),
                ToggleVariant.Square => (42f, 20f, 3f, 3f, false),
                ToggleVariant.Outline => (43f, 20f, 10f, 4f, true),
                ToggleVariant.Soft => (48f, 22f, 8f, 5f, false),
                ToggleVariant.Bold => (51f, 27f, 13f, 2f, false),
                ToggleVariant.Minimal => (34f, 12f, 6f, 1f, true),
                ToggleVariant.Segmented => (50f, 20f, 5f, 2f, true),
                ToggleVariant.Contrast => (48f, 25f, 12f, 4f, true),
                _ => (44f, 22f, 11f, 3f, false)
            };
            var appearance = toggle.ToggleAppearance;
            width = MathF.Min(appearance.Width ?? width, rect.Width - 16);
            height = MathF.Min(appearance.Height ?? height, rect.Height - 6);
            radius = appearance.Radius ?? radius;
            inset = appearance.ThumbInset ?? inset;
            if (appearance.Height is not null && inset * 2 >= height)
                inset = MathF.Max(0, height / 2 - .5f);
            if (width <= height || height <= inset * 2)
                return;
            var track = SKRect.Create(rect.Right - width - 9, rect.MidY - height / 2, width, height);
            float t = scene.GetTogglePosition(node);
            var trackColor = t > .5f
                ? ToSkia(appearance.On ?? new UiColor(86, 193, 227))
                : ToSkia(appearance.Off ?? new UiColor(62, 78, 98));
            DrawFill(canvas, track, radius, trackColor);
            if (outlined)
                DrawBorder(canvas, track, radius, new ElementBorder(new UiColor(220, 240, 252), 1));
            float knob = height - inset * 2;
            var thumb = SKRect.Create(track.Left + inset + (width - height) * t, track.Top + inset, knob, knob);
            DrawFill(canvas, thumb, MathF.Min(knob / 2, radius), ToSkia(appearance.Thumb ?? new UiColor(255, 255, 255)));
            label.Right = track.Left - 6;
        }
        else if (node.Control is { Kind: ControlKind.Slider } slider && rect.Width > 24)
        {
            float y = node.Text.Length == 0 ? rect.MidY : rect.Bottom - 11;
            var track = SKRect.Create(rect.Left + 12, y - 2, rect.Width - 24, 4);
            float width = (float)((slider.Value - slider.Minimum) / (slider.Maximum - slider.Minimum)) * track.Width;
            DrawFill(canvas, track, 2, new SKColor(73, 100, 126));
            DrawFill(canvas, SKRect.Create(track.Left, track.Top, width, 4), 2, new SKColor(86, 193, 227));
            _paint.Color = SKColors.White;
            canvas.DrawCircle(track.Left + width, y, 6, _paint);
            label.Bottom = y - 6;
        }
    }
}
