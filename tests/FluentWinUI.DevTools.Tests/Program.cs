using System.Buffers.Binary;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

if (args.Length != 1 || !File.Exists(args[0]))
    throw new ArgumentException("Pass the built FluentWinUI.DevTools.dll.");
string cli = Path.GetFullPath(args[0]);
string temporary = Directory.CreateTempSubdirectory("fluent preview ").FullName;
int checks = 0;
void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
    checks++;
}

try
{
    const string imports = "using FluentWinUI.Core; using FluentWinUI.Skia; using static FluentWinUI.Core.Fluent;";
    string Write(string name, string code) { string p = Path.Combine(temporary, name); File.WriteAllText(p, imports + "\n" + code); return p; }
    string valid = Write("good input.cs", """
        public static class Preview
        {
            public static FluentElement Build()
            {
                System.Console.WriteLine("user log");
                return VStack(gap: 10, Text("ORBITAL", size: 24), Button("OK").Accent()).Pad(12);
            }
        }
        """);
    string syntax = Write("syntax.cs", "public static class Preview { public static FluentElement Build() => Text( ; }");
    string analyzer = Write("analyzer.cs", """public static class Preview { public static FluentElement Build() => Panel().BorderRadius(-1); }""");
    string warning = Write("warning.cs", """public static class Preview { public static FluentElement Build() { Text("unused"); return Text("ok"); } }""");
    string badEntry = Write("entry.cs", """public static class NotPreview { public static FluentElement Build() => Text("hi"); }""");
    string badScene = Write("layout.cs", """public static class Preview { public static FluentElement Build() => Text("outside").Place(left: 10); }""");
    string badRender = Write("draw.cs", """public static class Preview { public static FluentElement Build() => Panel().Draw(_ => throw new System.InvalidOperationException("draw failed")); }""");
    string png = Path.Combine(temporary, "first screen.png"), png2 = Path.Combine(temporary, "second screen.png");
    async Task<(int Exit, JsonElement Report, string Error)> Run(params string[] command)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(cli);
        foreach (string arg in command) start.ArgumentList.Add(arg);
        using var proc = Process.Start(start) ?? throw new InvalidOperationException("Could not start tool.");
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try { await proc.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { if (!proc.HasExited) proc.Kill(entireProcessTree: true); throw; }
        using var doc = JsonDocument.Parse(await stdout); // rejects any banners, multiple JSON values or accidental logs.
        return (proc.ExitCode, doc.RootElement.Clone(), await stderr);
    }
    static bool Ok(JsonElement r) => r.GetProperty("ok").GetBoolean();
    static string? Stage(JsonElement r) => r.GetProperty("stage").GetString();
    static bool Has(JsonElement r, string id) => r.GetProperty("diagnostics").EnumerateArray().Any(x => x.GetProperty("id").GetString() == id);
    static string Hash(string p) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)));
    var one = await Run("preview", valid, "--output", png, "--width", "384", "--height", "256", "--theme", "dark");
    Require(one.Exit == 0 && Ok(one.Report) && Stage(one.Report) == "complete" &&
        one.Report.GetProperty("boxes").GetInt32() >= 3 && one.Error.Contains("user log"), "preview JSON only; user logging separated");
    var bytes = File.ReadAllBytes(png);
    Require(bytes.Length > 100 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) &&
        BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16,4)) == 384 &&
        BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20,4)) == 256, "real PNG with requested dimensions");
    string original = Hash(png);
    var two = await Run("preview", valid, "--output", png2, "--width", "384", "--height", "256", "--theme", "dark");
    Require(two.Exit == 0 && Hash(png2) == original, "deterministic PNG on same machine");
    var light = await Run("preview", valid, "--output", png2, "--width", "384", "--height", "256", "--theme", "light");
    Require(light.Exit == 0 && Hash(png2) != original, "theme changes pixels");
    var check = await Run("check", valid);
    Require(check.Exit == 0 && Ok(check.Report) && check.Report.GetProperty("output").ValueKind == JsonValueKind.Null, "check renders without publishing a file");
    var bad = await Run("preview", syntax, "--output", png);
    Require(bad.Exit == 1 && !Ok(bad.Report) && Stage(bad.Report) == "compile" &&
        bad.Report.GetProperty("diagnostics").EnumerateArray().Any(d =>
            d.GetProperty("id").GetString()!.StartsWith("CS") && d.GetProperty("line").GetInt32() > 0), "compiler error with source position");
    Require(Hash(png) == original, "bad input preserves previous preview");
    bad = await Run("check", analyzer);
    Require(bad.Exit == 1 && Stage(bad.Report) == "compile" && Has(bad.Report, "FW0001"), "real Fluent analyzer error prevents execution");
    check = await Run("check", warning);
    Require(check.Exit == 0 && Ok(check.Report) && Has(check.Report, "FW0006"), "analyzer warning remains actionable but nonfatal");
    bad = await Run("check", badEntry);
    Require(bad.Exit == 1 && Stage(bad.Report) == "entry", "missing Build entry rejected");
    bad = await Run("check", badScene);
    Require(bad.Exit == 1 && Stage(bad.Report) is "compose" or "layout", "invalid scene rejected");
    bad = await Run("check", badRender);
    Require(bad.Exit == 1 && Stage(bad.Report) == "render", "drawing exception caught");
    foreach (var invalid in new[] {
        new[]{"preview",valid}, new[]{"check",valid,"--output",png}, new[]{"check",valid,"--width","0"},
        new[]{"check",valid,"--height","4097"}, new[]{"check",valid,"--width","4096","--height","4096"},
        new[]{"check",valid,"--theme","system"}, new[]{"check",valid,"--width","5","--width","5"},
        new[]{"preview",valid,"--output",Path.Combine(temporary,"not-png.txt")}
    })
    {
        bad = await Run(invalid);
        Require(bad.Exit == 2 && !Ok(bad.Report) && Stage(bad.Report) == "arguments", "invalid command rejected: " + string.Join(" ",invalid.Take(1).Concat(invalid.Skip(2))));
    }
    string absent = Path.Combine(temporary, "absent.png");
    bad = await Run("preview", badRender, "--output", absent);
    Require(bad.Exit == 1 && !File.Exists(absent), "render failure publishes no PNG");
    Directory.CreateDirectory(absent);
    bad = await Run("preview", valid, "--output", absent);
    Require(bad.Exit == 1 && Stage(bad.Report) == "output" && Directory.Exists(absent) &&
        !Directory.EnumerateFiles(temporary, ".fluent-preview-*.tmp").Any(), "output failure preserves target and removes partial file");
    Console.WriteLine($"{checks} DevTools checks passed.");
}
finally { Directory.Delete(temporary, recursive: true); }
