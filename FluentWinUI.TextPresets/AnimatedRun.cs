using System.Globalization;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
namespace FluentWinUI.TextPresets;

/// <summary>Cache compiled native glyph runs as vector display lists, not bitmaps or UTF-16 fragments.</summary>
internal sealed partial class AnimatedRun(TextPresetStage stage, string label, TextMotion effect, int duration,
    TextLook look, string? previous, long from, long to) : IDisposable
{
    double elapsed;
    bool disposed;
    public bool Done => elapsed >= duration;
    public bool Advance(double ms) { elapsed=Math.Min(duration,elapsed+ms);return !Done; }
    public void Finish() => elapsed = duration;
    public void Replay(bool reduced) => elapsed = reduced || (label.Length == 0 && string.IsNullOrEmpty(previous)) ? duration : 0;

    SKPicture? final, old, alternative;
    SKShader? gradient;
    SKImageFilter?[]? blur;
    SKColorFilter? red, blue, shadow;
    SKPaint? brush;
    SKPaint Paint => brush ??= new SKPaint { IsAntialias = true };
    FluentPalette? palette;
    float width, height, left, length;
    int[] starts = [];
    float[] edges = [];
    (float Start, float End)[] words = [];
    bool cellSafe;
    int cachedStep = -1;

    // Private offscreen scene only: the live semantic node never changes during an animation.
    // Retain its layout and recorder so numeric/scramble steps do not rebuild a tree per variant.
    RenderScene? inkScene;
    SKPictureRecorder? recorder;
    SKPicture Record(string value, out TextStyle style)
    {
        const string key = "glyph-run";
        if(inkScene is null){
            inkScene=new RenderScene { Palette = palette! };
            inkScene.Mount(look.Label(value,id:key).Size(width,height));
            inkScene.Arrange(width,height,stage.Renderer);
        }else{
            var update=inkScene.UpdateText(key,value,stage.Renderer);
            if(update.Changed && update.Damage is null) inkScene.Arrange(width,height,stage.Renderer);
        }
        style=inkScene.Boxes[0].Node.Style.Typography;
        var rec=recorder??=new SKPictureRecorder();
        var canvas=rec.BeginRecording(SKRect.Create(width,height));
        stage.Renderer.Draw(canvas,inkScene);
        return rec.EndRecording();
    }
    void Ensure(SkiaDrawingContext dc)
    {
        if (final is not null && ReferenceEquals(palette, dc.Palette) && width == dc.Width && height == dc.Height) return;
        ReleaseCache(); palette = dc.Palette; width = dc.Width; height = dc.Height;
        final = Record(label, out var style);
        if (previous is { Length: > 0 }) {
            old = Record(previous, out var oldStyle); oldLength = Math.Min(width, stage.Renderer.MeasureText(previous, oldStyle).Width);
            oldLeft = look.Align switch { TextAlignment.Right => width - oldLength, TextAlignment.Center => (width-oldLength)/2, _ => 0 };
        }
        var metrics = stage.Renderer.MeasureText(label, style);
        length = Math.Min(width, Math.Max(0, metrics.Width));
        left = look.Align switch { TextAlignment.Right => width - length, TextAlignment.Center => (width - length) / 2, _ => 0 };
        // Safe columns for fitting single-line Latin, by grapheme, never by UTF-16 code unit.
        // A contextual/mixed script, a wrapped/long label, or an overconstrained label travels intact.
        cellSafe = label.Length is > 0 and <= 192 && !look.Wrap && metrics.Width <= width;
        if (cellSafe) foreach (char ch in label)
            if (ch is < ' ' or > '~' && ch is not (>= '\u00C0' and <= '\u024F') && ch is not (>= '\u0300' and <= '\u036F'))
            { cellSafe=false; break; }
        if(cellSafe){ starts=StringInfo.ParseCombiningCharacters(label); cellSafe=starts.Length<=96; }
        if (!cellSafe) { edges = [left, left + length]; words = [(left, left + length)]; return; }
        edges = new float[starts.Length + 1]; edges[0] = left;
        float sum = 0;
        for (int i = 0; i < starts.Length; ++i)
        {
            int end=i+1 < starts.Length ? starts[i+1]:label.Length;
            sum += stage.Renderer.MeasureText(label[starts[i]..end], style).Width;
            edges[i + 1] = sum;
        }
        for (int i = 1; i < edges.Length; i++) edges[i] = left + (sum > 0 ? length * (edges[i] / sum) : 0);
        var groups = new List<(float, float)>();
        for (int i = 0; i < starts.Length;)
        {
            int start = i;
            while (i < starts.Length && label[starts[i]] == ' ') i++;
            while (i < starts.Length && label[starts[i]] != ' ') i++;
            groups.Add((edges[start], edges[i]));
        }
        words = groups.ToArray();
    }
    SKPicture? Alternate(int step, bool scramble)
    {
        if (cachedStep == step) return alternative;
        alternative?.Dispose(); alternative = null; cachedStep = step;
        string text;
        if (scramble)
        {
            int locked = starts.Length * step / 24;
            const string glyphs = "ACEFHJKLMNPRSTUVWXYZ23456789";
            var b=new System.Text.StringBuilder(label.Length);
            for(int i=0;i<starts.Length;i++){
                int start=starts[i],end=i+1<starts.Length?starts[i+1]:label.Length;
                if(i<locked || label[start]==' ') b.Append(label.AsSpan(start,end-start));
                else b.Append(glyphs[(int)(((uint)i*213691u+(uint)step*4199u+(uint)label[start]*97u)%glyphs.Length)]);
            }
            text=b.ToString();
        }
        else
        {
            // Decimal avoids Int64 overflow and can include both Int64 extrema; at most 61 steps per play.
            decimal n = from + (((decimal)to - from) * step / 60);
            text = decimal.Round(n, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
        }
        return alternative = Record(text, out _);
    }
    static float Sat(float x) => Math.Clamp(x, 0, 1);
    static float Ease(float x) { x = Sat(x); return x * x * (3 - 2 * x); }
    static byte A(float t) => (byte)Math.Round(255 * Sat(t));
    static float Sin(float x) => MathF.Sin(MathF.PI * x);
    void Pic(SKCanvas c, SKPicture? pic, float alpha = 1, SKColorFilter? tint = null, SKImageFilter? filter = null)
    {
        if (pic is null || alpha <= 0) return;
        if (tint == null && filter == null && alpha >= 1) { c.DrawPicture(pic); return; }
        var p = Paint; p.Color = SKColors.White.WithAlpha(A(alpha)); p.ColorFilter = tint; p.ImageFilter = filter;
        try { c.DrawPicture(pic, p); } finally { p.ColorFilter = null; p.ImageFilter = null; }
    }
    // Clip in source coordinates *after* positioning so clips travel with the slices.
    void Part(SKCanvas c, SKPicture? pic, float x0, float x1, float y0, float y1, float dx = 0, float dy = 0,
        float sx = 1, float sy = 1, float alpha = 1, SKColorFilter? tint = null)
    {
        if (pic is null || alpha <= 0 || x1 <= x0 || y1 <= y0 || sx == 0 || sy == 0) return;
        int save = c.Save();
        try {
            c.Translate(dx, dy);
            if (sx != 1 || sy != 1) c.Scale(sx, sy, (x0 + x1) * .5f, (y0 + y1) * .5f);
            c.ClipRect(new SKRect(x0, y0, x1, y1)); Pic(c, pic, alpha, tint);
        } finally { c.RestoreToCount(save); }
    }
    void Fill(SKCanvas c, float x0, float y0, float x1, float y1, SKColor color)
    {
        var p = Paint; p.Color = color; if (x1 > x0 && y1 > y0) c.DrawRect(x0,y0,x1-x0,y1-y0,p);
    }
    public void Draw(SkiaDrawingContext dc)
    {
        if (disposed || dc.Width <= 0 || dc.Height <= 0 || !float.IsFinite(dc.Width) || !float.IsFinite(dc.Height)) return;
        Ensure(dc);
        var c = dc.Canvas;
        if (Done || palette!.IsHighContrast) { Pic(c, final); return; }
        Render(c, (float)(elapsed / duration));
    }
    void ReleaseCache()
    {
        final?.Dispose(); old?.Dispose(); alternative?.Dispose(); final = old = alternative = null;
        inkScene?.Unmount(); inkScene=null; recorder?.Dispose();recorder=null;
        gradient?.Dispose(); gradient = null; cachedStep = -1; starts = []; edges = []; words = [];
    }
    public void Dispose()
    {
        if (disposed) return; disposed = true; ReleaseCache();
        if (blur is not null) foreach (var f in blur) f?.Dispose();
        brush?.Dispose(); red?.Dispose(); blue?.Dispose(); shadow?.Dispose();
    }
}

