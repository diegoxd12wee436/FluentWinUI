using System.Runtime.CompilerServices;

// The existing gallery and explicitly enabled smoke probes consume the same host assembly.
[assembly: InternalsVisibleTo("FluentWinUI")]
[assembly: InternalsVisibleTo("FluentWinUI.Presets.WinUI")]
