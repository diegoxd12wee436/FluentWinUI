using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Skia.Shape;

namespace FluentWinUI;

internal enum LauncherIcon { Play, Journal, Profile, Settings }

internal static class LauncherControls
{
    internal const string Accent = "#9AE9CB";
    internal const string Subtitle = "#C3D4D6";
    internal const string Muted = "#9AAFB4";
    private const string Foreground = "#EFF5F4";

    internal static void DialogStyle(FluentDialogBuilder dialog) => dialog.TextColor(Foreground).Border("#556E73");

    internal static FluentElement Label(string id, string text, float fontSize, float height,
        string color = Foreground, bool bold = false) =>
        FluentElement.Design(id).Text(text).FontSize(fontSize).Height(height).TextColor(color).Bold(bold);

    internal static FluentElement ActionButton(string id, string text, Action activate, bool primary = false) =>
        FluentElement.Button(id).Text(text).FontSize(14).FontWeight(TextWeight.SemiBold)
            .TextColor(primary ? "#10211C" : Foreground).Background(primary ? Accent : "#27373E")
            .Hover(bg: primary ? "#C2F6E4" : "#364C54").BorderRadius(8)
            .Animate(AnimationCurve.EaseOut, 120).OnClick(activate);

    internal static FluentElement RailButton(string label, LauncherIcon icon, Action activate, bool primary = false)
    {
        string color = primary ? Accent : Subtitle;
        var button = FluentElement.Button(label).Text(label).FontSize(11).Size(52, 55).Padding(0, 24, 0, 0)
            .TextColor(color).Background(primary ? "#233D3A" : "#172127")
            .Hover(bg: "#29413F").BorderRadius(9).OnClick(activate);

        return icon == LauncherIcon.Settings
            ? button.Shapes(color,
                Line(19, 11, 33, 11, 1.5f), Circle(23, 11, 2),
                Line(19, 17, 33, 17, 1.5f), Circle(29, 17, 2),
                Line(19, 23, 33, 23, 1.5f), Circle(24, 23, 2))
            : button.Shapes(color, draw => DrawIcon(draw, icon));
    }

    internal static FluentElement NewsCard(string title, Action<SkiaDrawingContext> illustration, Action activate) =>
        FluentElement.Button(title).Text(title).Height(142).Padding(6, 100, 6, 6)
            .TextAlign(TextAlignment.Left).FontSize(15).FontWeight(TextWeight.SemiBold).TextColor(Foreground)
            .Background("#1D282E").Hover(bg: "#2A3A42").Border("#35464B").BorderRadius(11)
            .Animate(AnimationCurve.EaseOut, 120).Draw(illustration).OnClick(activate);

    internal static FluentElement Status(string id, Func<bool> isPrepared) =>
        FluentElement.Design(id).Height(40).Background("#1E2C30").Border("#374B50").BorderRadius(9)
            .Draw(context =>
            {
                using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(154, 233, 203) };
                using var font = new SKFont(SKTypeface.Default, 13);
                context.Canvas.DrawCircle(17, context.Height / 2, 3.5f, paint);
                paint.Color = new SKColor(231, 243, 240);
                string text = isPrepared() ? "Partida preparada" : "Listo para explorar";
                context.Canvas.DrawText(text, 30, context.Height / 2 + 4.5f, SKTextAlign.Left, font, paint);
            });

    private static void DrawIcon(ShapeDrawingContext draw, LauncherIcon icon)
    {
        const float stroke = 1.5f;
        float x = draw.Width / 2;
        switch (icon)
        {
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
