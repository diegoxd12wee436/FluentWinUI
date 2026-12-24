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
            // Do not rewrite async void method groups, blocks discarding tasks or addressable delegates.
            if (node is not ParenthesizedLambdaExpressionSyntax lambda || lambda.AsyncKeyword.IsKind(SyntaxKind.None))
                return;
            var call = lambda.Ancestors().OfType<InvocationExpressionSyntax>().FirstOrDefault();
            if (call?.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "OnClick" } member) return;
            Offer("Use OnClickAsync", member.Name, SyntaxFactory.IdentifierName("OnClickAsync").WithTriviaFrom(member.Name));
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
}
