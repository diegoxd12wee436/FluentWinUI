using Microsoft.UI.Xaml;
using FluentWinUI.Hosting;
using AppInstance = Microsoft.Windows.AppLifecycle.AppInstance;
using Microsoft.Windows.AppNotifications;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace FluentWinUI
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        private Window? _window;
        private FluentNotification? _notifications;

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            var options = Environment.GetCommandLineArgs().Skip(1)
                .Concat(args.Arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.Ordinal);
            var backend = options.Contains("--raster") ? FluentRenderBackend.Raster :
                options.Contains("--gpu") ? FluentRenderBackend.Gpu : FluentRenderBackend.Auto;
#if FLUENT_WINUI_TEST_HOST
            if (options.Contains("--test-composition-scroll-floor"))
            {
                _window = Tests.CompositionFloorProbe.Open();
                return;
            }
            if (options.Contains("--compare-apply-host"))
            {
                _window = ApplyHostScenario.Open(backend);
                return;
            }
            if (options.Contains("--test-launcher"))
            {
                _window = Tests.LauncherProbe.Open(backend);
                return;
            }
            if (options.Contains("--compare-lifecycle"))
            {
                _window = HostScenario.OpenLifecycle(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--compare-host"))
            {
                _window = HostScenario.Open(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--compare-input"))
            {
                _window = InputScenario.Open(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--compare-text"))
            {
                _window = Tests.TextScenario.Open(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--compare-images"))
            {
                _window = Tests.ImageScenario.Open(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--compare-updates"))
            {
                _window = Tests.UpdateScenario.Open(backend == FluentRenderBackend.Auto ? null : backend);
                return;
            }
            if (options.Contains("--test-scroll-xaml") || options.Contains("--compare-scroll"))
            {
                _window = Tests.ScrollScenario.Open(options.Contains("--test-scroll-xaml") ? null : backend);
                return;
            }
            if (options.Contains("--test-scroll"))
            {
                _window = Tests.ScrollProbe.Open(backend == FluentRenderBackend.Auto ? FluentRenderBackend.Raster : backend);
                return;
            }
            if (options.Contains("--test-motion"))
            {
                _window = Tests.MotionProbe.Open(backend);
                return;
            }
            if (options.Contains("--test-text-box"))
            {
                _window = Tests.TextBoxProbe.Open(backend, options.Contains("--inspect-text-box"), options.Contains("--live-reload"));
                return;
            }
#endif
            var profile = options.Contains("--battery-saver") ? FluentRenderProfile.BatterySaver :
                FluentRenderProfile.Performance;
            var window = new MainWindow(backend, profile);
            _window = window;
            window.Activate();
            if (options.Contains("--report-render"))
                _ = window.WriteRenderReportAndCloseAsync();
            else
            {
                _notifications = FluentNotification.Register(action =>
                    window.DispatcherQueue.TryEnqueue(() => window.HandleNotification(action)));
                if (AppInstance.GetCurrent().GetActivatedEventArgs().Data is AppNotificationActivatedEventArgs activation)
                    _notifications?.RouteActivation(activation);
                window.Closed += (_, _) => _notifications?.Dispose();
            }
        }
    }
}
