using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static FluentWinUI.Core.Fluent;

namespace PackageConsumer;

// Compile against the package only, not its sources. This normal Window is
// deliberately not hosted in a native process by the compile-only gate.
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        var slot = new Grid();
        Content = slot;
        VStack(gap: 12, Text("Hola", id: "title"), Button("Guardar", () => { }))
            .Apply(this);
        Chart(30, 50, 43).Bars().Apply(slot);
    }
}

public sealed partial class OtherPage : Page
{
    public OtherPage()
    {
        Text("Page").Apply(this);
    }
}

public static class Examples
{
    public static void ExplicitReplacement(Window window, UserControl control, Grid slot)
    {
        _ = window.SetFluentContent(Text("Window"));
        _ = Text("Control").Apply(control);
        _ = Text("Slot").Apply(slot);
        var host = new FluentHost();
        _ = Text("Direct host").Apply(host);
        _ = new SkiaRenderer();
    }
#if NEGATIVE_PACKAGE_TEST
    public static void Rejected(Window window)
    {
        VStack(Text("First", id: "dup"), Text("Second", id: "dup")).Apply(window);
    }
#endif
}
