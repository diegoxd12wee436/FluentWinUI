using FluentWinUI.Presets.WinUI;
using Microsoft.UI.Xaml;
namespace PresetGallery;
public partial class App : Application
{
    Window? window;
    public App()=>InitializeComponent();
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window=new Window{Title="Atlas / FluentWinUI Motion Lab"};
        var view=new PresetWindowView(window);
        var gallery=new AtlasGallery(view.Stage);gallery.Start();window.Activate();
    }
}
