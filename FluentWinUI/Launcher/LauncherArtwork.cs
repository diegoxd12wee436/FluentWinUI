using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI;

internal enum LauncherScene { Copper, Signal, Outpost }

internal sealed class LauncherArtwork : IDisposable
{
    private const float ArtWidth = 440;
    private const float ArtHeight = 238;
    private static readonly int[,] Heights =
    {
        { 0, 1, 1, 2, 2, 0 },
        { 1, 2, 2, 3, 2, 1 },
        { 1, 2, 2, 2, 3, 2 },
        { 0, 2, 2, 2, 2, 1 },
        { 0, 1, 1, 2, 1, 0 }
    };
    private readonly SKPicture[] _scenes =
    [
        RecordScene(LauncherScene.Copper), RecordScene(LauncherScene.Signal), RecordScene(LauncherScene.Outpost)
    ];

    internal void DrawHero(SkiaDrawingContext context)
    {
        var canvas = context.Canvas;
        var frame = SKRect.Create(context.Width, context.Height);
        using var round = new SKRoundRect(frame, 14, 14);
        canvas.ClipRoundRect(round, antialias: true);
        Sky(canvas, frame, LauncherScene.Copper);

        float scale = context.Height / ArtHeight;
        float left = Math.Max(context.Width * .22f, context.Width - 425 * scale);
        DrawPicture(canvas, _scenes[(int)LauncherScene.Copper], left, 6, scale);

        using var shade = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(context.Width, 0),
            [new SKColor(12, 23, 29, 248), new SKColor(12, 23, 29, 196), new SKColor(12, 23, 29, 0)],
            [0, .35f, .69f], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shade };
        canvas.DrawRect(frame, paint);
        paint.Shader = null;
        paint.IsAntialias = true;
        paint.Color = new SKColor(85, 109, 111);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1;
        canvas.DrawRoundRect(new SKRect(.5f, .5f, frame.Right - .5f, frame.Bottom - .5f), 14, 14, paint);
    }

    internal void DrawNews(SkiaDrawingContext context, LauncherScene scene, bool featured)
    {
        var frame = SKRect.Create(7, 7, Math.Max(0, context.Width - 14), 90);
        if (frame.Width <= 0)
            return;

        var canvas = context.Canvas;
        int saved = canvas.Save();
        using var imageClip = new SKRoundRect(frame, 5, 5);
        canvas.ClipRoundRect(imageClip, antialias: true);
        Sky(canvas, frame, scene);
        float scale = Math.Min(frame.Width / 240,
            Math.Clamp(frame.Width / 510, frame.Height / 162, frame.Height / 124));
        DrawPicture(canvas, _scenes[(int)scene], frame.MidX - ArtWidth * scale / 2,
            frame.MidY - ArtHeight * scale * .54f, scale);
        if (!featured)
            canvas.DrawColor(new SKColor(9, 16, 21, context.IsHovered ? (byte)35 : (byte)105), SKBlendMode.SrcOver);
        canvas.RestoreToCount(saved);

        if (!featured || context.Width < 75)
            return;

        var selectionColor = LauncherControls.ToSkia(context.Palette[ThemeColor.AccentText]);
        using var paint = new SKPaint { IsAntialias = true, Color = selectionColor };
        paint.Style = SKPaintStyle.Stroke;
        var outline = new SKRect(.5f, .5f, context.Width - .5f, context.Height - .5f);
        canvas.DrawRoundRect(outline, 9, 9, paint);

        float x = context.Width - 33;
        float y = context.Height - 34;
        paint.Style = SKPaintStyle.Fill;
        paint.Color = selectionColor.WithAlpha(43);
        canvas.DrawRoundRect(SKRect.Create(x, y, 24, 24), 4, 4, paint);
        paint.Color = selectionColor;
        paint.StrokeWidth = 1.5f;
        paint.StrokeCap = SKStrokeCap.Round;
        canvas.DrawLine(x + 8, y + 16, x + 16, y + 8, paint);
        canvas.DrawLine(x + 11, y + 8, x + 16, y + 8, paint);
        canvas.DrawLine(x + 16, y + 8, x + 16, y + 13, paint);
    }

    internal static void Mark(SkiaDrawingContext context)
    {
        var canvas = context.Canvas;
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Translate(context.Width / 2, context.Height / 2);
        paint.Color = new SKColor(43, 67, 64);
        canvas.DrawRoundRect(new SKRect(-20, -20, 20, 20), 10, 10, paint);
        Block(canvas, paint, 0, -5, 12, 11, new SKColor(154, 233, 203), new SKColor(85, 159, 142),
            new SKColor(48, 107, 100));
    }

    internal static void Pilot(SkiaDrawingContext context)
    {
        var canvas = context.Canvas;
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Translate(context.Width / 2, 53);
        paint.Color = new SKColor(51, 79, 78);
        canvas.DrawCircle(0, -3, 42, paint);
        paint.Color = new SKColor(34, 51, 56);
        canvas.DrawCircle(0, -3, 36, paint);
        paint.Color = new SKColor(112, 193, 166, 52);
        canvas.DrawOval(new SKRect(-45, 36, 45, 44), paint);

        var top = new SKColor(170, 199, 191);
        var silver = new SKColor(105, 140, 142);
        var shadow = new SKColor(62, 92, 101);
        Block(canvas, paint, 7, 26, 13, 9, silver, shadow, new SKColor(47, 71, 82));
        Block(canvas, paint, -8, 28, 13, 9, silver, shadow, new SKColor(47, 71, 82));
        Block(canvas, paint, 0, 6, 23, 21, top, silver, shadow);
        Block(canvas, paint, 0, -24, 24, 25, top, silver, shadow);
        paint.Color = new SKColor(18, 39, 45);
        Polygon(canvas, paint, [new(-19, -18), new(0, -9), new(0, 1), new(-19, -8)]);
        paint.Color = new SKColor(164, 254, 215);
        Polygon(canvas, paint, [new(-15, -14), new(-4, -9), new(-4, -6), new(-15, -11)]);
    }

    private static SKPicture RecordScene(LauncherScene type)
    {
        using var recorder = new SKPictureRecorder();
        var canvas = recorder.BeginRecording(SKRect.Create(ArtWidth, ArtHeight));
        using var paint = new SKPaint { IsAntialias = true };
        var light = Accent(type);

        Block(canvas, paint, 72, 153, 24, 18, new SKColor(52, 89, 85), new SKColor(35, 62, 65), new SKColor(28, 49, 54));
        Block(canvas, paint, 377, 92, 27, 24, new SKColor(78, 122, 111), new SKColor(44, 79, 78), new SKColor(35, 60, 66));
        Block(canvas, paint, 395, 149, 15, 15, new SKColor(54, 93, 90), new SKColor(42, 70, 71), new SKColor(30, 55, 60));

        for (int depth = 0; depth < 10; depth++)
        {
            for (int row = 0; row < Heights.GetLength(0); row++)
            {
                int column = depth - row;
                if (column < 0 || column >= Heights.GetLength(1))
                    continue;
                int level = Heights[row, column];
                if (level == 0)
                    continue;

                float x = 221 + (column - row) * 23;
                float y = 112 + depth * 8 - level * 10;
                byte tone = (byte)(66 + (row * 29 + column * 13) % 40);
                Block(canvas, paint, x, y, 23, 18 + level * 9,
                    new SKColor(tone, (byte)(tone + 32), (byte)(tone + 20)),
                    new SKColor((byte)(tone - 21), (byte)(tone + 3), tone),
                    new SKColor((byte)(tone - 32), (byte)(tone - 9), (byte)(tone - 4)));
            }
        }

        switch (type)
        {
            case LauncherScene.Copper:
                Gate(canvas, paint, light);
                break;
            case LauncherScene.Signal:
                Beacon(canvas, paint, light);
                break;
            case LauncherScene.Outpost:
                Outpost(canvas, paint, light);
                break;
        }

        for (int i = 0; i < 14; i++)
        {
            float x = 118 + (i * 101 % 240);
            float y = 31 + (i * 43 % 135);
            paint.Color = light.WithAlpha((byte)(55 + i * 9));
            canvas.DrawRect(x, y, i % 4 == 0 ? 3 : 1.5f, i % 4 == 0 ? 3 : 1.5f, paint);
        }
        return recorder.EndRecording();
    }

    private static void Gate(SKCanvas canvas, SKPaint paint, SKColor light)
    {
        var copper = new SKColor(194, 115, 73);
        var oxide = new SKColor(109, 65, 58);
        paint.Color = new SKColor(246, 184, 126, 38);
        canvas.DrawCircle(229, 80, 57, paint);
        paint.Color = new SKColor(29, 56, 57);
        Polygon(canvas, paint, [new(194, 60), new(253, 46), new(253, 113), new(194, 128)]);
        paint.Color = new SKColor(109, 212, 193, 170);
        Polygon(canvas, paint, [new(212, 69), new(244, 61), new(244, 110), new(212, 119)]);
        for (int i = 0; i < 4; i++)
        {
            Block(canvas, paint, 194, 110 - i * 17, 14, 16, light, copper, oxide);
            Block(canvas, paint, 263, 95 - i * 17, 14, 16, light, copper, oxide);
        }
        for (int i = 0; i < 3; i++)
            Block(canvas, paint, 207 + i * 21, 48 - i * 5, 16, 15, light, copper, oxide);
    }

    private static void Beacon(SKCanvas canvas, SKPaint paint, SKColor light)
    {
        var side = new SKColor(53, 116, 112);
        var shadow = new SKColor(33, 75, 80);
        for (int height = 0; height < 5; height++)
            Block(canvas, paint, 239, 118 - height * 17, 11, 17, light, side, shadow);
        paint.Color = light.WithAlpha(56);
        canvas.DrawCircle(239, 42, 27, paint);
        paint.Color = light;
        canvas.DrawCircle(239, 42, 8, paint);
    }

    private static void Outpost(SKCanvas canvas, SKPaint paint, SKColor light)
    {
        Block(canvas, paint, 213, 93, 31, 41, light, new SKColor(105, 88, 147), new SKColor(66, 58, 101));
        Block(canvas, paint, 259, 93, 25, 31, new SKColor(148, 131, 189),
            new SKColor(98, 82, 132), new SKColor(58, 50, 90));
        paint.Color = new SKColor(250, 213, 147);
        Polygon(canvas, paint, [new(190, 98), new(205, 105), new(205, 115), new(190, 108)]);
    }

    private static void Sky(SKCanvas canvas, SKRect frame, LauncherScene scene)
    {
        var light = Accent(scene);
        using var sky = SKShader.CreateLinearGradient(new SKPoint(frame.Left, frame.Top),
            new SKPoint(frame.Right, frame.Bottom),
            [new SKColor(12, 25, 34), new SKColor((byte)(light.Red / 3), (byte)(light.Green / 3), (byte)(light.Blue / 3)),
                new SKColor(12, 39, 46)], [0, .59f, 1], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = sky, IsAntialias = true };
        canvas.DrawRect(frame, paint);
        paint.Shader = null;
        paint.Color = new SKColor(145, 190, 184, 39);
        for (int i = 0; i < 36; i++)
        {
            float x = frame.Left + frame.Width * (i * 71 % 101) / 101;
            float y = frame.Top + frame.Height * (i * 37 % 103) / 103;
            canvas.DrawCircle(x, y, i % 6 == 0 ? 1.4f : .65f, paint);
        }
    }

    private static SKColor Accent(LauncherScene scene) => scene switch
    {
        LauncherScene.Copper => new(248, 179, 108),
        LauncherScene.Signal => new(121, 236, 221),
        _ => new(195, 167, 242)
    };

    private static void DrawPicture(SKCanvas canvas, SKPicture picture, float x, float y, float scale)
    {
        int saved = canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(scale);
        canvas.DrawPicture(picture);
        canvas.RestoreToCount(saved);
    }

    private static void Block(SKCanvas canvas, SKPaint paint, float x, float y, float width, float depth,
        SKColor top, SKColor left, SKColor right)
    {
        float half = width / 2;
        paint.Color = left;
        Polygon(canvas, paint, [new(x - width, y), new(x, y + half), new(x, y + half + depth), new(x - width, y + depth)]);
        paint.Color = right;
        Polygon(canvas, paint, [new(x, y + half), new(x + width, y), new(x + width, y + depth), new(x, y + half + depth)]);
        paint.Color = top;
        Polygon(canvas, paint, [new(x, y - half), new(x + width, y), new(x, y + half), new(x - width, y)]);
    }

    internal static void Polygon(SKCanvas canvas, SKPaint paint, ReadOnlySpan<SKPoint> points)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(points[0]);
        foreach (var point in points[1..])
            builder.LineTo(point);
        builder.Close();
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    public void Dispose()
    {
        foreach (var scene in _scenes)
            scene.Dispose();
    }
}
