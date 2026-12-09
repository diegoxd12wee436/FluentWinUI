using FluentWinUI.Core;
using Microsoft.UI.Xaml;

namespace FluentWinUI.Hosting;

public partial class FluentWindow : Window, IFluentParent
{
    private readonly FluentSurface _surface = new();

    public FluentWindow() => Content = _surface;

    public void Add(RenderNode node) => _surface.Add(node);
}
