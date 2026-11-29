using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MemQuery.Analyzers;

/// <summary>
/// Correções: MQ0001 troca <c>Where</c>/<c>And</c> por <c>Filter</c>; MQ0002 troca <c>EqualTo(null)</c> por
/// <c>IsNull()</c> e <c>NotEqualTo(null)</c> por <c>IsNotNull()</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MemQueryCodeFixProvider))]
[Shared]
public sealed class MemQueryCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create(DiagnosticIds.BooleanLambdaInWhere, DiagnosticIds.ComparisonWithNull);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // Documento C#: sempre tem árvore de sintaxe.
        var root = (await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false))!;
        foreach (var diagnostic in context.Diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan) is not SimpleNameSyntax name
                || name.Parent is not MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } access)
            {
                continue;
            }

            if (diagnostic.Id == DiagnosticIds.BooleanLambdaInWhere && name.Identifier.ValueText is "Where" or "And")
            {
                context.RegisterCodeFix(
                    CodeAction.Create("Usar Filter(...)", ct => Rename(context.Document, root, name, "Filter", ct), "MQ0001-Filter"),
                    diagnostic);
            }
            else if (diagnostic.Id == DiagnosticIds.ComparisonWithNull)
            {
                var replacement = name.Identifier.ValueText == "EqualTo" ? "IsNull" : "IsNotNull";
                context.RegisterCodeFix(
                    CodeAction.Create($"Usar {replacement}()", ct => ReplaceWithNullTest(context.Document, root, invocation, access, replacement, ct), "MQ0002-" + replacement),
                    diagnostic);
            }
        }
    }

    private static Task<Document> Rename(Document document, SyntaxNode root, SimpleNameSyntax name, string newName, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : o CodeAction já verifica o cancelamento antes de chamar esta função, que não espera nada.
        cancellationToken.ThrowIfCancellationRequested();
        var renamed = SyntaxFactory.IdentifierName(newName).WithTriviaFrom(name);
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(name, renamed)));
    }

    private static Task<Document> ReplaceWithNullTest(
        Document document, SyntaxNode root, InvocationExpressionSyntax invocation, MemberAccessExpressionSyntax access, string newName, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : o CodeAction já verifica o cancelamento antes de chamar esta função, que não espera nada.
        cancellationToken.ThrowIfCancellationRequested();
        var replaced = invocation
            .WithExpression(access.WithName(SyntaxFactory.IdentifierName(newName).WithTriviaFrom(access.Name)))
            .WithArgumentList(SyntaxFactory.ArgumentList().WithTriviaFrom(invocation.ArgumentList));
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(invocation, replaced)));
    }
}
