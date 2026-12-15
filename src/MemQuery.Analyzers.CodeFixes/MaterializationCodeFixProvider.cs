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
/// Correção do MQ0004: <c>new HashSet&lt;T&gt;(q)</c> e <c>q.ToList().ToHashSet()</c> viram <c>q.ToSet()</c>;
/// <c>q.ToList().ToDictionary(k, v)</c> vira <c>q.ToMap(k, v)</c>. Com comparador, o <c>ToMap</c> recebe também
/// <c>DuplicateKeyPolicy.Throw</c>, que é o comportamento do <c>ToDictionary</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MaterializationCodeFixProvider))]
[Shared]
public sealed class MaterializationCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(DiagnosticIds.IndirectMaterialization);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            if (root is null
                || !diagnostic.Properties.TryGetValue(MaterializationAnalyzer.MethodProperty, out var method)
                || method is null
                || root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax target)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create($"Usar {method}()", ct => Replace(context.Document, root, target, diagnostic, method, ct), "MQ0004-" + method),
                diagnostic);
        }
    }

    private static Task<Document> Replace(Document document, SyntaxNode root, ExpressionSyntax target, Diagnostic diagnostic, string method, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : o CodeAction já verifica o cancelamento antes de chamar esta função, que não espera nada.
        cancellationToken.ThrowIfCancellationRequested();
        var nodes = diagnostic.AdditionalLocations.Select(l => (ExpressionSyntax)root.FindNode(l.SourceSpan, getInnermostNodeForTie: true)).ToList();
        var arguments = nodes.Skip(1).Select(n => SyntaxFactory.Argument(n.WithoutTrivia())).ToList();
        if (diagnostic.Properties.ContainsKey(MaterializationAnalyzer.PolicyProperty))
        {
            arguments.Add(SyntaxFactory.Argument(SyntaxFactory.ParseExpression("DuplicateKeyPolicy.Throw")));
        }

        var source = nodes[0].WithoutTrivia();
        var receiver = source is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax
            ? source
            : SyntaxFactory.ParenthesizedExpression(source);
        var replacement = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, SyntaxFactory.IdentifierName(method)),
                SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(arguments)))
            .WithTriviaFrom(target);
        var updated = root.ReplaceNode(target, replacement);
        return Task.FromResult(document.WithSyntaxRoot(WithMemQueryUsing(updated)));
    }

    /// <summary><c>ToSet</c>, <c>ToMap</c> e <c>DuplicateKeyPolicy</c> estão no namespace <c>MemQuery</c>.</summary>
    private static SyntaxNode WithMemQueryUsing(SyntaxNode root)
        => root is CompilationUnitSyntax unit && !unit.Usings.Any(u => u.Name?.ToString() == "MemQuery")
            ? unit.AddUsings(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("MemQuery")).NormalizeWhitespace().WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed))
            : root;
}
