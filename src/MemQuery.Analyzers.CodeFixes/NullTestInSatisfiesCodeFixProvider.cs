using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MemQuery.Analyzers;

/// <summary>
/// Correção do MQ0005: <c>Satisfies(s =&gt; string.IsNullOrEmpty(s))</c> vira <c>IsNullOrEmpty()</c>, que testa o nulo de
/// verdade (o mesmo para <c>IsNullOrWhiteSpace</c> e as formas negadas).
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(NullTestInSatisfiesCodeFixProvider))]
[Shared]
public sealed class NullTestInSatisfiesCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticIds.NullTestInSatisfies);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // Documento C#: sempre tem árvore de sintaxe.
        var root = (await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false))!;
        foreach (var diagnostic in context.Diagnostics)
        {
            if (!diagnostic.Properties.TryGetValue(NullTestInSatisfiesAnalyzer.OperatorProperty, out var replacement)
                || root.FindNode(diagnostic.Location.SourceSpan) is not SimpleNameSyntax name
                || name.Parent is not MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } access)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create($"Usar {replacement}()", ct => Replace(context.Document, root, invocation, access, replacement!, ct), "MQ0005-" + replacement),
                diagnostic);
        }
    }

    private static Task<Document> Replace(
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
