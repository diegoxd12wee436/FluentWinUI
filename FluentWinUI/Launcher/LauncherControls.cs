using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI;

internal enum LauncherIcon { Play, Journal, Profile, Settings }

internal static class LauncherControls
{
    internal static FluentElement Label(string id, string text, float fontSize, float height,
        ThemeColor color = ThemeColor.Text, bool bold = false) =>
        FluentElement.Design(id).Text(text).FontSize(fontSize).Height(height).TextColor(color).Bold(bold);

    internal static FluentElement ActionButton(string id, string text, bool primary = false) =>
        FluentElement.Button(id).Text(text).FontSize(14).FontWeight(TextWeight.SemiBold)
            .UseButtonTheme(primary ? FluentButtonVariant.Accent : FluentButtonVariant.Standard).BorderRadius(Radius.Control)
            .Animate(AnimationCurve.EaseOut, Motion.Fast);

    internal static FluentElement RailButton(string label, LauncherIcon icon, Action activate, bool primary = false)
    {
        var button = FluentElement.Button(label).Text(label).FontSize(11).Size(52, 55).Padding(0, 24, 0, 0)
            .BorderRadius(9).OnClick(activate);

        if (primary)
            button.TextColor("#9AE9CB").Background("#233D3A").Hover(bg: "#29413F");
        else
            button.UseButtonTheme().TextColor(ThemeColor.SecondaryText);

        return button.Shapes(draw => DrawIcon(draw, icon));
    }

    internal static FluentElement NewsCard(string title, Action<SkiaDrawingContext> illustration, Func<Task> activate) =>
        FluentElement.Button(title).Text(title).Height(142).Padding(5, 102, 37, 7)
            .TextAlign(TextAlignment.Left).Style(Typography.Body).FontWeight(TextWeight.SemiBold).UseButtonTheme()
            .Background(ThemeColor.SurfaceRaised).Hover(ThemeColor.ButtonHover).PressedColor(ThemeColor.ButtonPressed)
            .Border(ThemeColor.Border).BorderRadius(9)
            .Animate(AnimationCurve.EaseOut, Motion.Fast).Draw(illustration).OnClickAsync(activate);

    internal static FluentElement Status(string id, Func<bool> isPrepared) =>
        FluentElement.Design(id).Height(40).Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).BorderRadius(9)
            .Draw(context =>
            {
                bool prepared = isPrepared();
                var indicator = context.Palette[prepared ? ThemeColor.Success : ThemeColor.Muted];
                using var paint = new SKPaint { IsAntialias = true, Color = ToSkia(indicator) };
                using var font = new SKFont(SKTypeface.Default, 13);
                context.Canvas.DrawCircle(17, context.Height / 2, 3.5f, paint);
                paint.Color = ToSkia(context.Palette[ThemeColor.Text]);
                string text = prepared ? "Partida preparada" : "Listo para explorar";
                context.Canvas.DrawText(text, 30, context.Height / 2 + 4.5f, SKTextAlign.Left, font, paint);
            });

    internal static SKColor ToSkia(UiColor color) => new(color.Red, color.Green, color.Blue, color.Alpha);

    private static void DrawIcon(ShapeDrawingContext draw, LauncherIcon icon)
    {
        const float stroke = 1.5f;
        float x = draw.Width / 2;
        switch (icon)
        {
            case LauncherIcon.Settings:
                draw.Line(x - 7, 11, x + 7, 11, stroke);
                draw.Circle(x - 3, 11, 2);
                draw.Line(x - 7, 17, x + 7, 17, stroke);
                draw.Circle(x + 3, 17, 2);
                draw.Line(x - 7, 23, x + 7, 23, stroke);
                draw.Circle(x - 2, 23, 2);
                break;
            case LauncherIcon.Play:
                draw.Polyline(stroke, (x - 5, 9), (x + 7, 16), (x - 5, 23), (x - 5, 9));
                break;
            case LauncherIcon.Journal:
                draw.OutlineRectangle(x - 7, 8, 14, 16, stroke, radius: 2)
                    .Line(x - 3, 13, x + 4, 13, stroke)
                    .Line(x - 3, 17, x + 4, 17, stroke);
                break;
            case LauncherIcon.Profile:
                draw.OutlineCircle(x, 12, 3.5f, stroke)
                    .Polyline(stroke, (x - 7, 24), (x - 5, 20), (x, 18), (x + 5, 20), (x + 7, 24));
                break;
        }
    }
}
