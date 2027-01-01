#if DEBUG
using System.Reflection.Metadata;
using FluentWinUI.Hosting;

[assembly: MetadataUpdateHandler(typeof(FluentWinUI.FluentHotReloadBridge))]

namespace FluentWinUI;

// The gallery executable and host are separate assemblies now. A source
// edit to an app view still invalidates its loaded host compositions.
internal static class FluentHotReloadBridge
{
    internal static void UpdateApplication(Type[]? updatedTypes) =>
        FluentHotReload.UpdateApplication(updatedTypes);
}
#endif
