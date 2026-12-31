using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace FluentWinUI.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp), Shared]
public sealed class FluentCodeFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds => ["FW0002", "FW0004"];
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root == null) return;
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (diagnostic.Id == "FW0002")
        {
            var argument = node.Ancestors().OfType<ArgumentSyntax>().FirstOrDefault();
            if (argument?.Parent?.Parent is not InvocationExpressionSyntax call) return;
            var replacement = ReturnTask(argument.Expression, node);
            if (replacement == null) return;

            // Only offer the edit if C# actually selects the task-observing Fluent overload.
            var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
            var updated = call.ReplaceNode(argument.Expression, replacement);
            if (model == null || model.GetSpeculativeSymbolInfo(call.SpanStart, updated, SpeculativeBindingOption.BindAsExpression)
                .Symbol is not IMethodSymbol { Name: "OnClick" or "Button" } method ||
                !IsFluentBuilder(method.ContainingType,
                    model.Compilation.GetTypeByMetadataName("FluentWinUI.Core.FluentElement"))) return;
            var task = model.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task");
            if (method.Parameters.Any(p => p.Name == "click" && p.Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } &&
                SymbolEqualityComparer.Default.Equals(invoke.ReturnType, task)))
                Offer("Return the task from the click handler", argument.Expression, replacement);
        }
        else if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax
            { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax width } inner } } outer)
        {
            var args = inner.ArgumentList.AddArguments(outer.ArgumentList.Arguments[0]);
            var next = inner.WithExpression(width.WithName(SyntaxFactory.IdentifierName("Size")))
                .WithArgumentList(args).WithTriviaFrom(outer).WithAdditionalAnnotations(Formatter.Annotation);
            Offer("Use Size", outer, next);
        }

        void Offer(string title, SyntaxNode original, SyntaxNode replacement) =>
            context.RegisterCodeFix(CodeAction.Create(title, _ =>
                Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(original, replacement))),
                diagnostic.Id), diagnostic);
    }

    private static bool IsFluentBuilder(INamedTypeSymbol type, INamedTypeSymbol? element)
    {
        if (element == null || !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, element.ContainingAssembly))
            return false;
        for (INamedTypeSymbol? current = type; current != null; current = current.BaseType)
            if (SymbolEqualityComparer.Default.Equals(current, element)) return true;
        return false;
    }

    private static ExpressionSyntax? ReturnTask(ExpressionSyntax handler, SyntaxNode node)
    {
        // Keep the async lambda intact. Removing only the cast lets overload resolution choose Func<Task>.
        if (handler is CastExpressionSyntax { Expression: ParenthesizedExpressionSyntax parentheses } cast &&
            parentheses.Expression == node && node is ParenthesizedLambdaExpressionSyntax lambda &&
            !lambda.AsyncKeyword.IsKind(SyntaxKind.None) &&
            !cast.DescendantTrivia().Any(t => t.SpanStart < parentheses.SpanStart && !string.IsNullOrWhiteSpace(t.ToString())))
            return parentheses.WithLeadingTrivia(cast.GetLeadingTrivia());

        // Returning early from a conditional or a longer block could skip other work.
        if (handler is ParenthesizedLambdaExpressionSyntax { Block.Statements.Count: 1 } block &&
            block.Block.Statements[0] is ExpressionStatementSyntax statement &&
            statement.Expression == node && node is InvocationExpressionSyntax invocation)
        {
            var result = SyntaxFactory.ReturnStatement(invocation.WithoutLeadingTrivia())
                .WithReturnKeyword(SyntaxFactory.Token(SyntaxKind.ReturnKeyword).WithTrailingTrivia(SyntaxFactory.Space))
                .WithSemicolonToken(statement.SemicolonToken).WithLeadingTrivia(statement.GetLeadingTrivia());
            return block.ReplaceNode(statement, result);
        }
        return null;
    }
}
