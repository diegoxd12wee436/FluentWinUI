using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FluentWinUI.Analyzers;

public sealed partial class FluentAnalyzer
{
    private static readonly DiagnosticDescriptor InvalidColor = new("FW0008", "Invalid hexadecimal color",
        "Invalid color for '{0}'. Use #RRGGBB or #AARRGGBB with hexadecimal digits.",
        "Safety", DiagnosticSeverity.Error, true);

    private static void RegisterColorChecks(CompilationStartAnalysisContext start, INamedTypeSymbol element,
        INamedTypeSymbol? extensions)
    {
        var color = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.UiColor");
        var stop = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.GradientStop");
        var colorRef = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.ColorRef");
        var shapes = start.Compilation.GetTypeByMetadataName("FluentWinUI.Skia.ShapeDrawingContext");

        start.RegisterOperationAction(ctx =>
        {
            var argument = (IArgumentOperation)ctx.Operation;
            if (argument.IsImplicit || argument.Value.ConstantValue.Value is not string text ||
                argument.Parameter is not { Type.SpecialType: SpecialType.System_String,
                    ContainingSymbol: IMethodSymbol method } parameter) return;

            var owner = method.ContainingType;
            bool isColor = (method.Name, parameter.Name) switch
            {
                ("Parse", "color") => Same(owner, color),
                (".ctor", "color") => Same(owner, stop),
                ("Shapes", "color") => Same(owner, extensions),
                ("Circle" or "Rectangle" or "Polygon", "fill") or
                ("Line" or "OutlineCircle" or "OutlineRectangle" or "Polyline", "color") => Same(owner, shapes),
                ("Background" or "Bg" or "TextColor" or "Color" or "Pressed" or "Border" or "Ripple" or
                    "Shadow" or "AddShadow" or "Glow", "color") or
                ("Hover", "bg") or ("Acrylic" or "Glass", "tint") or ("Gradient", "from" or "to") or
                ("ToggleColors", "on" or "off" or "thumb") or ("DayNight", "sun" or "moon" or "clouds" or "stars")
                    => IsOrDerivesFrom(owner, element),
                _ => false
            };
            if (isColor) CheckColor(ctx, argument.Value, text, parameter.Name);
        }, OperationKind.Argument);

        if (colorRef is not null)
            start.RegisterOperationAction(ctx =>
            {
                var conversion = (IConversionOperation)ctx.Operation;
                if (conversion.OperatorMethod is { } op && Same(op.ContainingType, colorRef) &&
                    conversion.Operand.ConstantValue.Value is string literal)
                    CheckColor(ctx, conversion.Operand, literal, "ColorRef");
            }, OperationKind.Conversion);

        // A gradient stop can also be constructed by the implicit (string, double) conversion.
        if (stop is null) return;
        start.RegisterOperationAction(ctx =>
        {
            var tuple = (ITupleOperation)ctx.Operation;
            if (tuple.Elements.Length != 2 || tuple.Elements[0].ConstantValue.Value is not string text) return;
            for (var parent = tuple.Parent; parent is IConversionOperation conversion; parent = parent.Parent)
            {
                if (conversion.OperatorMethod is not { } op) continue;
                if (Same(op.ContainingType, stop)) CheckColor(ctx, tuple.Elements[0], text, "GradientStop");
                break;
            }
        }, OperationKind.Tuple);
    }

    private static void CheckColor(OperationAnalysisContext context, IOperation value, string text, string parameter)
    {
        // Match UiColor.Parse without loading the runtime assembly into the compiler.
        if (text.Length is 7 or 9 && text[0] == '#' &&
            uint.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
            return;
        context.ReportDiagnostic(Diagnostic.Create(InvalidColor, value.Syntax.GetLocation(), parameter));
    }
}
