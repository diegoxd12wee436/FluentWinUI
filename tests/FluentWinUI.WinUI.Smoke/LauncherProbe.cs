using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;

namespace FluentWinUI.Tests;

internal static class LauncherProbe
{
    internal static FluentWindow Open(FluentRenderBackend backend)
    {
        var window = new LauncherWindow { RenderBackend = backend };
        window.Activate();
        _ = VerifyAsync(window);
        return window;
    }

    private static async Task VerifyAsync(LauncherWindow window)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"FluentWinUI-launcher-{Environment.ProcessId}");
        Directory.CreateDirectory(folder);
        string report;
        try
        {
            var surface = (FluentSurface)window.Content;
            var scene = surface.ProbeScene;
            LayoutBox Box(string id) => scene.Boxes.ToArray().Single(b => b.Node.Id == id);
            await WaitAsync(() => window.RenderedFrameCount > 0 && surface.ActualWidth > 0, "first frame");
            Capture(scene, surface, folder, prepared: false);
            const string copper = "La puerta de cobre", signal = "Señales del abismo", outpost = "Refugio al anochecer";
            float center = Box(signal).Bounds.X;
            async Task Key(FluentKey key, string id)
            {
                Require(scene.HandleKey(key), $"unhandled {key}");
                await WaitAsync(() => Box(id).Bounds.X == center && scene.Focused?.Id == id, key.ToString());
            }
            Require(scene.FocusNode(Box(signal).Node), "focus journal");
            await Key(FluentKey.Right, outpost);
            await Key(FluentKey.Right, copper);
            await Key(FluentKey.End, outpost);
            await Key(FluentKey.Home, copper);
            await Key(FluentKey.Left, outpost);
            var entry = Box(outpost).Bounds;
            float x = entry.X + entry.Width / 2, y = entry.Y + entry.Height / 2;
            Require(scene.PressPointer(x, y), "press journal");
            scene.MovePointer(x + 80, y);
            await WaitAsync(() => Box(outpost).Bounds.X > center, "drag offset");
            Require(scene.ReleasePointer(x + 80, y) is null, "drag must suppress click");
            scene.LeavePointer();
            await WaitAsync(() => Box(signal).Bounds.X == center, "drag selection");
            await Dialog(signal, "Señales del abismo");
            await Dialog("Bitácora", "Bitácora de expediciones");
            await Dialog("Perfil", "Nora Vela");
            if (scene.Boxes.ToArray().Any(b => b.Node.Id == "open-profile"))
                await Dialog("open-profile", "Nora Vela");
            await Dialog("Jugar", "Umbral de cobre");
            int requests = 0;
            void Changed() => requests++;
            scene.LayoutInvalidated += Changed;
            await Dialog("prepare", "Umbral de cobre", confirm: true);
            scene.LayoutInvalidated -= Changed;
            Require(requests > 0, "preparing a game must refresh the status");
            Capture(scene, surface, folder, prepared: true);
            var initial = window.ActualRenderBackend;
            var target = initial == FluentRenderBackend.Gpu ? FluentRenderBackend.Raster : FluentRenderBackend.Gpu;
            await Dialog("Ajustes", "Ajustes de Cantera", confirm: true);
            await WaitAsync(() => window.RenderBackend == target && window.ActualRenderBackend is not null,
                "apply backend setting");
            Require(window.ActualRenderBackend == target || window.GpuInitializationError is not null,
                "unexpected renderer fallback");
            report = $"PASS. {initial} to {window.ActualRenderBackend}. Responsive layout, keyboard, drag, dialogs, focus, status and themes. {folder}";

            async Task Dialog(string id, string title, bool confirm = false)
            {
                var node = Box(id).Node;
                Require(scene.FocusNode(node) && scene.Activate(node), $"activate {id}");
                ContentDialog? Current() => VisualTreeHelper.GetOpenPopupsForXamlRoot(surface.XamlRoot)
                    .Select(p => Find<ContentDialog>(p.Child)).FirstOrDefault(d => d is not null);
                // The popup can expose its title before WinUI materializes the dialog content.
                await WaitAsync(() => Current() is { IsLoaded: true } open &&
                    open.Title?.ToString() == title &&
                    (id != "Ajustes" || Find<ComboBox>(open) is { IsLoaded: true }) &&
                    (!confirm || Find<Button>(open, "PrimaryButton") is { IsLoaded: true }),
                    $"load controls for {title}");
                var dialog = Current()!;
                if (id == "Ajustes")
                {
                    var picker = Find<ComboBox>(dialog)!;
                    foreach (var theme in new[] { FluentTheme.Light, FluentTheme.Dark })
                    {
                        picker.SelectedIndex = (int)theme;
                        var colors = theme == FluentTheme.Dark ? FluentPalette.Dark : FluentPalette.Light;
                        await WaitAsync(() => window.Theme == theme &&
                            window.Palette[ThemeColor.Text] == colors[ThemeColor.Text], $"apply {theme}");
                    }
                }
                if (confirm)
                {
                    var button = Find<Button>(dialog, "PrimaryButton")!;
                    var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
                    ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
                }
                else dialog.Hide();
                await WaitAsync(() => Current() is null && scene.Focused?.Id == id &&
                    node.AsyncAction?.Status != ActivationStatus.Running, $"close {title}");
            }
        }
        catch (Exception error)
        {
            report = $"FAIL. {error}";
            Environment.ExitCode = 1;
        }
        await File.WriteAllTextAsync(folder + ".txt", report);
        window.Close();
    }

    // Draw the same mounted nodes at fixed DIP sizes, independent of the desktop DPI and cursor.
    private static void Capture(RenderScene scene, FrameworkElement host, string folder, bool prepared)
    {
        using var renderer = new SkiaRenderer();
        var palette = scene.Palette;
        scene.LeavePointer();
        scene.ClearFocus();
        scene.FinishAnimations();
        foreach (var (name, colors) in new[] { ("light", FluentPalette.Light), ("dark", FluentPalette.Dark) })
        {
            scene.Palette = colors;
            foreach (int width in new[] { 480, 569, 570, 849, 850, 1100 })
            {
                int height = width == 480 ? 460 : 652;
                scene.Arrange(width, height, renderer);
                bool Has(string id) => scene.Boxes.ToArray().Any(b => b.Node.Id == id);
                Require(Has("pilot-card") == (width >= 850) && Has("expedition-status") == (width >= 570),
                    $"responsive thresholds at {width}");
                using var image = new SKBitmap(width, height);
                using var canvas = new SKCanvas(image);
                var bg = colors[ThemeColor.SurfaceInset];
                canvas.Clear(new SKColor(bg.Red, bg.Green, bg.Blue, bg.Alpha));
                renderer.Draw(canvas, scene);
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Path.Combine(folder, $"{name}-{width}-{prepared}.png"), data.ToArray());
            }
        }
        scene.Palette = palette;
        scene.Arrange((float)host.ActualWidth, (float)host.ActualHeight, renderer);
    }

    private static T? Find<T>(DependencyObject? root, string? name = null) where T : FrameworkElement
    {
        if (root is null) return null;
        if (root is T match && (name is null || match.Name == name)) return match;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Find<T>(VisualTreeHelper.GetChild(root, i), name) is { } found) return found;
        return null;
    }

    private static async Task WaitAsync(Func<bool> check, string step)
    {
        for (int i = 0; i < 150; i++)
        {
            if (check()) return;
            await Task.Delay(30);
        }
        throw new TimeoutException(step);
    }

    private static void Require(bool condition, string step)
    {
        if (!condition) throw new InvalidOperationException(step);
    }
}
