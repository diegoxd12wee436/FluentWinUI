using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace FluentWinUI
{
    /// <summary>
    /// The application window. This hosts a Frame that displays pages. Add your
    /// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
    /// can use Page features such as navigation events and the Loaded lifecycle.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private readonly HomePage _page;

        public MainWindow() : this(FluentRenderBackend.Auto, FluentRenderProfile.Performance) { }

        internal MainWindow(FluentRenderBackend backend, FluentRenderProfile profile)
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppTitleBar.IsTabStop = false;

            AppWindow.SetIcon("Assets/AppIcon.ico");
            FluentEffect.AcrylicWindow(this);

            _page = new HomePage { RenderBackend = backend, RenderProfile = profile };
            RootFrame.Content = _page;
            Activated += OnInitialActivation;
        }

        private void OnInitialActivation(object sender, WindowActivatedEventArgs e)
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
                return;
            Activated -= OnInitialActivation;
            _page.EnsureInitialKeyboardFocus();
        }

        internal void HandleNotification(string action)
        {
            if (action != "open-gallery")
                return;
            Activate();
            if (_page.IsLoaded)
                _ = FluentDialog.ShowAsync(_page, "FluentWinUI", "Abriste la galería desde la notificación.");
            else
            {
                void ShowWhenLoaded(object sender, RoutedEventArgs args)
                {
                    _page.Loaded -= ShowWhenLoaded;
                    _ = FluentDialog.ShowAsync(_page, "FluentWinUI", "Abriste la galería desde la notificación.");
                }
                _page.Loaded += ShowWhenLoaded;
            }
        }

        internal async Task WriteRenderReportAndCloseAsync()
        {
            try
            {
                await Task.Delay(2000);
                string path = Path.Combine(Path.GetTempPath(), $"FluentWinUI-render-{Environment.ProcessId}.txt");
                await File.WriteAllTextAsync(path, await _page.MeasureRenderingAsync());
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning("Could not write the render report: {0}", exception.Message);
            }
            finally
            {
                Close();
            }
        }
    }
}
