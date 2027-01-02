using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

/// <summary>Loads the alpha channel of a small local PNG once. Keep the resulting
/// GroupMask and reuse it for multiple elements; no per-frame file decode or GPU readback.</summary>
public static class ImageMask
{
    public static GroupMask Load(string path,byte hitThreshold=1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if(hitThreshold==0) throw new ArgumentOutOfRangeException(nameof(hitThreshold));
        path=Path.GetFullPath(path,AppContext.BaseDirectory);
        using var file=File.OpenRead(path);
        if(file.Length>2*1024*1024) throw new ArgumentException("Mask PNG must be at most 2 MiB.",nameof(path));
        using var codec=SKCodec.Create(file) ?? throw new ArgumentException("Invalid mask PNG.",nameof(path));
        var info=codec.Info;
        if(codec.EncodedFormat!=SKEncodedImageFormat.Png || info.Width is <1 or >256 || info.Height is <1 or >256)
            throw new ArgumentException("Use a PNG with 1–256 pixels on each side.",nameof(path));
        var rgba=new byte[info.Width*info.Height*4];
        if(codec.GetPixels(new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,SKAlphaType.Unpremul),rgba)!=SKCodecResult.Success)
            throw new ArgumentException("Unable to read mask PNG coverage.",nameof(path));
        var alpha=new byte[info.Width*info.Height];
        for(int i=0;i<alpha.Length;i++)alpha[i]=rgba[4*i+3];
        return GroupMask.Alpha(info.Width,info.Height,alpha,hitThreshold);
    }
}
