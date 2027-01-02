using FluentWinUI.Core;

namespace FluentWinUI.Hosting;

public sealed partial class FluentHost
{
    internal RenderScene? SharedSourceScene => Surface.SharedSourceScene;
}

internal sealed partial class FluentSurface
{
    internal RenderScene? SharedSourceScene
    {
        get
        {
            if (!IsLoaded || _renderer is null) return null;
            ArrangeScene(); // Already checks dirty and resized viewport before doing any work.
            return _scene;
        }
    }
}
