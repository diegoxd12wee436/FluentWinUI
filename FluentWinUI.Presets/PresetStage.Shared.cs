using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Presets;

public sealed partial class PresetStage
{
    SharedFlight? shared;

    /// <summary>Optional arranged live source for shared navigation (provided by PresetWindowView).
    /// A custom host can return its current RenderScene to include live scrolling and text changes.</summary>
    public Func<RenderScene?>? SharedSourceScene { get; set; }

    /// <summary>Bytes in the two cropped RGBA images for the active shared transition; zero when idle.
    /// This is not process RAM, renderer cache size or command-recording memory.</summary>
    public long SharedPixelBytes => shared?.PixelBytes ?? 0;

    /// <summary>Moves and crossfades the two visible elements with the same unique, explicit ID.
    /// The rest of the destination appears immediately. Input resumes on its live tree when settled.
    /// Missing/ambiguous IDs and unsupported surfaces fall back to a normal navigation.</summary>
    public void TransitionShared(Func<FluentElement> page, string id, int durationMs = 380)
    {
        Check();
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.StartsWith("@auto:",StringComparison.Ordinal))
            throw new ArgumentException("A shared element needs an explicit, stable ID.",nameof(id));
        if (durationMs is < 0 or > 60000) throw new ArgumentOutOfRangeException(nameof(durationMs));
        if (current == null || reduced || durationMs == 0) { Show(page); return; }

        var ticket = ++revision;
        Settle();
        if (Stale(ticket)) return;
        if (reduced) { Show(page); return; }
        var previous = current!;
        var vp = viewport();
        if (Stale(ticket)) return;
        var pal = palette();
        if (Stale(ticket)) return;
        string? fallback = float.IsFinite(vp.Width*vp.Scale) && float.IsFinite(vp.Height*vp.Scale) &&
            vp.Width > 0 && vp.Height > 0 && vp.Scale > 0 && vp.Width*(double)vp.Scale <= 8192 &&
            vp.Height*(double)vp.Scale <= 8192 ? null : "viewport-budget";
        RenderScene? ownedSource=null, destScene=null;
        SKImage? start=null,end=null;
        SKPicture? background=null;
        SharedFlight? flight=null;
        try
        {
            using var renderer=new SkiaRenderer();
            SkiaRenderer.CaptureSlot a=default,b=default;
            bool cards=false;
            if (fallback == null && !reduced)
            {
                var source=SharedSourceScene?.Invoke();
                if (Stale(ticket)) return;
                if (source == null)
                {
                    ownedSource=source=new RenderScene { Palette=pal };
                    source.Mount(previous);
                    if (Stale(ticket)) return;
                    source.Arrange(vp.Width,vp.Height,renderer);
                    if (Stale(ticket)) return;
                }
                cards=source.HardwareCardsEnabled;
                fallback=SkiaRenderer.FindShared(source,id,vp.Width,vp.Height,vp.Scale,out a);
                if (fallback == null && !reduced)
                {
                    start=renderer.SharedPixels(source,a,vp.Scale);
                    if (Stale(ticket)) return;
                    if (start == null) fallback="shared-changed-or-surface";
                }
            }

            var dst=page() ?? throw new InvalidOperationException("Page returned null.");
            if (Stale(ticket)) return;
            if (fallback == null && !reduced)
            {
                destScene=new RenderScene { Palette=pal };
                destScene.SetHardwareCardsEnabled(cards);
                destScene.Mount(dst);
                if (Stale(ticket)) return;
                destScene.Arrange(vp.Width,vp.Height,renderer);
                if (Stale(ticket)) return;
                fallback=SkiaRenderer.FindShared(destScene,id,vp.Width,vp.Height,vp.Scale,out b);
                // Also bound the temporary blend between a very wide and a very tall endpoint.
                if (fallback == null && (long)Math.Max(a.Width,b.Width)*Math.Max(a.Height,b.Height)>1_048_576)
                    fallback="shared-element-budget";
                if (fallback == null && !reduced)
                {
                    end=renderer.SharedPixels(destScene,b,vp.Scale);
                    if (Stale(ticket)) return;
                    if (end != null && !reduced) background=renderer.SharedBackground(destScene,b,vp.Width,vp.Height,vp.Scale);
                    if (Stale(ticket)) return;
                    if (end == null || background == null) fallback="shared-changed-or-surface";
                }
            }
            LastFallback=fallback;
            if (reduced || fallback != null) { MountLive(dst,ticket); return; }

            flight=new(start!,end!,background!,a.Rect,b.Rect,vp.Scale);
            start=end=null; background=null;
            mount(Panel("preset-shared-motion").Draw(Paint));
            if (Stale(ticket)) return;
            if (reduced) { MountLive(dst,ticket); return; }
            current=pending=dst; shared=flight; flight=null;
            captured=vp;capturedPalette=pal;elapsed=0;duration=durationMs;
            Sync();
            if (!Stale(ticket)) invalidate();
        }
        finally
        {
            flight?.Dispose(); start?.Dispose();end?.Dispose();background?.Dispose();
            destScene?.Unmount();ownedSource?.Unmount();
        }
    }

    private sealed class SharedFlight(SKImage start,SKImage end,SKPicture background,
        SKRect a,SKRect b,float scale) : IDisposable
    {
        static readonly SKSamplingOptions Sampling=new(SKFilterMode.Linear,SKMipmapMode.None);
        readonly SKPaint paint=new();
        internal long PixelBytes => 4L*(start.Width*start.Height+end.Width*end.Height);

        internal void Draw(SKCanvas canvas,float t)
        {
            int saved=canvas.Save();
            try {canvas.Scale(1/scale);canvas.DrawPicture(background);}
            finally {canvas.RestoreToCount(saved);}
            var p=t*t*(3-2*t);
            var box=new SKRect(a.Left+(b.Left-a.Left)*p,a.Top+(b.Top-a.Top)*p,
                a.Right+(b.Right-a.Right)*p,a.Bottom+(b.Bottom-a.Bottom)*p);
            if (p<=0 || p>=1) {canvas.DrawImage(p<=0?start:end,box,Sampling);return;}
            // Mix premultiplied endpoints in isolation; translucent pixels must neither
            // darken nor punch holes in the destination underneath the moving element.
            saved=canvas.Save();
            try
            {
                canvas.ClipRect(box);
                canvas.SaveLayer(box,null);
                byte alpha=(byte)Math.Round(255*p);
                paint.Color=SKColors.White.WithAlpha((byte)(255-alpha));paint.BlendMode=SKBlendMode.Src;
                canvas.DrawImage(start,box,Sampling,paint);
                paint.Color=SKColors.White.WithAlpha(alpha);paint.BlendMode=SKBlendMode.Plus;
                canvas.DrawImage(end,box,Sampling,paint);
            } finally {canvas.RestoreToCount(saved);}
        }
        public void Dispose() {paint.Dispose();background.Dispose();end.Dispose();start.Dispose();}
    }
}
