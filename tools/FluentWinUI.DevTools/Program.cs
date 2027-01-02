using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using FluentWinUI.Analyzers;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using SkiaSharp;

// This developer tool executes trusted C# in a separate invocation, not a sandbox.
internal static class Program
{
    private const int MaximumEdge = 4096;
    private const int MaximumPixels = 8_388_608;
    private const long MaximumSourceBytes = 1_048_576;

    private sealed record Issue(string Id, string Severity, string Message, string? File = null,
        int? Line = null, int? Column = null);
    private sealed record Options(bool Preview, string File, string? Output, int Width, int Height, bool Dark);
    private sealed record Report(bool Ok, string Stage, List<Issue> Diagnostics, int? Width = null,
        int? Height = null, string? Theme = null, string? Backend = null, int? Boxes = null, string? Output = null);

    private static async Task<int> Main(string[] args)
    {
        var jsonOutput = Console.Out;
        // Application callbacks may log; keeping stdout reserved for the JSON result
        // is useful to command-line agents. Trusted code can still use the OS directly.
        Console.SetOut(Console.Error);
        Report report;
        try
        {
            report = await Execute(Parse(args));
        }
        catch (Exception ex)
        {
            report = new(false, "arguments", [new("FWCLI001", "error", ex.Message)]);
        }
        jsonOutput.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
        return report.Ok ? 0 : report.Stage == "arguments" ? 2 : 1;
    }

    private static Options Parse(string[] args)
    {
        if (args.Length < 2 || args[0] is not ("check" or "preview"))
            throw new ArgumentException("Usage: check Screen.cs or preview Screen.cs --output screen.png [--width 1024 --height 576 --theme dark|light]");

        string file = Path.GetFullPath(args[1]);
        if (!string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(file) || new FileInfo(file).Length > MaximumSourceBytes)
            throw new ArgumentException("Specify an existing .cs file no larger than 1 MiB.");

        int width = 1024, height = 576;
        bool dark = true;
        string? output = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 2; i < args.Length; i += 2)
        {
            string option = args[i];
            if (i + 1 == args.Length || !seen.Add(option))
                throw new ArgumentException($"Missing or repeated option: {option}");
            string value = args[i + 1];
            switch (option)
            {
                case "--width": width = Dimension(value); break;
                case "--height": height = Dimension(value); break;
                case "--theme":
                    dark = value switch { "dark" => true, "light" => false,
                        _ => throw new ArgumentException("Theme must be dark or light.") };
                    break;
                case "--output":
                    output = Path.GetFullPath(value);
                    if (!string.Equals(Path.GetExtension(output), ".png", StringComparison.OrdinalIgnoreCase) ||
                        !Directory.Exists(Path.GetDirectoryName(output)))
                        throw new ArgumentException("Output must be a .png in an existing directory.");
                    break;
                default: throw new ArgumentException($"Unknown option: {option}");
            }
        }
        if ((long)width * height > MaximumPixels)
            throw new ArgumentException("Preview exceeds 8,388,608 pixels.");
        bool preview = args[0] == "preview";
        if (preview != (output is not null))
            throw new ArgumentException("Specify --output only for preview; preview requires it.");
        return new(preview, file, output, width, height, dark);
    }

    private static int Dimension(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) &&
        n is > 0 and <= MaximumEdge ? n :
        throw new ArgumentException($"Dimensions must be integers from 1 to {MaximumEdge}.");

    private static async Task<Report> Execute(Options options)
    {
        var issues = new List<Issue>();
        string stage = "compile";
        int? boxes = null;
        Report Result(bool ok, string? output = null) => new(ok, stage, issues, options.Width,
            options.Height, options.Dark ? "dark" : "light", "raster", boxes, output);
        try
        {
            string code = await File.ReadAllTextAsync(options.File);
            var tree = CSharpSyntaxTree.ParseText(code,
                CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp14), options.File);

            // Resolve the runtime's actual assemblies plus the engine assemblies.
            // No references to WindowsAppSDK or network package resolution.
            var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")
                ?? throw new InvalidOperationException("Runtime assembly list unavailable."))
                .Split(Path.PathSeparator).Concat([
                    typeof(FluentElement).Assembly.Location, typeof(SkiaRenderer).Assembly.Location,
                    typeof(SKCanvas).Assembly.Location
                ]).Distinct(StringComparer.Ordinal);
            var compilation = CSharpCompilation.Create("FluentWinUI.UserPreview", [tree],
                paths.Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                    optimizationLevel: OptimizationLevel.Release, nullableContextOptions: NullableContextOptions.Enable));

            var checkedCompilation = compilation.WithAnalyzers(
                ImmutableArray.Create<DiagnosticAnalyzer>(new FluentAnalyzer()));
            var diagnostics = await checkedCompilation.GetAllDiagnosticsAsync();
            issues.AddRange(diagnostics.Where(d => d.Severity != DiagnosticSeverity.Hidden)
                .OrderBy(d => d.Location.SourceSpan.Start).ThenBy(d => d.Id, StringComparer.Ordinal)
                .Select(ToIssue));
            if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error || d.Id == "AD0001"))
                return Result(false);

            using var assemblyBytes = new MemoryStream();
            var emitted = compilation.Emit(assemblyBytes);
            if (!emitted.Success)
            {
                issues.AddRange(emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
                    .Select(ToIssue));
                return Result(false);
            }

            stage = "entry";
            assemblyBytes.Position = 0;
            var assembly = AssemblyLoadContext.Default.LoadFromStream(assemblyBytes);
            var method = assembly.GetType("Preview")?.GetMethod("Build", BindingFlags.Public |
                BindingFlags.Static | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            if (method is null || method.ContainsGenericParameters ||
                !typeof(FluentElement).IsAssignableFrom(method.ReturnType))
                throw new InvalidOperationException("Provide global public static class Preview with public static FluentElement Build().");

            stage = "compose";
            var root = (FluentElement?)method.Invoke(null, null)
                ?? throw new InvalidOperationException("Preview.Build() returned null.");
            using var renderer = new SkiaRenderer();
            var scene = new RenderScene(new PreviewClock())
            {
                Palette = options.Dark ? FluentPalette.Dark : FluentPalette.Light
            };
            scene.Mount(root);

            stage = "layout";
            scene.Arrange(options.Width, options.Height, renderer);
            boxes = scene.Boxes.Length;
            foreach (var box in scene.Boxes)
            {
                var rect = box.Bounds;
                if (!float.IsFinite(rect.X) || !float.IsFinite(rect.Y) ||
                    !float.IsFinite(rect.Width) || !float.IsFinite(rect.Height) ||
                    rect.Width < 0 || rect.Height < 0)
                    throw new InvalidOperationException($"Invalid layout bounds for '{box.Node.Id}'.");
            }

            stage = "render";
            using var bitmap = new SKBitmap(new SKImageInfo(options.Width, options.Height,
                SKColorType.Bgra8888, SKAlphaType.Premul));
            using var canvas = new SKCanvas(bitmap);
            UiColor background = scene.Palette[ThemeColor.Surface];
            canvas.Clear(new SKColor(background.Red, background.Green, background.Blue, background.Alpha));
            renderer.Draw(canvas, scene);
            canvas.Flush();
            if (options.Preview)
            {
                stage = "output";
                using var image = SKImage.FromBitmap(bitmap);
                using var png = image.Encode(SKEncodedImageFormat.Png, 100)
                    ?? throw new InvalidOperationException("Could not encode PNG.");
                // Write to a unique file in the selected directory, then publish atomically.
                // Failure before this point never replaces a prior good preview.
                string output = options.Output!;
                string temporary = Path.Combine(Path.GetDirectoryName(output)!, $".fluent-preview-{Guid.NewGuid():N}.tmp");
                try
                {
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                        png.SaveTo(stream);
                    File.Move(temporary, output, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            stage = "complete";
            return Result(true, options.Output);
        }
        catch (Exception ex)
        {
            if (ex is TargetInvocationException { InnerException: { } inner }) ex = inner;
            issues.Add(new("FWCLI002", "error", ex.Message));
            return Result(false);
        }
    }

    private static Issue ToIssue(Diagnostic diagnostic)
    {
        var location = diagnostic.Location;
        var line = location.IsInSource ? location.GetLineSpan() : default;
        return new(diagnostic.Id, diagnostic.Severity.ToString().ToLowerInvariant(),
            diagnostic.GetMessage(CultureInfo.InvariantCulture), location.IsInSource ? line.Path : null,
            location.IsInSource ? line.StartLinePosition.Line + 1 : null,
            location.IsInSource ? line.StartLinePosition.Character + 1 : null);
    }

    // Static preview renders the start state, without a wall-clock animation phase.
    private sealed class PreviewClock : TimeProvider
    {
        public override long GetTimestamp() => 0;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;
    }
}
