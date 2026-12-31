using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // All layers use the same reversible position as the regular toggle. No independent clocks.
    private void DrawDayNight(SKCanvas canvas, SKRect track, float radius, float inset, float t,
        DayNightParts parts, ToggleAppearance appearance, FluentPalette palette)
    {
        var day = appearance.Off ?? (appearance.OffToken is { } off ? palette[off] : new UiColor(54, 147, 211));
        var night = appearance.On ?? (appearance.OnToken is { } on ? palette[on] : new UiColor(24, 32, 64));
        var disk = appearance.ThumbToken is { } token ? ToSkia(palette[token]) :
            appearance.Thumb is { } thumb ? ToSkia(thumb) : Mix(parts.Sun, parts.Moon, t);
        float h = track.Height, w = track.Width, r = h / 2 - inset;
        float x = track.Left + h / 2 + (w - h) * t, y = track.MidY;
        int saved = canvas.Save();
        try
        {
            ClipOutline(canvas, track, new ElementCornerRadii(radius));
            canvas.DrawColor(Mix(day, night, t));

            _paint.Color = new SKColor(255, 255, 255, 24);
            for (int i = 0; i < 3; i++)
                canvas.DrawCircle(x, y, h * (1.17f - .26f * i), _paint);

            if (t > 0 && parts.Stars.Alpha != 0)
            {
                _paint.Color = ToSkia(parts.Stars).WithAlpha((byte)(parts.Stars.Alpha * t));
                Star(.14f, .43f, .07f);
                Star(.24f, .71f, .045f);
                Star(.31f, .24f, .04f);
                Star(.42f, .54f, .085f);
                Star(.51f, .78f, .034f);
                Star(.58f, .28f, .05f);
            }

            if (t < 1 && parts.Clouds.Alpha != 0)
            {
                var white = ToSkia(parts.Clouds);
                _paint.Color = white.WithAlpha((byte)(white.Alpha * .45f));
                Clouds(-.12f);
                _paint.Color = white;
                Clouds(0);
            }

            // A shaded lower lip, a narrow highlight and three craters give the thumb depth.
            _paint.Color = new SKColor(8, 16, 42, 62);
            canvas.DrawCircle(x, y + r * .09f, r * 1.04f, _paint);
            _paint.Color = disk;
            canvas.DrawCircle(x, y, r, _paint);
            _paint.Color = new SKColor(255, 255, 255, 99);
            canvas.DrawCircle(x, y - r * .035f, r * .94f, _paint);
            _paint.Color = disk;
            canvas.DrawCircle(x, y + r * .025f, r * .91f, _paint);
            if (t > 0)
            {
                _paint.Color = new SKColor(59, 77, 120, (byte)(95 * t));
                canvas.DrawCircle(x - r * .32f, y + r * .16f, r * .26f * t, _paint);
                canvas.DrawCircle(x + r * .30f, y + r * .43f, r * .14f * t, _paint);
                canvas.DrawCircle(x + r * .21f, y - r * .41f, r * .18f * t, _paint);
            }
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
        DrawBorder(canvas, track, radius, new ElementBorder(new UiColor(9, 24, 55, 65), h * .035f));

        void Clouds(float offset)
        {
            float bottom = track.Bottom + (t * .82f + offset) * h;
            canvas.DrawCircle(track.Right, bottom - h * .22f, h * .42f, _paint);
            canvas.DrawCircle(track.Left + w * .78f, bottom, h * .35f, _paint);
            canvas.DrawCircle(track.Left + w * .56f, bottom + h * .12f, h * .36f, _paint);
            canvas.DrawCircle(track.Left + w * .36f, bottom + h * .15f, h * .27f, _paint);
        }

        void Star(float u, float v, float size)
        {
            float cx = track.Left + w * u, cy = track.Top + h * (v - (1 - t) * .48f);
            float s = h * size;
            canvas.DrawOval(cx, cy, s, s * .28f, _paint);
            canvas.DrawOval(cx, cy, s * .28f, s, _paint);
        }

        static SKColor Mix(UiColor a, UiColor b, float t) => new(
            (byte)Blend(a.Red, b.Red, t), (byte)Blend(a.Green, b.Green, t),
            (byte)Blend(a.Blue, b.Blue, t), (byte)Blend(a.Alpha, b.Alpha, t));
    }
}
