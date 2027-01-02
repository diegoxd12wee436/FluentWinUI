using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace FluentWinUI.Hosting;

/// <summary>Physical Windows gate: --compare-apply-host --raster or --gpu.
/// Emits a machine-readable report; the test runner must require pass=true.</summary>
internal static class ApplyHostScenario
{
    internal static Window Open(FluentRenderBackend backend)
    {
        var window = new Window { Title = "Goal 11A · Apply host" };
        _ = RunAsync(window, backend);
        return window;
    }

    private static async Task RunAsync(Window window, FluentRenderBackend backend)
    {
        var checks = new List<string>();
        var observedBackends = new List<string>();
        var (packageFullName, packageIdentityStatus) = ReadPackageIdentity();
        void RecordBackend(FluentHost host)
        {
            CheckBackend(host, backend);
            observedBackends.Add(host.ActualRenderBackend?.ToString() ?? "None");
        }
        var path = Environment.GetEnvironmentVariable("FLUENT_APPLY_HOST_REPORT") ??
            Path.Combine(Path.GetTempPath(), $"FluentApplyHost-{Environment.ProcessId}.json");
        string SerializeReport(string? failure) => JsonSerializer.Serialize(
            new ApplyHostReport(failure is null, backend.ToString(), observedBackends, Environment.ProcessId,
                packageFullName, packageIdentityStatus, checks, failure), ApplyHostJson.Default.ApplyHostReport);

        void Checkpoint(string description)
        {
            checks.Add(description);
            File.WriteAllText(path, SerializeReport("In progress"));
        }
        Window? independent = null;
        string? error = null;
        try
        {
            int clicks = 0;
            Throws<InvalidOperationException>(() => Fluent.Text("Invalid").Place(left: 8).Apply(window), "Invalid root Place rejected before attaching host");
            Require(window.Content is null, "Invalid root Apply leaves empty Window unchanged");
            var nativeControl = new UserControl { Content = new Grid() };
            var occupiedGrid = (Grid)nativeControl.Content;
            occupiedGrid.Children.Add(new TextBlock { Text = "Native" });
            Throws<InvalidOperationException>(() => nativeControl.SetFluentContent(Fluent.Text("Invalid").Place(top: 8)),
                "Invalid root replacement rejected");
            Require(ReferenceEquals(nativeControl.Content, occupiedGrid) && occupiedGrid.Children.Count == 1,
                "Invalid root replacement preserves occupied native content");
            var first = FluentElement.Button("Save", () => clicks++, id: "save").Size(140, 44).Apply(window);
            var second = UI.Text("Second", id: "second").Apply(window);
            var automatic = UI.Text("Automatic ID").Apply(window);
            Require(automatic.Id?.StartsWith("@auto:", StringComparison.Ordinal) == true, "Automatic attached ID");
            var host = first.Host ?? throw new InvalidOperationException("Missing host");
            host.RenderBackend = backend;
            host.RenderProfile = FluentRenderProfile.Performance;
            Require(ReferenceEquals(window.Content, host) && ReferenceEquals(second.Host, host), "Window reuses one host");
            Require(first.Id == "save" && window.Title == "Goal 11A · Apply host", "Handle ID and native title preserved");
            Throws<InvalidOperationException>(() => FluentElement.Panel("save").Apply(window), "Duplicate root ID");
            Throws<InvalidOperationException>(() => Fluent.Text("Invalid").Place(left: 8).Apply(window), "Invalid root on existing host");
            Throws<InvalidOperationException>(() => host.Mount(Fluent.Text("Invalid").Place(left: 8)), "Invalid Mount on existing host");
            Require(ReferenceEquals(window.Content, host), "Invalid mutations retain existing host");
            window.AppWindow.Resize(new(760, 580));
            window.Activate();
            await WaitAsync(() => Ready(host,backend,"second"));
            RecordBackend(host);
            Require(first.TryFocus() && host.Surface.ProbeScene.Focused?.Id == "save", "Handle focuses exact node");
            Require(host.Surface.ProbeScene.ActivateFocused(FluentKey.Enter) && clicks == 1, "Logical activation");
            UI.Text("Third", id: "third").Apply(window);
            // Deliberately no dispatcher wait between append and update on
            // an already-rendered host with previous Boxes.
            host.UpdateText("third", "Third updated immediately");
            Require(host.Surface.ProbeScene.Boxes.ToArray().Any(b =>
                b.Node.Id == "third" && b.Node.Text == "Third updated immediately"),
                "Immediate UpdateText after Apply uses current layout");
            await WaitAsync(() => HasNode(host, "third"));
            Require(host.Surface.ProbeScene.Focused?.Id == "save" && HasNode(host, "second"), "Append preserves old roots and focus");
            Checkpoint("append, duplicate ID, exact handle, keyboard, native Window");

            var crossThread = await Task.Run(() =>
            {
                try { UI.Text("wrong-thread",id:"wrong-thread").Apply(window); }
                catch (InvalidOperationException ex) { return ex.Message.Contains("UI thread", StringComparison.Ordinal); }
                return false;
            });
            Require(crossThread && !HasNode(host, "wrong-thread"), "Explicit cross-thread rejection");
            host.Mount(FluentElement.Button("Replacement", () => clicks++, id: "save"));
            await WaitAsync(() => HasNode(host, "save") && !HasNode(host, "third"));
            Require(!first.TryFocus(), "Replacement invalidates old handle even with same ID");
            int builds = 0;
            host.Compose(() => UI.Text($"Revision {++builds}", id: "revision"));
            await WaitAsync(() => HasNode(host, "revision"));
#if DEBUG
            FluentHotReload.UpdateApplication(null);
            await WaitAsync(() => builds == 2 && HasNode(host, "revision"));
#endif
            UI.Text("Added", id: "added").Apply(host);
#if DEBUG
            FluentHotReload.UpdateApplication(null);
            await Task.Delay(160);
            Require(builds == 2 && HasNode(host, "added"), "Append cancels stale Hot Reload composition registration");
#endif
            host.Unmount();
            await WaitAsync(() => host.Surface.ProbeScene.Boxes.IsEmpty);
            Require(ReferenceEquals(window.Content,host), "Unmount preserves host object");
            // Fixed viewport ensures append cannot change its viewport size.
            host.Mount(FluentElement.Panel("scroll-slot").Size(220,120).Scroll(ScrollAxis.Vertical)
                .Child(FluentElement.Panel("long").Height(600)));
            await WaitAsync(() => host.Surface.ProbeScene.ScrollViewports.Length == 1);
            host.Surface.ScrollProbeTo(120);
            await WaitAsync(() => host.Surface.ProbeScene.ScrollViewports[0].Offset == 120);
            UI.Text("After scroll",id:"after-scroll").Apply(host);
            await WaitAsync(() => HasNode(host,"after-scroll"));
            Require(host.Surface.ProbeScene.ScrollViewports[0].Offset == 120,"Append preserves a fixed viewport scroll offset");
            Checkpoint("thread affinity, Mount, Compose, Hot Reload, Unmount, scroll retention");

            // Diagnostic only: distinguish retained private peer-cache entries
            // from leak claims involving native UIA clients or the GC.
            int cachePeak = 0, cacheLast = -1;
            for (int sample = 0; sample < 24; sample++)
            {
                string id = $"peer-sample-{sample}";
                host.Mount(FluentElement.Button(id));
                Require(host.FocusElement(id), "Peer lifetime sample focused");
                var current = host.Surface.ProbeScene.Boxes.ToArray().Single(box => box.Node.Id == id).Node;
                cacheLast = host.Surface.ProbeCacheVisibleAutomationPeer(current);
                cachePeak = Math.Max(cachePeak, cacheLast);
            }
            int cacheAfterGetChildren = host.Surface.ProbePruneAutomationPeers();
            Checkpoint($"peer cache lifetime diagnostic: peak={cachePeak}, last={cacheLast}, after GetChildren={cacheAfterGetChildren}; native client/GC retention not inferred");

            host.Theme = FluentTheme.Light;
            var customThemes = new FluentThemeSet(
                FluentPalette.Light.With((ThemeColor.Surface, "#F0EAFE"), (ThemeColor.AccentButton, "#583CCE")),
                FluentPalette.Dark.With((ThemeColor.Surface, "#1B172A"), (ThemeColor.AccentButton, "#AD96FF")));
            var beforeTheme = host.Surface.ProbeScene.Boxes[0].Node;
            bool systemContrast = host.Palette.IsHighContrast;
            void RequirePalette(FluentPalette expected, string message) =>
                Require(systemContrast ? host.Palette.IsHighContrast : ReferenceEquals(host.Palette, expected), message);
            int paletteChanges = 0;
            EventHandler changed = (_, _) => paletteChanges++;
            host.PaletteChanged += changed;
            try
            {
                host.ThemeSet = customThemes;
                RequirePalette(customThemes.Light,
                    "ThemeSet supplies the effective light palette");
                host.Theme = FluentTheme.Dark;
                RequirePalette(customThemes.Dark,
                    "Changing mode selects the dark palette without recomposing");
                host.PaletteOverride = FluentPalette.Light;
                RequirePalette(FluentPalette.Light,
                    "Fixed override takes priority unless system contrast is active");
                host.PaletteOverride = null;
                RequirePalette(customThemes.Dark,
                    "Resetting fixed override returns to ThemeSet");
                Require(ReferenceEquals(host.Surface.ProbeScene.Boxes[0].Node, beforeTheme), "Theme leaves the mounted node intact");
                if (!systemContrast)
                    Require(paletteChanges == 4, "Four effective palette changes");
            }
            finally { host.PaletteChanged -= changed; }
            int detachedCount = paletteChanges;
            host.Theme = FluentTheme.Light;
            host.ThemeSet = null;
            Require(paletteChanges == detachedCount, "Unsubscribed PaletteChanged handler receives no notifications");
            RequirePalette(FluentPalette.Light,
                "Null ThemeSet restores the built-in palette");
            Checkpoint("per-host ThemeSet, mode changes, fixed override, system contrast and detached handler");

            // A started action must cancel when this real host leaves the visual tree.
            var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Mount(FluentElement.Button("work").OnClickAsync(async token =>
            {
                started.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { cancelled.TrySetResult(); }
            }));
            await WaitAsync(() => HasNode(host, "work"));
            var work = host.Surface.ProbeScene.Boxes.ToArray().Single(b => b.Node.Id == "work").Node;
            Require(host.Surface.ProbeScene.Activate(work), "Start async action");
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var native = new Grid();
            var nativeButton = new Microsoft.UI.Xaml.Controls.Button { Content = "Native" };
            var slot = new Grid();
            native.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            native.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(slot,1);
            native.Children.Add(nativeButton);
            native.Children.Add(slot);
            window.Content = native;
            await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await WaitAsync(() => !host.IsLoaded && native.IsLoaded);
            Require(!first.TryFocus(), "Old handle cannot focus a detached host");
            Require(nativeButton.Focus(FocusState.Programmatic), "Native control receives focus");
            Throws<InvalidOperationException>(() => UI.Text("Reject").Apply(window), "Reject occupied Window");
            Throws<InvalidOperationException>(() => UI.Text("Reject").Apply(native), "Reject complex Grid");
            var defined = new Grid();
            defined.ColumnDefinitions.Add(new ColumnDefinition());
            Throws<InvalidOperationException>(() => UI.Text("Reject").Apply(defined), "Reject empty Grid with definitions");
            Require(defined.Children.Count == 0 && ReferenceEquals(window.Content,native) && native.Children.Count == 2,
                "Rejected applies leave native content untouched");
            var slotHandle = UI.Text("Slot",id:"slot-text").Apply(slot);
            var slotHost = slotHandle.Host ?? throw new InvalidOperationException("Missing slot host");
            slotHost.RenderBackend = backend;
            var slotSecond = FluentElement.Button("slot-action").Apply(slot);
            await WaitAsync(() => Ready(slotHost,backend,"slot-action"));
            Require(ReferenceEquals(slotSecond.Host,slotHost) && slot.Children.Count == 1 &&
                ReferenceEquals(native.Children[0],nativeButton) && Grid.GetRow(slot)==1, "Slot preserves Grid identity and native siblings");
            Require(ReferenceEquals(FocusManager.GetFocusedElement(native.XamlRoot), nativeButton),
                "Embedded loaded host does not steal native focus");
            RecordBackend(slotHost);
            Checkpoint("action cancellation on unload, native occupancy, mixed Grid slot, no focus steal");

            // Verify Window placeholders are reused, and independent windows get independent scenes.
            independent = new Window { Content = new Grid(), Title = "Independent" };
            var placeholder = (Grid)independent.Content;
            var otherHandle = UI.Text("Other", id: "other").Apply(independent);
            var otherHost = otherHandle.Host ?? throw new InvalidOperationException("Missing independent host");
            var otherSecond = UI.Text("Other2", id: "other2").Apply(independent);
            otherHost.RenderBackend = backend;
            Require(ReferenceEquals(independent.Content,placeholder) && placeholder.Children.Count == 1 &&
                ReferenceEquals(otherSecond.Host,otherHost) && !ReferenceEquals(slotHost,otherHost), "Empty Grid placeholder reused; independent scenes");
            independent.Activate();
            await WaitAsync(() => Ready(otherHost,backend,"other2"));
            Require(!HasNode(slotHost,"other") && !HasNode(otherHost,"slot-text"), "No cross-window content");
            otherHost.Theme = FluentTheme.Dark;
            Require(slotHost.Theme != otherHost.Theme, "No cross-window theme");
            independent.Close();
            independent = null;
            Checkpoint("simultaneous windows, independent scene/theme, placeholder identity");

            var frame = new Frame();
            window.Content = frame;
            Require(frame.Navigate(typeof(ApplyHostProbePage)), "Navigate to native Page");
            var page = (ApplyHostProbePage)frame.Content;
            var pageFirst = UI.Text("Page",id:"page-first").Apply(page);
            var pageHost = pageFirst.Host ?? throw new InvalidOperationException("Missing Page host");
            pageHost.RenderBackend = backend;
            var pageSecond = UI.Text("Page2",id:"page-second").Apply(page);
            await WaitAsync(() => Ready(pageHost,backend,"page-second"));
            Require(ReferenceEquals(pageFirst.Host,pageSecond.Host) && ReferenceEquals(frame.Content,page)
                && frame.CurrentSourcePageType == typeof(ApplyHostProbePage), "Page hosted in native Frame; navigation intact");
            Require(frame.Navigate(typeof(ApplyHostOtherPage)) && frame.CanGoBack, "Native navigation stack");
            frame.GoBack();
            await WaitAsync(() => ReferenceEquals(frame.Content,page) && pageHost.IsLoaded && HasNode(pageHost,"page-first"));
            Checkpoint("native Page navigation/cache and reload");

            var control = new UserControl();
            var controlSlot = new Grid();
            control.Content = controlSlot;
            var controlHandle = UI.Text("UserControl",id:"control").Apply(control);
            var controlHost = controlHandle.Host ?? throw new InvalidOperationException("Missing UserControl host");
            controlHost.RenderBackend = backend;
            Require(ReferenceEquals(control.Content,controlSlot) && controlSlot.Children.Count == 1,
                "UserControl reuses empty placeholder");
            window.Content = control;
            await WaitAsync(() => Ready(controlHost,backend,"control"));
            var replacement = control.SetFluentContent(UI.Text("New",id:"new-control"));
            Require(ReferenceEquals(controlHost,replacement), "Explicit replacement reuses existing UserControl host");
            await WaitAsync(() => HasNode(controlHost,"new-control") && !HasNode(controlHost,"control"));

            var occupiedControl = new UserControl { Content = nativeButton = new Microsoft.UI.Xaml.Controls.Button { Content = "Native" } };
            Throws<InvalidOperationException>(() => UI.Text("Reject").Apply(occupiedControl), "Reject occupied UserControl");
            Require(ReferenceEquals(occupiedControl.Content,nativeButton), "Native UserControl untouched");
            var explicitHost = occupiedControl.SetFluentContent(UI.Text("Explicit",id:"explicit"));
            Require(ReferenceEquals(occupiedControl.Content,explicitHost), "Explicit SetFluentContent replaces occupied content");
            window.Content = occupiedControl;
            explicitHost.RenderBackend = backend;
            await WaitAsync(() => Ready(explicitHost,backend,"explicit"));
            var final = window.SetFluentContent(UI.Text("Final",id:"final"));
            Require(ReferenceEquals(window.Content,final), "Explicit Window replacement");
            final.RenderBackend=backend;
            await WaitAsync(() => Ready(final,backend,"final"));
            RecordBackend(final);
            Checkpoint("UserControl, explicit replacement, direct FluentHost");
        }
        catch (Exception ex) { error = ex.ToString(); }
        finally
        {
            independent?.Close();
            // Report path established before the first operation.
            File.WriteAllText(path, SerializeReport(error));
            window.Close();
        }
    }

    // Observe the actual process package identity, not the launch profile's name.
    // APPMODEL_ERROR_NO_PACKAGE (15700) is expected for unpackaged execution.
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentPackageFullName(ref uint length, System.Text.StringBuilder? name);

    private static (string? Name, int Status) ReadPackageIdentity()
    {
        uint length = 0;
        int status = GetCurrentPackageFullName(ref length, null);
        if (status != 122 || length == 0 || length > 32768) return (null, status);
        var builder = new System.Text.StringBuilder((int)length);
        status = GetCurrentPackageFullName(ref length, builder);
        return (status == 0 ? builder.ToString() : null, status);
    }

    private static bool Ready(FluentHost host, FluentRenderBackend backend, string id) =>
        host.RenderedFrameCount > 0 && host.LastRenderError == null &&
        (backend == FluentRenderBackend.Auto || host.ActualRenderBackend == backend) &&
        HasNode(host,id);

    private static bool HasNode(FluentHost host, string id) =>
        host.Surface.ProbeScene.Boxes.ToArray().Any(box => box.Node.Id == id);

    private static void CheckBackend(FluentHost host, FluentRenderBackend mode) =>
        Require((mode == FluentRenderBackend.Auto || host.ActualRenderBackend == mode) &&
            host.LastRenderError == null, $"Unexpected backend {host.ActualRenderBackend}: {host.LastRenderError}");

    private static async Task WaitAsync(Func<bool> predicate)
    {
        var start = Stopwatch.StartNew();
        while (!predicate())
        {
            if (start.Elapsed > TimeSpan.FromSeconds(12)) throw new TimeoutException("Host readiness condition timed out");
            await Task.Delay(30);
        }
    }

    private static void Require(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
    }

    private static void Throws<T>(Action action, string description) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(description);
    }
}

public sealed partial class ApplyHostProbePage : Page
{
    public ApplyHostProbePage() => InitializeComponent();
}

public sealed partial class ApplyHostOtherPage : Page { public ApplyHostOtherPage() => InitializeComponent(); }

internal sealed record ApplyHostReport(bool pass, string backend, List<string> observedBackends, int pid,
    string? packageFullName, int packageIdentityStatus, List<string> checks, string? error);

[System.Text.Json.Serialization.JsonSerializable(typeof(ApplyHostReport))]
internal partial class ApplyHostJson : System.Text.Json.Serialization.JsonSerializerContext { }
