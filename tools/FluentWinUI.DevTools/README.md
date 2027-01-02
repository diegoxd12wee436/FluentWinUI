# FluentWinUI DevTools

Preview or check a **portable FluentElement composition** using the actual Core,
Skia renderer and Fluent analyzer without launching Visual Studio or loading
Windows App SDK. This tool has no reference from the production motor.

**Trust boundary:** both commands compile and execute trusted local C# (including
static initialization, `Build`, binding and drawing callbacks) in the CLI process.
They are not a sandbox. Do not use unknown/downloaded source. It can access
everything your current process can. Run one invocation per preview.

## Quick start

From the repository root with .NET 10 SDK:

```sh
dotnet build tools/FluentWinUI.DevTools -c Release
dotnet run --no-build -c Release --project tools/FluentWinUI.DevTools -- check tools/FluentWinUI.DevTools/examples/Screen.cs
dotnet run --no-build -c Release --project tools/FluentWinUI.DevTools -- preview tools/FluentWinUI.DevTools/examples/Screen.cs --output screen.png
```

The build uses existing project dependencies, including the matching Roslyn analyzer
and Linux Skia/HarfBuzz assets when on Linux. For offline use, restore the tool using
an available local NuGet cache/config instead of a remote source. No publication is involved.
The tool defaults to the SDK's host RID (for example, `win-x64`, `win-arm64`
or `linux-x64`) and is framework-dependent, so it copies only needed native
assets instead of all platforms. The optional `-r <RID>` on build/run overrides
this for a specific local architecture. Build separately so stdout from either
CLI command is one JSON object. Alternatively, invoke the built
`tools/FluentWinUI.DevTools/bin/Release/net10.0/<RID>/FluentWinUI.DevTools.dll`
using `dotnet`.

For your own view, provide a single .cs file with explicit imports and a global
public static class `Preview`, containing a public parameterless static
`Build()` returning `FluentElement` (or subclass):

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

public static class Preview
{
    public static FluentElement Build() =>
        VStack(gap: 12, Text("Hello", size: 32), Button("Continue").Accent())
            .Pad(20);
}
```

The same composition can be mounted in an ordinary WinUI window separately. Keep
Windows-specific code such as the Window itself outside this portable source file.
This is one C# compilation file, not an arbitrary project loader. It references the
portable Core and Skia libraries and their dependencies, not Windows host or external app
assemblies. Relative file paths in the preview code resolve from the command's working directory.

Both commands accept `--width 1024 --height 576 --theme dark|light` (default
1024×576, dark). Dimensions are integer DIPs at scale 1 (also PNG pixels),
1–4096 per edge and at most 8,388,608 pixels total; the input source limit is
1 MiB. `preview` needs `--output <existing-directory/file.png>` (may replace an
existing PNG only after rendering and encoding succeed). `check` renders in memory
without writing a PNG. No server or GPU is started.

## Results and errors

The CLI emits one JSON object on stdout: `ok`, `stage`, `diagnostics`,
`width`, `height`, `theme`, `backend`, `boxes` (realized layout boxes), and
`output` (absolute PNG path on successful preview).
Diagnostics include `id`, `severity`, `message`, `file`, `line`, `column`;
source positions are 1-based, and nullable if not available. Fluent analyzer
messages include the existing corrective guidance when available; warnings do not
fail a check. Compiler or analyzer errors stop before executing user code.
Exceptions while composing, arranging or drawing are reported with the failing
stage. Application Console.Out is redirected to stderr, not mixed into the JSON.
The exit status is 0 (success), 1 (compile, entry, scene, render or output failure),
or 2 (invalid command/arguments).

The static preview draws the initial scene with a fixed clock at 1×, on the CPU,
using the selected default palette. This is useful for checking geometry, text,
color, clipping and the actual pixels of portable components. It does not certify
visual perfection, native controls/IME, Windows host behavior, GPU-only effects,
animation over time, accessibility or DPI. Font availability varies by machine;
GPU-only effects retain their normal raster fallback. Verify final design and
interaction in a real Windows host for those areas.

## Regression test

After building the tool, run:

```sh
dotnet run --project tests/FluentWinUI.DevTools.Tests -c Release -- tools/FluentWinUI.DevTools/bin/Release/net10.0/linux-x64/FluentWinUI.DevTools.dll
```

Substitute your SDK RID (e.g. `win-x64` on Windows). This tests the real command entry point in separate processes, not just helper functions.
