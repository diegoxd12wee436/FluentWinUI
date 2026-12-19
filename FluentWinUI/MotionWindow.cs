using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI;

internal sealed class MotionWindow : FluentWindow
{
    private readonly SKPicture _ring = RecordRing();
    private bool _showIndicator = true;

    public MotionWindow()
    {
        Title = "Animación en bucle";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(390, 268));
        SetBackground(FluentElement.Panel("motion-background").Background(ThemeColor.Surface));
        Closed += (_, _) => _ring.Dispose();
        SetComposition(Compose);
    }

    private void Compose()
    {
        FluentElement.Panel("motion-demo").VStack(16).Child(
            FluentElement.Button("toggle-motion").Text("Mostrar u ocultar anillo").Size(215, 40)
                .UseButtonTheme().OnClick(() => SetIndicatorVisible(!_showIndicator)),
            FluentElement.Design("motion-ring").Size(104, 104).Margin(55, 0, 0, 0)
                .Visibility(() => _showIndicator ? ElementVisibility.Visible : ElementVisibility.Collapsed)
                .Rotate(Motion.Loop(0, 360, seconds: 1.2))
                .Draw(context => context.Canvas.DrawPicture(_ring)))
            .Apply(this);
    }

    internal void SetIndicatorVisible(bool visible)
    {
        if (_showIndicator == visible)
            return;
        _showIndicator = visible;
        InvalidateSceneLayout();
    }

    private static SKPicture RecordRing()
    {
        using var recorder = new SKPictureRecorder();
        var canvas = recorder.BeginRecording(SKRect.Create(104, 104));
        using var paint = new SKPaint { IsAntialias = true };
        const int points = 12;
        for (int i = 0; i < points; i++)
        {
            float angle = i * MathF.Tau / points;
            paint.Color = new SKColor(48, 158, 130, (byte)(80 + i * 15));
            canvas.DrawCircle(52 + MathF.Sin(angle) * 36, 52 - MathF.Cos(angle) * 36, 3.6f + i * .19f, paint);
        }
        return recorder.EndRecording();
    }
}
