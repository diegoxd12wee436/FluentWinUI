using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FluentWinUI.Analyzers;

public sealed partial class FluentAnalyzer
{
    private static readonly DiagnosticDescriptor LateChange = new("FW0007", "Element configured after capture",
        "'{0}' was captured by '{1}'. Move this change before '{1}' to update that copy.",
        "Safety", DiagnosticSeverity.Warning, true);

    // Each block is analyzed independently. Track identities, not names, so reassigning
    // one local does not discard the capture of a different local pointing to the same builder.
    private sealed partial class CaptureWalker(OperationAnalysisContext context, INamedTypeSymbol element,
        INamedTypeSymbol? editor, INamedTypeSymbol? extensions, INamedTypeSymbol? ui, INamedTypeSymbol? fluent,
        INamedTypeSymbol? compactExtensions, INamedTypeSymbol? chartExtensions, INamedTypeSymbol? scene, INamedTypeSymbol? page, INamedTypeSymbol? window,
        INamedTypeSymbol? host, INamedTypeSymbol? hostingExtensions) : OperationWalker
    {
        private sealed class Builder
        {
            internal IInvocationOperation? Capture;
            internal Dictionary<Bound, IArgumentOperation>? Bounds;
        }

        private Dictionary<ISymbol, Builder>? _builders;

        public override void Visit(IOperation? operation)
        {
            switch (operation)
            {
                case null or IAnonymousFunctionOperation or ILocalFunctionOperation:
                    return;
                case IBlockOperation or IConditionalOperation or IConditionalAccessOperation or ILoopOperation
                    or ISwitchOperation or ISwitchExpressionOperation or ITryOperation or IBranchOperation
                    or ILabeledOperation or ICoalesceOperation or ICoalesceAssignmentOperation
                    or IDeconstructionAssignmentOperation or IThrowOperation
                    or IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr }:
                    // Do not propagate facts across paths where a different builder could be installed.
                    _builders?.Clear();
                    return;
            }
            base.Visit(operation);
            if (operation is IReturnOperation)
                _builders?.Clear();
        }

        public override void VisitVariableDeclarator(IVariableDeclaratorOperation operation)
        {
            base.VisitVariableDeclarator(operation);
            if (operation.Initializer is { } init && operation.Symbol.RefKind == RefKind.None)
                Assign(operation.Symbol, init.Value);
        }

        public override void VisitSimpleAssignment(ISimpleAssignmentOperation operation)
        {
            base.VisitSimpleAssignment(operation);
            if (Variable(operation.Target) is { } target)
                Assign(target, operation.Value);
        }

        private void Assign(ISymbol target, IOperation value)
        {
            if (Variable(value, followChain: true) is { } source)
            {
                var identity = Track(source);
                _builders![target] = identity;
            }
            else
            {
                _builders?.Remove(target);
                InitializeLimits(target, value);
            }
        }

        private Builder Track(ISymbol variable)
        {
            _builders ??= new(SymbolEqualityComparer.Default);
            if (!_builders.TryGetValue(variable, out var builder))
                _builders.Add(variable, builder = new());
            return builder;
        }

        public override void VisitInvocation(IInvocationOperation call)
        {
            // The receiver and arguments run before the capture, including child.Width(...).
            base.VisitInvocation(call);
            var method = call.TargetMethod;
            if (method.MethodKind is MethodKind.DelegateInvoke or MethodKind.LocalFunction && !method.IsStatic)
            {
                // A closure may have replaced an outer local without passing it by ref.
                _builders?.Clear();
                return;
            }
            if (method.Name == "Apply" && Same(method.ContainingType, element))
            {
                // Applying a new child also mutates its parent.
                CheckChange(call.Arguments[0].Value, call);
                if (Variable(call.Instance, followChain: true) is { } source)
                    Track(source).Capture = call;
            }
            else if (method.Name is "Apply" or "SetFluentContent" && Same(method.ContainingType, hostingExtensions))
            {
                foreach (var argument in call.Arguments)
                    if (argument.Value.Type is INamedTypeSymbol sourceType && IsOrDerivesFrom(sourceType, element))
                        CaptureChildren(argument.Value, call);
            }
            else if ((method.Name is "Mount" or "SetFluentContent" && (Same(method.ContainingType, scene) ||
                         Same(method.ContainingType, page) || Same(method.ContainingType, window) || Same(method.ContainingType, host))) ||
                     (method.Name is "VStack" or "HStack" or "Overlay" && method.IsStatic &&
                         (Same(method.ContainingType, ui) || Same(method.ContainingType, fluent))))
            {
                foreach (var argument in call.Arguments)
                    if (argument.Parameter?.Name is "root" or "children")
                        CaptureChildren(argument.Value, call);
            }
            else if (Receiver(call) is { } receiver)
            {
                if (method.Name is "MinWidth" or "MaxWidth" or "MinHeight" or "MaxHeight" or "Width" or "Height" or "Style" &&
                    Variable(receiver, followChain: true) is { } variable)
                    RecordLimits(Track(variable), call);
                // Native editor properties and handlers live on the retained editor itself.
                if (!Same(method.ContainingType, editor))
                    CheckChange(receiver, call);
                if (method.Name == "Child" && Same(method.ContainingType, element))
                    foreach (var argument in call.Arguments)
                        CaptureChildren(argument.Value, call);
            }
            foreach (var argument in call.Arguments)
                if (argument.Parameter?.RefKind is RefKind.Out or RefKind.Ref && Variable(argument.Value) is { } replaced)
                {
                    // A ref call can mutate the old builder before reassigning the variable.
                    // Discard shared bounds for its aliases as well as the variable identity.
                    if (_builders?.TryGetValue(replaced, out var shared) == true)
                        shared.Bounds = null;
                    _builders?.Remove(replaced);
                }
                else if (_builders != null && Variable(argument.Value, followChain: true) is { } passed &&
                    _builders.TryGetValue(passed, out var builder))
                    builder.Bounds = null;
        }

        private void CaptureChildren(IOperation value, IInvocationOperation call)
        {
            switch (value)
            {
                case IConversionOperation conversion:
                    CaptureChildren(conversion.Operand, call);
                    break;
                case ICollectionExpressionOperation collection:
                    foreach (var item in collection.Elements) CaptureChildren(item, call);
                    break;
                case IArrayCreationOperation { Initializer: { } array }:
                    foreach (var item in array.ElementValues) CaptureChildren(item, call);
                    break;
                default:
                    if (Variable(value, followChain: true) is { } child)
                        Track(child).Capture = call;
                    break;
            }
        }

        private void CheckChange(IOperation receiver, IInvocationOperation call)
        {
            // Only underline the first change in a fluent chain.
            if (_builders is null || Variable(receiver) is not { } variable ||
                !_builders.TryGetValue(variable, out var builder) || builder.Capture is not { } capture) return;
            context.ReportDiagnostic(Diagnostic.Create(LateChange, call.Syntax.GetLocation(),
                additionalLocations: [capture.Syntax.GetLocation()], properties: null,
                messageArgs: [variable.Name, capture.TargetMethod.Name]));
        }

        private IOperation? Receiver(IInvocationOperation call)
        {
            if (call.Type is not INamedTypeSymbol result || !IsOrDerivesFrom(result, element)) return null;
            var owner = call.TargetMethod.ContainingType;
            if (IsOrDerivesFrom(owner, element)) return call.Instance;
            return (Same(owner, extensions) || Same(owner, compactExtensions) || Same(owner, chartExtensions)) && call.TargetMethod.IsExtensionMethod ? call.Arguments[0].Value : null;
        }

        private ISymbol? Variable(IOperation? value, bool followChain = false)
        {
            while (true)
            {
                switch (value)
                {
                    case IConversionOperation { OperatorMethod: null } conversion:
                        value = conversion.Operand;
                        continue;
                    case IInvocationOperation call when followChain:
                        value = Receiver(call);
                        continue;
                    case ILocalReferenceOperation { Local.RefKind: RefKind.None } local
                        when local.Type is INamedTypeSymbol type && IsOrDerivesFrom(type, element):
                        return local.Local;
                    case IParameterReferenceOperation { Parameter.RefKind: RefKind.None } parameter
                        when parameter.Type is INamedTypeSymbol type && IsOrDerivesFrom(type, element):
                        return parameter.Parameter;
                    default:
                        return null;
                }
            }
        }
    }
}
