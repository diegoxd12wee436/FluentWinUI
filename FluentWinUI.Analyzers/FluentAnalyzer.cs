using System.Collections.Immutable;
using System.Linq;
using FluentWinUI.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace FluentWinUI.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class FluentAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Range = new("FW0001", "Invalid Fluent value",
        "'{0}' must be {1}", "Safety", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Async = new("FW0002", "Unobserved action",
        "'{0}' cannot observe {1} in '{2}'. {3}.",
        "Safety", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Drawing = new("FW0003", "Repeated drawing allocation",
        "'{0}' is created inside {1}. Consider preparing it once and disposing it with the visual.",
        "Performance", DiagnosticSeverity.Warning, true);
    private static readonly DiagnosticDescriptor Size = new("FW0004", "Combine constant dimensions",
        "Use Size for these two constant dimensions", "Style", DiagnosticSeverity.Info, true);

    private static readonly DiagnosticDescriptor Limits = new("FW0005", "Inverted size limits",
        "The maximum {0} must be at least the minimum", "Safety", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DiscardedElement = new("FW0006", "Discarded Fluent element",
        "The element created by '{0}' is discarded. Pass it to parent.Child(...), call .Apply(parent), or return it.",
        "Safety", DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor GridTemplate = new("FW0009", "Invalid grid template",
        "Invalid Grid '{0}' at track {1}. Use comma-separated nonnegative sizes in DIPs, Auto, * or positive weights such as 2*.",
        "Safety", DiagnosticSeverity.Error, true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Range, Async, Drawing, Size, Limits, DiscardedElement, LateChange, InvalidColor, GridTemplate, DuplicateSiblingId];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var element = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.FluentElement");
            if (element == null) return;
            var ui = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.UI");
            var fluent = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.Fluent");
            var compactExtensions = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.FluentCompactExtensions");
            var chartFactory = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.ChartFactory");
            var chartExtensions = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.ChartExtensions");
            start.RegisterOperationAction(ctx => CheckDiscardedElement(ctx, element, ui, fluent, chartFactory), OperationKind.ExpressionStatement);
            RegisterSiblingIdChecks(start, element, ui, fluent, compactExtensions, chartFactory, chartExtensions);
            var responsive = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.ResponsiveLayout");
            var extensions = start.Compilation.GetTypeByMetadataName("FluentWinUI.Skia.SkiaDrawingExtensions");
            RegisterColorChecks(start, element, extensions);
            var editor = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.FluentTextBox");
            var scene = start.Compilation.GetTypeByMetadataName("FluentWinUI.Core.RenderScene");
            var page = start.Compilation.GetTypeByMetadataName("FluentWinUI.Hosting.FluentPage");
            var window = start.Compilation.GetTypeByMetadataName("FluentWinUI.Hosting.FluentWindow");
            var host = start.Compilation.GetTypeByMetadataName("FluentWinUI.Hosting.FluentHost");
            var hostingExtensions = start.Compilation.GetTypeByMetadataName("FluentWinUI.Hosting.FluentHostingExtensions");
            start.RegisterOperationAction(ctx =>
            {
                var walker = new CaptureWalker(ctx, element, editor, extensions, ui, fluent, compactExtensions, chartExtensions, scene, page, window, host, hostingExtensions);
                foreach (var statement in ((IBlockOperation)ctx.Operation).Operations)
                    walker.Visit(statement);
            }, OperationKind.Block);
            var task = start.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            var expensive = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (string name in new[] { "SKPaint", "SKPath", "SKBitmap", "SKPictureRecorder", "SKFont" })
                if (start.Compilation.GetTypeByMetadataName("SkiaSharp." + name) is { } resource)
                    expensive.Add(resource);

            start.RegisterOperationAction(ctx =>
            {
                var call = (IInvocationOperation)ctx.Operation;
                var method = call.TargetMethod;
                var type = method.ContainingType;
                if (Same(type, extensions) && method.Name is "Draw" or "DrawShapes" or "Shapes")
                {
                    foreach (var argument in call.Arguments)
                    {
                        if (argument.Value is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda }) continue;
                        foreach (var op in lambda.Body.Descendants())
                        {
                            if (op is not IObjectCreationOperation { Type: INamedTypeSymbol created } ||
                                !expensive.Contains(created) || !IsDirect(op, lambda)) continue;
                            ctx.ReportDiagnostic(Diagnostic.Create(Drawing, op.Syntax.GetLocation(), created.Name, method.Name));
                        }
                    }
                    return;
                }
                if (!IsOrDerivesFrom(type, element) && !Same(type, responsive) && !Same(type, fluent) && !Same(type, compactExtensions) && !Same(type, ui)) return;
                if (SingleLimit(method.Name) is { } limit)
                    CheckChainedLimit(ctx, call, limit, element);
                if (method.Name is "Width" or "Height" && call.Arguments.Length == 2 &&
                    call.Arguments.FirstOrDefault(a => a.Parameter?.Name == "min")?.Value.ConstantValue is
                        { HasValue: true, Value: double min } &&
                    call.Arguments.FirstOrDefault(a => a.Parameter?.Name == "max")?.Value.ConstantValue is
                        { HasValue: true, Value: double max } && max < min)
                    ctx.ReportDiagnostic(Diagnostic.Create(Limits, call.Syntax.GetLocation(), method.Name));
                if (method.Name is "Slider" or "ValueSlider" &&
                    call.Arguments.FirstOrDefault(a => a.Parameter?.Name is "min" or "minimum")?.Value.ConstantValue is
                        { HasValue: true, Value: double low } &&
                    call.Arguments.FirstOrDefault(a => a.Parameter?.Name is "max" or "maximum")?.Value.ConstantValue is
                        { HasValue: true, Value: double high } &&
                    (!(high > low) || double.IsInfinity(high - low)))
                    ctx.ReportDiagnostic(Diagnostic.Create(Range, call.Syntax.GetLocation(), method.Name,
                        "a finite range with maximum greater than minimum"));
                if (method.Name == "Cell")
                {
                    CheckCellEnd("row", "rowSpan");
                    CheckCellEnd("column", "columnSpan");
                }
                void CheckCellEnd(string indexName, string spanName)
                {
                    var indexArg = call.Arguments.FirstOrDefault(a => a.Parameter?.Name == indexName);
                    var spanArg = call.Arguments.FirstOrDefault(a => a.Parameter?.Name == spanName);
                    if (indexArg?.Value.ConstantValue is { HasValue: true, Value: int index } &&
                        spanArg?.Value.ConstantValue is { HasValue: true, Value: int span } &&
                        index >= 0 && index < GridTrackSyntax.MaximumCellTracks && span > 0 &&
                        span <= GridTrackSyntax.MaximumCellTracks && span > GridTrackSyntax.MaximumCellTracks - index)
                        ctx.ReportDiagnostic(Diagnostic.Create(Range, spanArg.IsImplicit ? indexArg.Value.Syntax.GetLocation() :
                            spanArg.Value.Syntax.GetLocation(), spanName, "within the maximum grid track count"));
                }
                foreach (var argument in call.Arguments)
                {
                    if (argument.IsImplicit) continue;
                    var value = argument.Value;
                    if (argument.Parameter is { Type: INamedTypeSymbol { DelegateInvokeMethod: { } invoke } } parameter &&
                        (invoke.ReturnsVoid || task != null && invoke.ReturnType is INamedTypeSymbol result &&
                            IsOrDerivesFrom(result, task)))
                    {
                        CheckHandler(ctx, method, parameter, value, task, invoke.ReturnsVoid);
                        continue;
                    }
                    if (value is IConversionOperation { Type: INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } } nullable)
                        value = nullable.Operand;
                    if (!value.ConstantValue.HasValue) continue;
                    var constant = value.ConstantValue.Value;
                    if (method.Name == "Grid" && argument.Parameter is { Name: "columns" or "rows",
                        Type.SpecialType: SpecialType.System_String } trackParameter)
                    {
                        if (constant is null && trackParameter.Name == "rows") continue;
                        var tracks = (constant as string ?? "").Split(',');
                        for (int i = 0; i < tracks.Length; i++)
                        {
                            if (GridTrackSyntax.TryParse(tracks[i].Trim(), out _, out _)) continue;
                            ctx.ReportDiagnostic(Diagnostic.Create(GridTemplate, value.Syntax.GetLocation(),
                                trackParameter.Name, i + 1));
                            break;
                        }
                        continue;
                    }
                    if (constant is int integer && argument.Parameter?.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T })
                        constant = (double)integer;
                    string? expected = (method.Name, constant) switch
                    {
                        ("Text", double v) when Same(type, fluent) && argument.Parameter?.Name == "size" &&
                            !((float)v > 0 && v <= float.MaxValue) => "a positive finite text size",
                        ("Text", double v) when Same(type, fluent) && argument.Parameter?.Name == "height" &&
                            !(v >= 0 && v <= float.MaxValue) => "a finite nonnegative layout dimension",
                        ("HStack" or "VStack", double v) when argument.Parameter?.Name == "gap" &&
                            !(v >= 0 && v <= float.MaxValue) => "a finite nonnegative gap",
                        ("Circle", double v) when argument.Parameter?.Name == "diameter" &&
                            !(v > 0 && v <= float.MaxValue) => "a positive finite diameter",
                        ("Opacity", double v) when !(v >= 0 && v <= 1) => "between 0 and 1",
                        ("Slider" or "ValueSlider", double v) when argument.Parameter?.Name == "step" &&
                            !(v > 0 && v <= double.MaxValue) => "a positive finite step",
                        ("Slider" or "ValueSlider", double v) when argument.Parameter?.Name == "value" &&
                            (double.IsNaN(v) || double.IsInfinity(v)) => "a finite initial value",
                        ("AutoGrid" or "Grid", double v) when argument.Parameter?.Name == "minColumnWidth" &&
                            !(v > 0 && v <= float.MaxValue) => "a positive finite column width",
                        ("Size" or "Width" or "Height" or "MinWidth" or "MinHeight" or "MaxWidth" or "MaxHeight" or
                            "Grow" or "FlowGrow" or "Padding" or "Pad" or "Margin" or "Gap" or "AutoGrid" or "Grid",
                            double v) when !(v >= 0 && v <= float.MaxValue) => "a finite nonnegative layout dimension",
                        ("BorderRadius" or "Round", double v) when !(v >= 0 && v <= float.MaxValue) =>
                            "a finite nonnegative radius",
                        ("Font" or "FontSize" or "Scale", double v) when !((float)v > 0 && v <= float.MaxValue) =>
                            "a positive finite value",
                        ("Cell", int i) when argument.Parameter?.Name is "row" or "column" &&
                            (i < 0 || i >= GridTrackSyntax.MaximumCellTracks) => "a valid nonnegative grid index",
                        ("Cell", int i) when argument.Parameter?.Name is "rowSpan" or "columnSpan" &&
                            (i <= 0 || i > GridTrackSyntax.MaximumCellTracks) => "a positive bounded grid span",
                        ("TabIndex", int i) when i < -1 => "at least -1",
                        ("Animate", int i) when i < 0 => "a nonnegative duration",
                        _ => null
                    };
                    if (expected != null)
                        ctx.ReportDiagnostic(Diagnostic.Create(Range, argument.Value.Syntax.GetLocation(), argument.Parameter?.Name, expected));
                }

                if (method.Name == "Height" && call.Instance is IInvocationOperation width &&
                    width.TargetMethod.Name == "Width" && Same(width.TargetMethod.ContainingType, type) &&
                    IsLiteralDimension(width) && IsLiteralDimension(call) &&
                    call.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax
                        { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax } } } syntax &&
                    !syntax.ContainsDirectives && !syntax.DescendantTrivia().Any(t => !string.IsNullOrWhiteSpace(t.ToString())))
                    ctx.ReportDiagnostic(Diagnostic.Create(Size, syntax.GetLocation()));
            }, OperationKind.Invocation);
        });
    }

    private static void CheckDiscardedElement(OperationAnalysisContext context, INamedTypeSymbol element, INamedTypeSymbol? ui, INamedTypeSymbol? fluent, INamedTypeSymbol? chartFactory)
    {
        var expression = ((IExpressionStatementOperation)context.Operation).Operation;
        if (expression is ISimpleAssignmentOperation { Target: IDiscardOperation } discard)
            expression = discard.Value;

        // Follow only the receiver. Arguments such as Text(...) in parent.Child(Text(...)) are consumed.
        var current = expression;
        while (true)
        {
            if (current is IConversionOperation { OperatorMethod: null } conversion)
            {
                current = conversion.Operand;
                continue;
            }
            if (current.Type is not INamedTypeSymbol result || !IsOrDerivesFrom(result, element)) return;
            if (current is IConditionalAccessOperation conditional)
            {
                current = conditional.Operation;
                continue;
            }
            if (current is not IInvocationOperation call) return;

            var method = call.TargetMethod;
            if (method.IsStatic && (Same(method.ContainingType, element) || Same(method.ContainingType, ui) || Same(method.ContainingType, fluent) || Same(method.ContainingType, chartFactory)))
            {
                context.ReportDiagnostic(Diagnostic.Create(DiscardedElement, expression.Syntax.GetLocation(), method.Name));
                return;
            }
            if (call.Instance is { } receiver)
                current = receiver;
            else if (method.IsExtensionMethod && call.Arguments.Length > 0 && call.Arguments[0].IsImplicit)
                current = call.Arguments[0].Value;
            else
                return;
        }
    }

    private static void CheckHandler(OperationAnalysisContext context, IMethodSymbol method, IParameterSymbol parameter,
        IOperation value, INamedTypeSymbol? task, bool returnsVoid)
    {
        var argument = value;
        IOperation target = HandlerTarget(value);
        bool indirect = false;
        var model = context.Operation.SemanticModel;

        // Resolve a stable local delegate initializer in the same method. If
        // any assignment, ref/out or capture changes the delegate, do not guess.
        if (target is ILocalReferenceOperation local && model != null &&
            local.Local.DeclaringSyntaxReferences.Length == 1 &&
            local.Local.DeclaringSyntaxReferences[0].SyntaxTree == model.SyntaxTree &&
            model.GetOperation(local.Local.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken),
                context.CancellationToken) is IVariableDeclaratorOperation { Initializer: { } initializer } declaration)
        {
            IOperation scope = declaration;
            while (scope.Parent != null && scope is not IBlockOperation) scope = scope.Parent;
            bool mutable = scope.Descendants().Any(op =>
                op is IAssignmentOperation { Target: ILocalReferenceOperation written } &&
                    Same(written.Local, local.Local) ||
                op is IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out,
                    Value: ILocalReferenceOperation passed } && Same(passed.Local, local.Local));
            if (!mutable)
            {
                target = HandlerTarget(initializer.Value);
                indirect = true;
            }
        }

        if (returnsVoid && (target is IMethodReferenceOperation { Method: { IsAsync: true, ReturnsVoid: true } } ||
            target is IAnonymousFunctionOperation { Symbol.IsAsync: true }))
        {
            Report(indirect ? argument : target, "an async void handler");
            return;
        }
        if (task == null) return;

        IOperation? body = (target as IAnonymousFunctionOperation)?.Body;
        if (target is IMethodReferenceOperation named && model != null &&
            named.Method.DeclaringSyntaxReferences.Length == 1 &&
            named.Method.DeclaringSyntaxReferences[0].SyntaxTree == model.SyntaxTree)
        {
            // Deliberately bounded to the named handler body in this syntax
            // tree. No recursive call-graph or cross-assembly speculation.
            var methodDeclaration = model.GetOperation(named.Method.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken),
                context.CancellationToken);
            body = methodDeclaration switch
            {
                ILocalFunctionOperation localFunction => localFunction.Body,
                IMethodBodyOperation methodBody => (IOperation?)methodBody.BlockBody ?? methodBody.ExpressionBody,
                _ => null
            };
            indirect = body != null;
        }
        if (body == null) return;
        foreach (var statement in body.Descendants().OfType<IExpressionStatementOperation>())
        {
            var expression = statement.Operation;
            if (expression is IAssignmentOperation assignment)
            {
                if (assignment.Target is not IDiscardOperation) continue;
                expression = assignment.Value;
            }
            if (expression.Type is INamedTypeSymbol result && IsOrDerivesFrom(result, task) && InDirectBody(statement, body))
            {
                Report(indirect ? argument : expression, "a discarded task");
                if (indirect) break; // One diagnostic per handler reference.
            }
        }

        void Report(IOperation operation, string problem)
        {
            string advice = !returnsVoid ? "Await or return each task so failures are observed" :
                method.Name is "Button" or "OnClick" && parameter.Name == "click"
                    ? "Return the task using the Func<Task> overload"
                    : "Use a synchronous handler and move async work to a separate operation that handles its own errors";
            context.ReportDiagnostic(Diagnostic.Create(Async, operation.Syntax.GetLocation(),
                method.Name, problem, parameter.Name, advice));
        }
    }

    private static IOperation HandlerTarget(IOperation value)
    {
        while (true)
        {
            if (value is IDelegateCreationOperation creation) value = creation.Target;
            else if (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
            else return value;
        }
    }

    private static bool InDirectBody(IOperation operation, IOperation body)
    {
        for (var current = operation.Parent; current != null; current = current.Parent)
        {
            if (current == body) return true;
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation) return false;
        }
        return false;
    }

    private static bool IsOrDerivesFrom(INamedTypeSymbol type, INamedTypeSymbol expected)
    {
        for (INamedTypeSymbol? current = type; current != null; current = current.BaseType)
            if (Same(current, expected)) return true;
        return false;
    }

    private static bool IsLiteralDimension(IInvocationOperation call) =>
        call.Arguments.Length == 1 && call.Arguments[0].Value.ConstantValue is { HasValue: true, Value: double d }
        && d >= 0 && d <= float.MaxValue && call.Arguments[0].Syntax is ArgumentSyntax { NameColon: null };

    private static bool Same(ISymbol? x, ISymbol? y) => y != null && SymbolEqualityComparer.Default.Equals(x, y);

    private static bool IsDirect(IOperation op, IAnonymousFunctionOperation target)
    {
        for (var parent = op.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation) return parent == target;
            if (parent is ILocalFunctionOperation) return false;
        }
        return false;
    }
}
