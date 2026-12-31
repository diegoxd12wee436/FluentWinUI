using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FluentWinUI.Analyzers;

public sealed partial class FluentAnalyzer
{
    private enum Bound { MinWidth, MaxWidth, MinHeight, MaxHeight }

    private static Bound? SingleLimit(string method) => method switch
    {
        "MinWidth" => Bound.MinWidth,
        "MaxWidth" => Bound.MaxWidth,
        "MinHeight" => Bound.MinHeight,
        "MaxHeight" => Bound.MaxHeight,
        _ => null
    };

    private static Bound Opposite(Bound bound) => bound switch
    {
        Bound.MinWidth => Bound.MaxWidth,
        Bound.MaxWidth => Bound.MinWidth,
        Bound.MinHeight => Bound.MaxHeight,
        _ => Bound.MinHeight
    };

    // A preferred Width/Height or Size does not replace limits. A range replaces both.
    private static IArgumentOperation? Setter(IInvocationOperation call, Bound bound)
    {
        string name = call.TargetMethod.Name;
        if (SingleLimit(name) == bound) return call.Arguments[0];
        if (call.Arguments.Length != 2 ||
            name != (bound is Bound.MinWidth or Bound.MaxWidth ? "Width" : "Height")) return null;
        string parameter = bound is Bound.MinWidth or Bound.MinHeight ? "min" : "max";
        return call.Arguments[0].Parameter?.Name == parameter ? call.Arguments[0] : call.Arguments[1];
    }

    private static void CheckChainedLimit(OperationAnalysisContext context, IInvocationOperation call,
        Bound limit, INamedTypeSymbol element)
    {
        var opposite = Opposite(limit);
        for (var receiver = call.Instance; receiver != null;)
        {
            if (receiver is IConversionOperation { OperatorMethod: null } conversion)
            {
                receiver = conversion.Operand;
                continue;
            }
            if (receiver is not IInvocationOperation prior || prior.TargetMethod.Name == "Style" ||
                !IsOrDerivesFrom(prior.TargetMethod.ContainingType, element)) return;
            if (Setter(prior, opposite) is { } argument)
            {
                CompareLimits(context, call, limit, argument);
                return;
            }
            receiver = prior.Instance;
        }
    }

    private static void CompareLimits(OperationAnalysisContext context, IInvocationOperation call,
        Bound limit, IArgumentOperation previous)
    {
        var current = call.Arguments[0].Value;
        if (current.ConstantValue.Value is not double value || previous.Value.ConstantValue.Value is not double prior ||
            !(value >= 0 && value <= float.MaxValue && prior >= 0 && prior <= float.MaxValue)) return;
        // RequireLimit receives the new double and the previous bound stored in ElementLayout.
        bool minimum = limit is Bound.MinWidth or Bound.MinHeight;
        if (minimum ? value > (float)prior : value < (float)prior)
            context.ReportDiagnostic(Diagnostic.Create(Limits, current.Syntax.GetLocation(),
                limit is Bound.MinWidth or Bound.MaxWidth ? "Width" : "Height"));
    }

    private sealed partial class CaptureWalker
    {
        private void RecordLimits(Builder builder, IInvocationOperation call, bool initializing = false)
        {
            var name = call.TargetMethod.Name;
            if (name == "Style") { builder.Bounds = null; return; }
            if (SingleLimit(name) is { } limit)
            {
                // The invocation action already checks a bound inside this same expression.
                if (!initializing && builder.Bounds?.TryGetValue(Opposite(limit), out var previous) == true &&
                    !call.Syntax.Span.Contains(previous.Syntax.Span))
                    CompareLimits(context, call, limit, previous);
                (builder.Bounds ??= new())[limit] = call.Arguments[0];
            }
            else if (name is "Width" or "Height" && call.Arguments.Length == 2)
            {
                var min = name == "Width" ? Bound.MinWidth : Bound.MinHeight;
                var max = Opposite(min);
                (builder.Bounds ??= new())[min] = Setter(call, min)!;
                builder.Bounds[max] = Setter(call, max)!;
            }
        }

        private void InitializeLimits(ISymbol target, IOperation value)
        {
            if (value is not IInvocationOperation call || Receiver(call) is not { } receiver) return;
            InitializeLimits(target, receiver);
            if (SingleLimit(call.TargetMethod.Name) != null || call.TargetMethod.Name is "Width" or "Height" or "Style")
                RecordLimits(Track(target), call, initializing: true);
        }
    }
}
