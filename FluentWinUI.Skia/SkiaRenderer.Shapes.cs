using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly LruCache<string,SKPath> _shapePaths = new(64,static path => path.Dispose());
    private readonly LruCache<(SKPoint,SKPoint,SKPoint,SKPoint,bool),SKPath> _curves = new(64,static path => path.Dispose());
    private readonly LruCache<string,string> _svgPaths = new(64);

    internal SKPath CurvePath(SKPoint a, SKPoint b, SKPoint c, SKPoint d, bool quadratic)
    {
        var key = (a,b,c,d,quadratic);
        if (_curves.TryGetValue(key,out var path)) return path;
        using var builder = new SKPathBuilder();
        builder.MoveTo(a);
        if (quadratic) builder.QuadTo(b,d);
        else builder.CubicTo(b,c,d);
        path = builder.Detach();
        _curves.Add(key,path);
        return path;
    }

    // Each fixed recipe owns a private vertex snapshot. Native paths belong to one renderer,
    // so the same recipe can survive eviction, remounts and renderer disposal.
    private LruCache<(SKPoint[], bool), SKPath>? _fixedPaths;

    internal SKPath FixedPath(SKPoint[] vertices, bool closed)
    {
        var cache = _fixedPaths ??= new(64, static path => path.Dispose());
        var key = (vertices, closed);
        if (cache.TryGetValue(key, out var path)) return path;
        using var builder = new SKPathBuilder();
        builder.AddPoly(vertices.AsSpan(), closed);
        path = builder.Detach();
        cache.Add(key, path);
        return path;
    }

    internal SKPath ShapePath(string data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(data);
        if (_shapePaths.TryGetValue(data,out var path)) return path;
        path = SKPath.ParseSvgPathData(data) ?? throw new FormatException("Invalid SVG path.");
        _shapePaths.Add(data,path);
        return path;
    }

    internal void ShapeGradient(SKCanvas canvas, SKRect rect, float radius, LinearGradient fill) =>
        DrawGradient(canvas,rect,new ElementCornerRadii(radius),fill);

    internal void ShapeSvg(SKCanvas canvas, SKRect rect, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (rect.IsEmpty) return;
        if (!_svgPaths.TryGetValue(path,out var full))
        {
            full = Path.GetFullPath(path,AppContext.BaseDirectory);
            _svgPaths.Add(path,full);
        }
        var style = new ElementStyle { Image = new ElementImage(full,ImageFit.Contain) };
        DrawImage(canvas,rect,canvas.TotalMatrix.MapRect(rect),style,0);
    }
}
