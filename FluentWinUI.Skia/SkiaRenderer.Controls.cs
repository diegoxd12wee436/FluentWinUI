using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private void DrawControl(SKCanvas canvas, SKRect rect, RenderNode node, RenderScene scene, TimeSpan elapsed, ref SKRect label)
    {
        if (scene.GetRipple(node) is { } ripple && node.RippleColor is { } color)
        {
            canvas.Save();
            ClipOutline(canvas, rect, node.Style.Corners);
            _paint.Color = ToSkia(color).WithAlpha((byte)(color.Alpha * (1 - ripple.Progress)));
            canvas.DrawCircle(ripple.X, ripple.Y, MathF.Sqrt(rect.Width * rect.Width + rect.Height * rect.Height) *
                ripple.Progress, _paint);
            canvas.Restore();
        }

        if (node.Control is { IsProgressIndicator: true } progress)
        {
            DrawProgress(canvas, rect, progress, scene.Palette, elapsed);
            label = SKRect.Empty;
        }
        else if (node.Control is { Kind: ControlKind.Toggle } toggle)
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
            bool isOn = t > .5f;
            var palette = scene.Palette;
            var trackColor = isOn ? appearance.On ?? palette[ThemeColor.AccentButton]
                : appearance.Off ?? palette[ThemeColor.SecondaryText];
            DrawFill(canvas, track, radius, ToSkia(trackColor));
            if (outlined)
                DrawBorder(canvas, track, radius, new ElementBorder(palette[ThemeColor.Border], 1));
            float knob = height - inset * 2;
            var thumb = SKRect.Create(track.Left + inset + (width - height) * t, track.Top + inset, knob, knob);
            var thumbColor = appearance.Thumb ?? (appearance.On is not null ? new UiColor(255, 255, 255)
                : palette[isOn ? ThemeColor.OnAccent : ThemeColor.SurfaceRaised]);
            DrawFill(canvas, thumb, MathF.Min(knob / 2, radius), ToSkia(thumbColor));
            label.Right = track.Left - 6;
        }
        else if (node.Control is { Kind: ControlKind.Checkbox or ControlKind.Radio } choice)
        {
            DrawChoiceIndicator(canvas, rect, choice, node.Text.Length > 0 || node.Style.Icon is not null,
                scene.Palette, ref label);
        }
        else if (node.Control is { Kind: ControlKind.Tab, Value: 1 } && rect.Width > 12 && rect.Height >= 4)
        {
            var indicator = SKRect.Create(rect.Left + 6, rect.Bottom - 3, rect.Width - 12, 3);
            DrawFill(canvas, indicator, 1.5f, ToSkia(scene.Palette[ThemeColor.AccentButton]));
        }
        else if (node.Control?.Kind == ControlKind.Dropdown && rect.Width > 28 && rect.Height > 14)
        {
            float x = rect.Right - 15;
            float y = rect.MidY;
            float direction = scene.IsDropdownOpen(node) ? -1 : 1;
            _paint.Color = ToSkia(node.Style.ResolveColors(scene.Palette).Foreground);
            _paint.StrokeWidth = 1.5f;
            _paint.StrokeCap = SKStrokeCap.Round;
            var tip = new SKPoint(x, y + 2.5f * direction);
            canvas.DrawLine(new SKPoint(x - 5, y - 2.5f * direction), tip, _paint);
            canvas.DrawLine(tip, new SKPoint(x + 5, y - 2.5f * direction), _paint);
            _paint.StrokeWidth = 1;
            _paint.StrokeCap = SKStrokeCap.Butt;
            label.Right = Math.Min(label.Right, rect.Right - 26);
        }
        else if (node.Control is { Kind: ControlKind.Slider } slider && rect.Width > 24)
        {
            float y = node.Text.Length == 0 ? rect.MidY : rect.Bottom - 11;
            var track = SKRect.Create(rect.Left + 12, y - 2, rect.Width - 24, 4);
            float width = (float)((slider.Value - slider.Minimum) / (slider.Maximum - slider.Minimum)) * track.Width;
            var palette = scene.Palette;
            DrawFill(canvas, track, 2, ToSkia(palette[ThemeColor.SecondaryText]));
            DrawFill(canvas, SKRect.Create(track.Left, track.Top, width, 4), 2, ToSkia(palette[ThemeColor.AccentButton]));
            _paint.Color = ToSkia(palette[ThemeColor.Text]);
            canvas.DrawCircle(track.Left + width, y, 6, _paint);
            label.Bottom = y - 6;
        }
    }

    private void DrawProgress(SKCanvas canvas, SKRect rect, ElementControl progress, FluentPalette palette, TimeSpan elapsed)
    {
        var track = ToSkia(palette[ThemeColor.Border]);
        var accent = ToSkia(palette[ThemeColor.AccentButton]);
        double? fraction = progress.ProgressValue;
        float phase = (float)(elapsed.TotalMilliseconds % 1200 / 1200);
        if (progress.Kind == ControlKind.ProgressBar)
        {
            DrawFill(canvas, rect, rect.Height / 2, track);
            float width = rect.Width * (float)(fraction ?? .3);
            float start = fraction is null ? (rect.Width - width) * (1 - Math.Abs(2 * phase - 1)) : 0;
            if (width > 0)
                DrawFill(canvas, SKRect.Create(rect.Left + start, rect.Top, width, rect.Height), rect.Height / 2, accent);
            return;
        }

        float size = Math.Min(rect.Width, rect.Height);
        if (size <= 0)
            return;
        float stroke = Math.Min(4, size / 5);
        float diameter = size - stroke;
        var circle = SKRect.Create(rect.MidX - diameter / 2, rect.MidY - diameter / 2, diameter, diameter);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.Color = track;
        canvas.DrawOval(circle, _paint);
        float sweep = (float)(fraction ?? .28) * 360;
        if (sweep > 0)
        {
            _paint.Color = accent;
            if (sweep >= 360)
                canvas.DrawOval(circle, _paint);
            else
                canvas.DrawArc(circle, -90 + (fraction is null ? 360 * phase : 0), sweep, false, _paint);
        }
        _paint.Style = SKPaintStyle.Fill;
        _paint.StrokeWidth = 1;
        _paint.StrokeCap = SKStrokeCap.Butt;
    }

    private void DrawChoiceIndicator(SKCanvas canvas, SKRect rect, ElementControl control, bool hasLabel,
        FluentPalette palette, ref SKRect label)
    {
        float size = Math.Min(18, Math.Min(rect.Width, rect.Height) - 6);
        if (size <= 0)
            return;

        float left = hasLabel ? rect.Left + Math.Min(12, (rect.Width - size) / 2) : rect.MidX - size / 2;
        var mark = SKRect.Create(left, rect.MidY - size / 2, size, size);
        if (hasLabel)
            label.Left = Math.Max(label.Left, mark.Right + 4);

        bool? isChecked = control.IsChecked;
        if (control.Kind == ControlKind.Radio)
        {
            bool selected = isChecked == true;
            var color = palette[selected ? ThemeColor.AccentButton : ThemeColor.SecondaryText];
            DrawFill(canvas, mark, size / 2, ToSkia(palette[ThemeColor.SurfaceRaised]));
            DrawBorder(canvas, mark, size / 2, new ElementBorder(color, selected ? 2 : 1));
            if (selected)
            {
                _paint.Color = ToSkia(color);
                canvas.DrawCircle(mark.MidX, mark.MidY, size / 4, _paint);
            }
            return;
        }

        bool active = isChecked != false;
        DrawFill(canvas, mark, 3, ToSkia(palette[active ? ThemeColor.AccentButton : ThemeColor.SurfaceRaised]));
        if (!active)
            DrawBorder(canvas, mark, 3, new ElementBorder(palette[ThemeColor.SecondaryText], 1));
        else if (isChecked is null)
            DrawFill(canvas, SKRect.Create(mark.Left + size * .24f, mark.MidY - size * .06f, size * .52f, size * .12f),
                1, ToSkia(palette[ThemeColor.OnAccent]));
        else
        {
            _paint.Color = ToSkia(palette[ThemeColor.OnAccent]);
            _paint.StrokeWidth = size / 9;
            _paint.StrokeCap = SKStrokeCap.Round;
            var joint = new SKPoint(mark.Left + size * .44f, mark.Top + size * .68f);
            canvas.DrawLine(new SKPoint(mark.Left + size * .24f, mark.Top + size * .48f), joint, _paint);
            canvas.DrawLine(joint, new SKPoint(mark.Left + size * .76f, mark.Top + size * .32f), _paint);
            _paint.StrokeCap = SKStrokeCap.Butt;
            _paint.StrokeWidth = 1;
        }

    }
}
