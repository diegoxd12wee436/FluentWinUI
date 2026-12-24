using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

/// <summary>Translation in local DIPs and rotation around the centre of the visual.</summary>
public readonly record struct LayerPose(float X, float Y, float Degrees = 0)
{
    internal void Validate()
    {
        if (!float.IsFinite(X) || !float.IsFinite(Y) || !float.IsFinite(Degrees))
            throw new ArgumentOutOfRangeException(nameof(LayerPose));
    }
}

/// <summary>Records static content on a borrowed canvas. Poses are evaluated at edit time.</summary>
public sealed record VisualLayer(string Key, Action<SKCanvas, SKSize> Record,
    Func<SKSize, LayerPose>? Rest = null, Func<SKSize, LayerPose>? Hover = null,
    Func<SKSize, LayerPose>? Press = null, bool Required = true);

public sealed class VisualTemplate
{
    private readonly VisualLayer[] _layers;

    public VisualTemplate(params ReadOnlySpan<VisualLayer> layers)
    {
        _layers = layers.ToArray();
        Validate(_layers);
    }

    internal static void Validate(VisualLayer[] layers)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in layers)
        {
            ArgumentNullException.ThrowIfNull(layer);
            ArgumentException.ThrowIfNullOrWhiteSpace(layer.Key);
            ArgumentNullException.ThrowIfNull(layer.Record);
            if (!keys.Add(layer.Key)) throw new ArgumentException($"Duplicate visual layer '{layer.Key}'.");
        }
    }

    /// <summary>The caller owns the instance and disposes it after detaching its last consumer.</summary>
    public VisualInstance Create(float width, float height) => new(_layers, new(width, height));
}

public sealed class VisualEdit
{
    private readonly List<VisualLayer> _items;
    internal VisualEdit(VisualLayer[] layers) => _items = new(layers);
    internal VisualLayer[] Snapshot() => _items.ToArray();

    private int Index(string key)
    {
        int index = _items.FindIndex(item => item.Key == key);
        return index >= 0 ? index : throw new KeyNotFoundException($"Unknown visual layer '{key}'.");
    }

    public VisualLayer this[string key] => _items[Index(key)];

    public void Replace(VisualLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        int index = Index(layer.Key);
        if (_items[index].Required && !layer.Required)
            throw new InvalidOperationException($"Cannot make '{layer.Key}' optional.");
        _items[index] = layer;
    }

    public void Add(VisualLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        _items.Add(layer);
    }

    public void Remove(string key)
    {
        int index = Index(key);
        if (_items[index].Required) throw new InvalidOperationException($"Required visual layer '{key}'.");
        _items.RemoveAt(index);
    }

    public void Move(string key, int position)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)position, (uint)_items.Count);
        int index = Index(key);
        var item = _items[index];
        _items.RemoveAt(index);
        _items.Insert(position, item);
    }
}

/// <summary>One UI-thread visual. Decorations are clipped to the host and have no input or UIA nodes.</summary>
public sealed class VisualInstance : IDisposable, IVersionedDrawing
{
    private readonly record struct Part(SKPicture Picture, LayerPose Rest, LayerPose Hover, LayerPose Press);
    private readonly SKSize _size;
    private VisualLayer[] _layers;
    private Part[] _parts;
    private bool _disposed, _editing;
    public long Revision { get; private set; }
    public event Action? Changed;

    internal VisualInstance(VisualLayer[] layers, SKSize size)
    {
        if (!float.IsFinite(size.Width) || !float.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        _size = size;
        _layers = layers;
        _parts = Record(layers);
    }

    /// <summary>Validates and records the entire edit before publishing it. Use Changed to request a host repaint.</summary>
    public void Edit(Action<VisualEdit> configure)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(configure);
        if (_editing) throw new InvalidOperationException("Nested visual edits are not supported.");
        _editing = true;
        try
        {
            var draft = new VisualEdit(_layers);
            configure(draft);
            var next = draft.Snapshot();
            VisualTemplate.Validate(next);
            var prepared = Record(next);
            var previous = _parts;
            _parts = prepared;
            _layers = next;
            Revision++;
            Release(previous);
        }
        finally { _editing = false; }
        Changed?.Invoke();
    }

    private Part[] Record(VisualLayer[] layers)
    {
        var parts = new Part[layers.Length];
        try
        {
            for (int i = 0; i < parts.Length; i++)
            {
                var spec = layers[i];
                var rest = spec.Rest?.Invoke(_size) ?? default;
                var hover = spec.Hover?.Invoke(_size) ?? rest;
                var press = spec.Press?.Invoke(_size) ?? hover;
                rest.Validate();
                hover.Validate();
                press.Validate();
                using var recorder = new SKPictureRecorder();
                var canvas = recorder.BeginRecording(SKRect.Create(_size));
                spec.Record(canvas, _size);
                var picture = recorder.EndRecording() ?? throw new InvalidOperationException($"Cannot record '{spec.Key}'.");
                parts[i] = new(picture, rest, hover, press);
            }
            return parts;
        }
        catch
        {
            Release(parts);
            throw;
        }
    }

    internal void Draw(SkiaDrawingContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var canvas = context.Canvas;
        canvas.Scale(context.Width / _size.Width, context.Height / _size.Height);
        foreach (var part in _parts)
        {
            var state = context.Interaction;
            var pose = Blend(Blend(part.Rest, part.Hover, state.Hover), part.Press, state.Press);
            int saved = canvas.Save();
            canvas.Translate(pose.X, pose.Y);
            if (pose.Degrees != 0) canvas.RotateDegrees(pose.Degrees, _size.Width / 2, _size.Height / 2);
            canvas.DrawPicture(part.Picture);
            canvas.RestoreToCount(saved);
        }
    }

    private static LayerPose Blend(LayerPose a, LayerPose b, float t) =>
        new(float.Lerp(a.X, b.X, t), float.Lerp(a.Y, b.Y, t), float.Lerp(a.Degrees, b.Degrees, t));

    private static void Release(Part[] parts)
    {
        foreach (var part in parts) part.Picture?.Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_editing) throw new InvalidOperationException("Cannot dispose a visual during an edit.");
        _disposed = true;
        Release(_parts);
        _parts = [];
        _layers = [];
        Changed = null;
    }
}
