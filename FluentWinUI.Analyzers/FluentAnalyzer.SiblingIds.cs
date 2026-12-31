using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FluentWinUI.Analyzers;

public sealed partial class FluentAnalyzer
{
    private static readonly DiagnosticDescriptor DuplicateSiblingId = new("FW0010", "Duplicate sibling ID",
        "ID '{0}' already belongs to a sibling. Give each sibling a distinct explicit ID.", "Safety",
        DiagnosticSeverity.Error, true);

    private static void RegisterSiblingIdChecks(CompilationStartAnalysisContext start,
        INamedTypeSymbol element, INamedTypeSymbol? ui) =>
        start.RegisterOperationAction(context =>
        {
            var call = (IInvocationOperation)context.Operation;
            if (!AddsInlineChildren(call, element, ui)) return;

            // Consecutive Child calls share one parent; do not infer identity through locals or other calls.
            var groups = new Stack<IInvocationOperation>();
            groups.Push(call);
            var receiver = call.Instance;
            while (receiver is not null && UnwrapReference(receiver) is IInvocationOperation previous &&
                AddsInlineChildren(previous, element, ui))
            {
                groups.Push(previous);
                receiver = previous.Instance;
            }

            var firstById = new Dictionary<string, Location>(StringComparer.Ordinal);
            while (groups.Count != 0)
            {
                var group = groups.Pop();
                foreach (var argument in group.Arguments)
                {
                    if (argument.Parameter is not { Name: "children", IsParams: true }) continue;
                    IOperation value = argument.Value;
                    // An explicit [...] has a contextual conversion to ReadOnlySpan in Roslyn.
                    while (value is IConversionOperation { OperatorMethod: null } conversion)
                        value = conversion.Operand;
                    if (value is not ICollectionExpressionOperation collection) continue;

                    foreach (var child in collection.Elements)
                    {
                        if (!TryGetExplicitId(child, element, ui, out var id, out var location)) continue;
                        if (!firstById.TryGetValue(id, out var first))
                            firstById.Add(id, location);
                        else if (group == call)
                            context.ReportDiagnostic(Diagnostic.Create(DuplicateSiblingId, location,
                                additionalLocations: new[] { first }, messageArgs: new object[] { id }));
                    }
                }
            }
        }, OperationKind.Invocation);

    private static bool AddsInlineChildren(IInvocationOperation call, INamedTypeSymbol element, INamedTypeSymbol? ui) =>
        call.TargetMethod is { Name: "Child", IsStatic: false } && Same(call.TargetMethod.ContainingType, element) ||
        call.TargetMethod is { Name: "HStack" or "VStack", IsStatic: true } && Same(call.TargetMethod.ContainingType, ui);

    private static bool TryGetExplicitId(IOperation current, INamedTypeSymbol element, INamedTypeSymbol? ui,
        out string id, out Location location)
    {
        while (UnwrapReference(current) is IInvocationOperation call)
        {
            var method = call.TargetMethod;
            if (method.ReturnType is not INamedTypeSymbol result || !IsOrDerivesFrom(result, element)) break;
            if (method.IsStatic)
            {
                if (!Same(method.ContainingType, element) && !Same(method.ContainingType, ui)) break;
                foreach (var argument in call.Arguments)
                {
                    if (!argument.IsImplicit && argument.Parameter is { Name: "id", Type.SpecialType: SpecialType.System_String } &&
                        argument.Value.ConstantValue is { HasValue: true, Value: string value } &&
                        !string.IsNullOrWhiteSpace(value))
                    {
                        id = value;
                        location = argument.Value.Syntax.GetLocation();
                        return true;
                    }
                }
                break;
            }

            // Only the library's concrete instance builders retain a known receiver ID.
            var owner = method.ContainingType;
            if (call.Instance is not { } instance || !IsOrDerivesFrom(owner, element) ||
                !Same(owner.ContainingAssembly, element.ContainingAssembly)) break;
            current = instance;
        }

        id = null!;
        location = null!;
        return false;
    }

    private static IOperation UnwrapReference(IOperation operation)
    {
        while (operation is IConversionOperation { OperatorMethod: null } conversion &&
            (conversion.Conversion.IsIdentity || conversion.Conversion.IsReference))
            operation = conversion.Operand;
        return operation;
    }
}
