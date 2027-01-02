namespace FluentWinUI.Core;

public sealed partial class GroupMask
{
    private readonly byte[]? _alpha;
    internal int AlphaWidth { get; }
    internal int AlphaHeight { get; }
    internal byte HitThreshold { get; }
    internal ReadOnlySpan<byte> AlphaPixels => _alpha;

    private GroupMask(int width,int height,byte[] alpha,byte threshold)
    {
        _points=[];
        _alpha=alpha;AlphaWidth=width;AlphaHeight=height;HitThreshold=threshold;
    }

    /// <summary>Creates a reusable alpha mask from row-major 8-bit coverage (0 transparent, 255 opaque).
    /// 1–256 pixels per side, at most 4096 horizontal hit runs. The input is copied once.
    /// Artwork and pointer coordinates use nearest sampling; hitThreshold (1–255) sets
    /// which alpha samples accept input. Under the layer budget fallback these same
    /// samples remain as a binary clip. Native text editor groups retain their existing flattening.</summary>
    public static GroupMask Alpha(int width,int height,ReadOnlySpan<byte> coverage,byte hitThreshold=1)
    {
        if(width is <1 or >256) throw new ArgumentOutOfRangeException(nameof(width));
        if(height is <1 or >256) throw new ArgumentOutOfRangeException(nameof(height));
        if(hitThreshold==0) throw new ArgumentOutOfRangeException(nameof(hitThreshold));
        if(coverage.Length!=width*height) throw new ArgumentException("Supply one alpha byte per pixel.",nameof(coverage));
        int runs=0;
        for(int y=0;y<height;y++)
        {
            bool active=false;
            foreach(byte a in coverage.Slice(y*width,width))
            {
                if(a>=hitThreshold)
                {
                    if(!active && ++runs>4096) throw new ArgumentException("Alpha hit mask exceeds 4096 horizontal runs.",nameof(coverage));
                    active=true;
                }
                else active=false;
            }
        }
        return new(width,height,coverage.ToArray(),hitThreshold);
    }

    private bool AlphaContains(double x,double y)
    {
        int ix=Math.Clamp((int)(x*AlphaWidth),0,AlphaWidth-1);
        int iy=Math.Clamp((int)(y*AlphaHeight),0,AlphaHeight-1);
        return _alpha![iy*AlphaWidth+ix]>=HitThreshold;
    }

    private bool AlphaIntersects(double left,double top,double right,double bottom)
    {
        int l=Math.Clamp((int)Math.Floor(left*AlphaWidth),0,AlphaWidth-1);
        int t=Math.Clamp((int)Math.Floor(top*AlphaHeight),0,AlphaHeight-1);
        int r=Math.Clamp((int)Math.Ceiling(right*AlphaWidth),l+1,AlphaWidth);
        int b=Math.Clamp((int)Math.Ceiling(bottom*AlphaHeight),t+1,AlphaHeight);
        for(int y=t;y<b;y++)
            if (AlphaPixels.Slice(y*AlphaWidth+l,r-l).IndexOfAnyInRange(HitThreshold,byte.MaxValue)>=0) return true;
        return false;
    }
}
