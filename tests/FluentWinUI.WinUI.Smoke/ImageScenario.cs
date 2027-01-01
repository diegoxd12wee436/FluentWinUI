using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Smoke;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using static FluentWinUI.Smoke.ImageFixtures;

namespace FluentWinUI.Tests;

internal sealed class ImageScenario
{
    private const int Frames = 120;
    private readonly Window _window;
    private readonly Grid _root = new();
    private readonly FluentSurface? _surface;
    private readonly ImageFixtures _files = new();
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly long[] _ticks = new long[Frames];
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(30) };
    private Grid? _target;
    private int _step = -20, _opened;
    private long _start, _requested, _frame, _bytes, _initial, _loaded, _peak;
    private double _opacity = 1, _scale, _firstMs, _firstCpu;
    private double _preloadMs;
    private TimeSpan _cpu;
    private bool _ready, _complete;
    private string? _error;

    internal static Window Open(FluentRenderBackend? backend) => new ImageScenario(backend)._window;

    private ImageScenario(FluentRenderBackend? backend)
    {
        if (backend.HasValue)
        {
            _surface = new() { RenderBackend = backend.Value, RenderProfile = FluentRenderProfile.Performance,
                Theme = FluentTheme.Light };
            _root.Children.Add(_surface);
        }
        _root.RequestedTheme = ElementTheme.Light;
        _window = new Window { Title = $"M4 · {backend?.ToString() ?? "Xaml"}", Content = _root };
        _window.AppWindow.Resize(new(780, 540));
        _timeout.Tick += (_, _) => Finish($"Timeout {_step}, opened {_opened}, {_error}");
        _window.Activate();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(450);
            _scale = _root.XamlRoot.RasterizationScale;
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling(ClientWidth * _scale), (int)Math.Ceiling(ClientHeight * _scale)));
            await Task.Delay(500);
            _timeout.Start();
            _process.Refresh();
            _initial = _process.PrivateMemorySize64;
            _frame = _surface?.RenderedFrameCount ?? 0;
            _cpu = _process.TotalProcessorTime;
            _start = Stopwatch.GetTimestamp();
            if (_surface is null)
            {
                var cards = new Canvas { Margin = new Thickness(24) };
                _root.Children.Add(cards);
                await Task.WhenAll(Enumerable.Range(0, Count).Select(i => AddCard(cards, i)));
            }
            else
            {
                if (Environment.GetEnvironmentVariable("FLUENT_PRELOAD_IMAGES") == "1")
                {
                    var results = await Task.WhenAll(_files.Paths.Select(path =>
                        _surface.PreloadImageAsync(path, Width, Height, ImageFit.Stretch, CancellationToken.None)));
                    if (results.Any(ok => !ok)) throw new InvalidOperationException("Preload failed.");
                    _preloadMs = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
                }
                _frame = _surface.RenderedFrameCount;
                _files.Build(_surface, () => _opacity);
            }
            if (!_complete) CompositionTarget.Rendering += Tick;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private async Task AddCard(Canvas cards, int i)
    {
        var card = new Grid { Width = Width, Height = Height };
        Canvas.SetLeft(card, (i % Columns) * (Width + Gap));
        Canvas.SetTop(card, (i / Columns) * (Height + Gap));
        cards.Children.Add(card);
        if (i == 12) _target = card;
        var layer = new Grid();
        card.Children.Add(layer);
        var compositor = ElementCompositionPreview.GetElementVisual(layer).Compositor;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Size = new(Width, Height);
        sprite.Brush = compositor.CreateColorBrush(Microsoft.UI.Colors.White);
        var shadow = compositor.CreateDropShadow();
        shadow.Offset = new(0, 4, 0);
        shadow.BlurRadius = 8;
        shadow.Opacity = .25f;
        sprite.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(layer, sprite);
        var image = new Image { Stretch = Stretch.Fill };
        card.Children.Add(image);
        image.ImageOpened += (_, _) => _opened++;
        image.ImageFailed += (_, args) => _error = args.ErrorMessage;
        using var file = File.OpenRead(_files.Paths[i]);
        using var stream = file.AsRandomAccessStream();
        if ((i & 1) == 0)
        {
            var png = new BitmapImage { DecodePixelWidth = (int)Math.Ceiling(Width * _scale) };
            image.Source = png;
            await png.SetSourceAsync(stream);
        }
        else
        {
            var svg = new SvgImageSource { RasterizePixelWidth = Width * _scale, RasterizePixelHeight = Height * _scale };
            image.Source = svg;
            var status = await svg.SetSourceAsync(stream);
            if (status != SvgImageSourceLoadStatus.Success) throw new InvalidOperationException(status.ToString());
        }
    }

    private void Tick(object? sender, object args)
    {
        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_error != null) throw new InvalidOperationException(_error);
            if (_surface is { } s)
            {
                if (s.RenderedFrameCount <= _frame) return;
                if (s.ActualRenderBackend != s.RenderBackend || s.GpuInitializationError != null || s.ImageBytes <= 0 ||
                    s.ProbeScene.Boxes.Length != 25 || s.ProbeScene.Boxes[^1].Bounds.Bottom > s.ActualHeight ||
                    s.ProbeScene.Boxes[^1].Bounds.Right > s.ActualWidth)
                    throw new InvalidOperationException($"Invalid gallery {s.ActualRenderBackend}, {s.ImageBytes}, {s.GpuInitializationError}");
            }
            else if (_opened != Count || _target!.Opacity != _opacity || _target.ActualWidth != Width) return;
            if (!_ready)
            {
                _firstMs = Stopwatch.GetElapsedTime(_start, now).TotalMilliseconds;
                _firstCpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
                _process.Refresh();
                _peak = _loaded = _process.PrivateMemorySize64;
                _ready = true;
            }
            if (_step == 0)
            {
                if (_surface is { } f) f.PaintedBoxes = f.UpdateDrawTicks = 0;
                _cpu = _process.TotalProcessorTime;
                _bytes = GC.GetAllocatedBytesForCurrentThread();
                _start = Stopwatch.GetTimestamp();
            }
            if (_step > 0)
            {
                _ticks[_step - 1] = now - _requested;
                if (_step % 30 == 0)
                {
                    _process.Refresh();
                    _peak = Math.Max(_peak, _process.PrivateMemorySize64);
                }
            }
            if (_step == Frames) { Finish(null); return; }
            _step++;
            _frame = _surface?.RenderedFrameCount ?? 0;
            _requested = Stopwatch.GetTimestamp();
            _opacity = (_step & 1) == 0 ? 1 : .5;
            if (_surface == null) _target!.Opacity = _opacity;
            else _surface.RequestPaintFrame();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Finish(string? error)
    {
        if (_complete) return;
        _complete = true;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - _bytes;
        double elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
        double cpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
        CompositionTarget.Rendering -= Tick;
        _timeout.Stop();
        Array.Sort(_ticks);
        double ms = 1000d / Stopwatch.Frequency;
        try
        {
            using var file = File.Create(Environment.GetEnvironmentVariable("FLUENT_UPDATE_REPORT")!);
            using var w = new Utf8JsonWriter(file);
            w.WriteStartArray();
            if (error != null) w.WriteStringValue(error);
            else
            {
                w.WriteStartObject();
                w.WriteString("mode", _surface?.ActualRenderBackend.ToString() ?? "Xaml");
                w.WriteString("gpu", _surface?.GpuRendererName);
                w.WriteString("case", "images");
                w.WriteNumber("steps", Frames);
                w.WriteNumber("scale", _scale);
                w.WriteNumber("firstMs", _firstMs);
                w.WriteNumber("firstCpu", _firstCpu);
                w.WriteNumber("preloadMs", _preloadMs);
                w.WriteNumber("cpuMs", cpu);
                w.WriteNumber("elapsedMs", elapsed);
                w.WriteNumber("p50Ms", _ticks[Frames / 2 - 1] * ms);
                w.WriteNumber("p95Ms", _ticks[Frames * 95 / 100 - 1] * ms);
                w.WriteNumber("p99Ms", _ticks[(Frames * 99 + 99) / 100 - 1] * ms);
                w.WriteNumber("bytes", allocated);
                w.WriteNumber("initial", _initial);
                w.WriteNumber("loaded", _loaded);
                w.WriteNumber("peak", _peak);
                if (_surface is { } s)
                {
                    w.WriteNumber("imageBytes", s.ImageBytes);
                    w.WriteNumber("gpuCache", s.GpuCacheBytes);
                    w.WriteNumber("painted", s.PaintedBoxes);
                    w.WriteNumber("drawMs", s.UpdateDrawTicks * ms);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        finally
        {
            _window.Close();
            _process.Dispose();
            _files.Dispose();
        }
    }
}
