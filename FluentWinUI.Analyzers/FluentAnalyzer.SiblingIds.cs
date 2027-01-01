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
        INamedTypeSymbol element, INamedTypeSymbol? ui, INamedTypeSymbol? fluent, INamedTypeSymbol? compactExtensions, INamedTypeSymbol? chartFactory, INamedTypeSymbol? chartExtensions) =>
        start.RegisterOperationAction(context =>
        {
            var call = (IInvocationOperation)context.Operation;
            bool addsChildren = AddsInlineChildren(call, element, ui, fluent);
            if (!addsChildren && !SetsBack(call, element)) return;

            CheckBackCollision();
            if (!addsChildren) return;

            void CheckBackCollision()
            {
                // Back replaces the previous face; diagnose only the final
                // visible composition of a fluent chain, not a discarded Back.
                IOperation current = call;
                while (current.Parent is { } parent)
                {
                    if (parent is IConversionOperation { OperatorMethod: null } ||
                        parent is IArgumentOperation)
                    {
                        current = parent;
                        continue;
                    }
                    if (parent is not IInvocationOperation later ||
                        RetainedReceiver(later, element, compactExtensions, chartExtensions) is not { } owner ||
                        !ReferenceEquals(UnwrapReference(owner), call) &&
                        !ReferenceEquals(UnwrapReference(owner), UnwrapReference(current is IArgumentOperation a ? a.Value : current)))
                        break;
                    if (AddsInlineChildren(later, element, ui, fluent) || SetsBack(later, element)) return;
                    current = later;
                }

                IInvocationOperation? lastBack = null;
                var front = new Dictionary<string, Location>(StringComparer.Ordinal);
                IInvocationOperation? item = call;
                while (item is not null)
                {
                    if (SetsBack(item, element)) lastBack ??= item;
                    else if (AddsInlineChildren(item, element, ui, fluent))
                        foreach (var argument in item.Arguments)
                        {
                            if (argument.Parameter is not { Name: "children", IsParams: true }) continue;
                            IOperation value = argument.Value;
                            while (value is IConversionOperation { OperatorMethod: null } conversion)
                                value = conversion.Operand;
                            if (value is not ICollectionExpressionOperation collection) continue;
                            foreach (var child in collection.Elements)
                                if (TryGetExplicitId(child, element, ui, fluent, compactExtensions, chartFactory, chartExtensions, out var id, out var location) &&
                                    !front.ContainsKey(id)) front.Add(id, location);
                        }
                    var receiver = RetainedReceiver(item, element, compactExtensions, chartExtensions);
                    item = receiver is null ? null : UnwrapReference(receiver) as IInvocationOperation;
                }
                if (lastBack is not null)
                    foreach (var arg in lastBack.Arguments)
                        if (arg.Parameter?.Name == "content" &&
                            TryGetExplicitId(arg.Value, element, ui, fluent, compactExtensions, chartFactory, chartExtensions, out var id, out var location) &&
                            front.TryGetValue(id, out var found))
                            context.ReportDiagnostic(Diagnostic.Create(DuplicateSiblingId, location,
                                additionalLocations: new[] { found }, messageArgs: new object[] { id }));
            }

            // Instance modifiers of our own builder preserve its identity.
            // Walk across them while collecting its Child calls; never infer identity through other code.
            var groups = new Stack<IInvocationOperation>();
            groups.Push(call);
            var receiver = call.Instance;
            while (receiver is not null && UnwrapReference(receiver) is IInvocationOperation previous)
            {
                if (AddsInlineChildren(previous, element, ui, fluent))
                    groups.Push(previous);
                else if (RetainedReceiver(previous, element, compactExtensions, chartExtensions) is null)
                    break;
                receiver = RetainedReceiver(previous, element, compactExtensions, chartExtensions) ?? previous.Instance;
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
                        if (!TryGetExplicitId(child, element, ui, fluent, compactExtensions, chartFactory, chartExtensions, out var id, out var location)) continue;
                        if (!firstById.TryGetValue(id, out var first))
                            firstById.Add(id, location);
                        else if (group == call)
                            context.ReportDiagnostic(Diagnostic.Create(DuplicateSiblingId, location,
                                additionalLocations: new[] { first }, messageArgs: new object[] { id }));
                    }
                }
            }
        }, OperationKind.Invocation);

    private static bool SetsBack(IInvocationOperation call, INamedTypeSymbol element) =>
        call.TargetMethod is { Name: "Back", IsStatic: false } && RetainsParent(call, element);

    private static bool AddsInlineChildren(IInvocationOperation call, INamedTypeSymbol element, INamedTypeSymbol? ui, INamedTypeSymbol? fluent) =>
        call.TargetMethod is { Name: "Child", IsStatic: false } && RetainsParent(call, element) ||
        call.TargetMethod is { Name: "HStack" or "VStack" or "Overlay", IsStatic: true } &&
            (Same(call.TargetMethod.ContainingType, ui) || Same(call.TargetMethod.ContainingType, fluent));

    private static bool RetainsParent(IInvocationOperation call, INamedTypeSymbol element) =>
        !call.TargetMethod.IsStatic && call.Instance is not null &&
        IsOrDerivesFrom(call.TargetMethod.ContainingType, element) &&
        Same(call.TargetMethod.ContainingType.ContainingAssembly, element.ContainingAssembly) &&
        call.Type is INamedTypeSymbol result && IsOrDerivesFrom(result, element);

    private static IOperation? RetainedReceiver(IInvocationOperation call, INamedTypeSymbol element,
        INamedTypeSymbol? compactExtensions, INamedTypeSymbol? chartExtensions)
    {
        if (RetainsParent(call, element)) return call.Instance;
        var method = call.TargetMethod;
        if (method.IsExtensionMethod &&
            ((Same(method.ContainingType, compactExtensions) && method.Name is "Pad" or "Align") ||
             Same(method.ContainingType, chartExtensions)) &&
            call.Arguments.Length > 0 && call.Type is INamedTypeSymbol result && IsOrDerivesFrom(result, element))
            return call.Arguments[0].Value;
        return null;
    }

    private static bool TryGetExplicitId(IOperation current, INamedTypeSymbol element, INamedTypeSymbol? ui, INamedTypeSymbol? fluent, INamedTypeSymbol? compactExtensions,
        INamedTypeSymbol? chartFactory, INamedTypeSymbol? chartExtensions, out string id, out Location location)
    {
        while (UnwrapReference(current) is IInvocationOperation call)
        {
            var method = call.TargetMethod;
            if (method.ReturnType is not INamedTypeSymbol result || !IsOrDerivesFrom(result, element)) break;
            if (method.IsStatic)
            {
                if (RetainedReceiver(call, element, compactExtensions, chartExtensions) is { } extensionReceiver)
                {
                    current = extensionReceiver;
                    continue;
                }
                if (!Same(method.ContainingType, element) && !Same(method.ContainingType, ui) && !Same(method.ContainingType, fluent) && !Same(method.ContainingType, chartFactory)) break;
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
                // These specific factories fall back to their text. Never
                // infer an ID from arbitrary text factories or dynamic IDs.
                bool labelId = ((Same(method.ContainingType, ui) || Same(method.ContainingType, fluent)) && method.Name is "Button" or "Checkbox") ||
                    (Same(method.ContainingType, element) && method.Name == "Button");
                bool dynamicId = false;
                foreach (var argument in call.Arguments)
                    if (argument.Parameter?.Name == "id" &&
                        (!argument.Value.ConstantValue.HasValue || argument.Value.ConstantValue.Value is not null))
                        dynamicId = true;
                if (labelId && !dynamicId)
                    foreach (var argument in call.Arguments)
                        if (argument.Parameter?.Name == "text" &&
                            argument.Value.ConstantValue is { HasValue: true, Value: string label } &&
                            !string.IsNullOrWhiteSpace(label))
                        {
                            id = label;
                            location = argument.Value.Syntax.GetLocation();
                            return true;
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
