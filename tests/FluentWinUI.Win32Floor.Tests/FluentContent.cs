using System.Runtime.InteropServices;
using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

/// <summary>Test-only CPU surface using the same normal ScrollScenario Fluent content.</summary>
internal sealed class FluentContent : IDisposable
{
    private const int Width=528,Height=448,RowCount=100_000,RowHeight=38,ViewHeight=400;
    private static readonly SKColor Background=new(248,248,248);
    private readonly SkiaRenderer _renderer=new();
    private readonly RenderScene _scene=new(){Palette=FluentPalette.Light};
    private readonly SKSurface _surface;
    private readonly SKPixmap _pixels;
    private readonly int _dpi,_width,_height;
    private readonly float _scale;
    private readonly RenderNode _owner;
    private static string Label(int index)=>$"Elemento {index+1:D6}";

    internal FluentContent(int dpi)
    {
        _dpi=dpi;_scale=dpi/96f;
        _width=(int)Math.Ceiling(Width*_scale);_height=(int)Math.Ceiling(Height*_scale);
        _surface=SKSurface.Create(new SKImageInfo(_width,_height,SKColorType.Bgra8888,SKAlphaType.Premul))
            ??throw new InvalidOperationException("Cannot allocate the CPU surface.");
        _pixels=_surface.PeekPixels()??throw new InvalidOperationException("CPU pixels unavailable.");
        if(_pixels.RowBytes!=_width*4)throw new InvalidOperationException("Unexpected bitmap stride.");
        static FluentElement Row(string color)=>FluentElement.Button("row").TextAlign(TextAlignment.Left)
            .Font("Segoe UI",15).TextColor("#202020").OnClick(static ()=>{}).Background(color);
        _scene.Mount(FluentElement.VirtualTextList("activity",RowCount,RowHeight,Label,Row("#FFFFFF"),
            Row("#F2F2F2"),cachePixels:false).Margin(24).Height(ViewHeight));
        _scene.Arrange(Width,Height,_renderer);
        _owner=_scene.ScrollViewports[0].Node;
        if(!_scene.FocusNode(_owner))throw new InvalidOperationException("Cannot focus list.");
    }

    internal void Render(int step)
    {
        _scene.ScrollTo(_owner,step*RowHeight);
        _scene.Arrange(Width,Height,_renderer);
        var viewport=_scene.ScrollViewports[0];
        int first=-1,last=-1,visible=0;
        foreach(ref readonly var box in _scene.Boxes[1..])
        {
            if(box.Bounds.Bottom<=viewport.Bounds.Y || box.Bounds.Y>=viewport.Bounds.Bottom)continue;
            int index=int.Parse(box.Node.Id.AsSpan(4));
            if(first<0)first=index;
            last=index;visible++;
            if((step==0||step==720||step==43)&&
               (box.Node.Text!=Label(index)||box.Bounds.Height!=RowHeight||
                Math.Abs(box.Bounds.Width-viewport.Bounds.Width)>.01))
                throw new InvalidOperationException("Row content mismatch.");
        }
        if(viewport.Offset!=step*RowHeight||viewport.MaximumOffset!=RowCount*RowHeight-ViewHeight||
            viewport.Bounds.Width!=480||viewport.Bounds.Height!=400||
            first!=step||last!=step+10||visible!=11||_scene.Boxes.Length>513)
            throw new InvalidOperationException($"Virtualization mismatch {step}: {first}-{last} visible {visible}.");
        var canvas=_surface.Canvas;
        canvas.ResetMatrix();canvas.Scale(_scale);
        canvas.Clear(Background);
        _renderer.Draw(canvas,_scene);
    }

    internal void PaintTo(nint hdc,int step)
    {
        Render(step);
        var info=new BitmapInfoHeader { Size=40,Width=_width,Height=-_height,Planes=1,BitCount=32,
            ImageSize=(uint)(_width*_height*4) };
        int copied=StretchDIBits(hdc,0,0,_width,_height,0,0,_width,_height,
            _pixels.GetPixels(),ref info,0,0x00CC0020);
        if(copied is 0 or -1)throw new InvalidOperationException("Cannot copy the CPU pixels to the HWND.");
    }

    internal object[] VerifyPixels()
    {
        using var reference=new FluentContent(_dpi);
        var checks=new List<object>();
        foreach(int step in new[]{0,43,720})
        {
            Render(step);reference.Render(step);
            var actual=_pixels.GetPixelSpan();
            if(!actual.SequenceEqual(reference._pixels.GetPixelSpan()))
                throw new InvalidOperationException($"CPU surface differs from fresh full renderer at {step}.");
            checks.Add(new {step,sha256=Convert.ToHexString(SHA256.HashData(actual)),width=_width,height=_height});
        }
        return checks.ToArray();
    }

    public void Dispose()
    {
        _pixels.Dispose();_surface.Dispose();_renderer.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;public int Width,Height;public ushort Planes,BitCount;
        public uint Compression,ImageSize;public int XPelsPerMeter,YPelsPerMeter;public uint ClrUsed,ClrImportant;
    }

    [DllImport("gdi32.dll")]
    private static extern int StretchDIBits(nint hdc,int xDest,int yDest,int destWidth,int destHeight,
        int xSrc,int ySrc,int srcWidth,int srcHeight,nint bits,ref BitmapInfoHeader info,uint usage,uint rop);
}
