#if DEBUG
using System.Reflection.Metadata;

[assembly: MetadataUpdateHandler(typeof(FluentWinUI.Hosting.FluentHotReload))]

namespace FluentWinUI.Hosting;

internal static class FluentHotReload
{
    internal static event Action? Applied;

    // A shared style can affect any loaded composition, even when its host type did not change.
    internal static void UpdateApplication(Type[]? updatedTypes) => Applied?.Invoke();
}
#endif
