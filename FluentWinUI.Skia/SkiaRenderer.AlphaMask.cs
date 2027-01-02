using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly record struct AlphaLayer(int RestoreCount,GroupMask Mask,SKRect Rect,SKMatrix Matrix);
    private Stack<AlphaLayer>? _alphaLayers;
    private LruCache<GroupMask,SKImage>? _alphaImages;
    private LruCache<GroupMask,SKPath>? _alphaThresholdPaths;
    private SKPaint? _alphaMaskPaint;
    private bool _alphaUsed;
    private bool _releaseAlphaPending;
    /// <summary>Alpha masks using the binary hit-threshold fallback in the most recent draw.</summary>
    public int AlphaMaskFallbacks {get;private set;}
    /// <summary>Cached mask image samples, bounded to eight × 64 KiB. Excludes GPU cache/driver memory.</summary>
    public int AlphaMasksCached => _alphaImages?.Count??0;

    private SKImage? AlphaImage(GroupMask mask)
    {
        _alphaUsed=true;
        var cache=_alphaImages??=new(8,static image=>image.Dispose());
        if(cache.TryGetValue(mask,out var cached))return cached;
        using var data=SKData.CreateCopy(mask.AlphaPixels);
        var image=SKImage.FromPixels(new SKImageInfo(mask.AlphaWidth,mask.AlphaHeight,SKColorType.Alpha8,SKAlphaType.Premul),data,mask.AlphaWidth);
        if(image!=null)cache.Add(mask,image);
        return image;
    }

    private void BinaryMask(SKCanvas canvas,GroupMask mask,SKRect rect,SKMatrix projected)
    {
        _alphaUsed=true;
        var cache=_alphaThresholdPaths??=new(4,static p=>p.Dispose());
        if(!cache.TryGetValue(mask,out var path))
        {
            using var builder=new SKPathBuilder();
            var coverage=mask.AlphaPixels;
            int width=mask.AlphaWidth,height=mask.AlphaHeight;
            for(int y=0;y<height;y++)
            {
                int start=-1;
                for(int x=0;x<=width;x++)
                {
                    bool hit=x<width && coverage[y*width+x]>=mask.HitThreshold;
                    if(hit&&start<0)start=x;
                    if(!hit&&start>=0)
                    {
                        builder.AddRect(new SKRect((float)start/width,(float)y/height,(float)x/width,(float)(y+1)/height));
                        start=-1;
                    }
                }
            }
            path=builder.Detach();
            cache.Add(mask,path);
        }
        var original=canvas.TotalMatrix;
        try
        {
            canvas.SetMatrix(projected);
            canvas.Translate(rect.Left,rect.Top);
            canvas.Scale(rect.Width,rect.Height);
            canvas.ClipPath(path,SKClipOperation.Intersect,false);
        }
        finally { canvas.SetMatrix(original); }
        AlphaMaskFallbacks++;
    }

    // The layer remains private until the mask is applied; unwind even after a reentrant
    // paint callback replaced the original scene, never exposing an unmasked partial group.
    private void RestoreGroupLayer(SKCanvas canvas,int restoreCount)
    {
        if(restoreCount==0)return;
        try
        {
            if(_alphaLayers?.TryPeek(out var frame)==true && frame.RestoreCount==restoreCount)
            {
                _alphaLayers.Pop();
                canvas.SetMatrix(frame.Matrix);
                var image=AlphaImage(frame.Mask);
                if(image==null)canvas.Clear(SKColors.Transparent); // Missing resource: fail closed.
                else
                {
                    _alphaMaskPaint??=new SKPaint{BlendMode=SKBlendMode.DstIn,Color=SKColors.White,IsAntialias=false};
                    canvas.DrawImage(image,frame.Rect,new SKSamplingOptions(SKFilterMode.Nearest,SKMipmapMode.None),_alphaMaskPaint);
                }
            }
        }
        finally {canvas.RestoreToCount(restoreCount);}
    }

    internal void ReleaseAlphaMasks()
    {
        if(_alphaLayers is { Count:>0 })
        {
            _releaseAlphaPending=true;
            return;
        }
        _releaseAlphaPending=false;
        _alphaImages?.Clear();_alphaImages=null;
        _alphaThresholdPaths?.Clear();_alphaThresholdPaths=null;
        _alphaMaskPaint?.Dispose();_alphaMaskPaint=null;
    }
}
