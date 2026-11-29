using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace MemQuery.Analyzers.Tests;

/// <summary>
/// Quem o compilador escolhe quando o LINQ ou a BCL têm um método com o mesmo nome (ADR 0019, D2 e D9): sobre
/// <c>Query&lt;T&gt;</c>, a extensão do MemQuery; sobre outra sequência, a do LINQ.
/// </summary>
public class OverloadResolutionTests
{
    private static async Task<string> ContainingTypeOf(string body)
    {
        var document = AnalyzerHarness.CreateDocument(body);
        var model = (await document.GetSemanticModelAsync().ConfigureAwait(false))!;
        var root = await document.GetSyntaxRootAsync().ConfigureAwait(false);
        var errors = model.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Empty(errors);
        // A chamada mais externa da última declaração do trecho.
        var invocation = root!.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().Last().DescendantNodes().OfType<InvocationExpressionSyntax>().First();
        var method = (IMethodSymbol)model.GetSymbolInfo(invocation).Symbol!;
        return method.ContainingType.ToDisplayString();
    }

    [Theory]
    [InlineData("var r = q.ToList();", "MemQuery.ListMaterializationExtensions")]
    [InlineData("var r = q.ToArray();", "MemQuery.ListMaterializationExtensions")]
    [InlineData("var r = q.Where(p => p.Idade).GreaterThan(1).ToList();", "MemQuery.ListMaterializationExtensions")]
    [InlineData("var r = q.ToFrozenSet();", "MemQuery.SetMaterializationExtensions")]
    [InlineData("var r = q.Select(p => p.Idade).ToImmutableSortedSet();", "MemQuery.SetMaterializationExtensions")]
    [InlineData("var r = System.Collections.Frozen.FrozenSet.ToFrozenSet(pessoas);", "System.Collections.Frozen.FrozenSet")]
    [InlineData("var r = q.ToLookup(p => p.Idade);", "MemQuery.MultiMapMaterializationExtensions")]
    [InlineData("var r = q.ToLookup(p => p.Idade, p => p.Nome);", "MemQuery.MultiMapMaterializationExtensions")]
    [InlineData("var r = pessoas.ToLookup(p => p.Idade);", "System.Linq.Enumerable")]
    [InlineData("var r = q.ToMap(p => p.Idade, DuplicateKeyPolicy.KeepFirst);", "MemQuery.MapMaterializationExtensions")]
    [InlineData("var r = q.GroupBy(p => p.Idade).ToLookup();", "MemQuery.GroupedMaterializationExtensions")]
    [InlineData("var r = pessoas.ToList();", "System.Linq.Enumerable")]
    [InlineData("var r = pessoas.Where(p => p.Idade > 1).ToArray();", "System.Linq.Enumerable")]
    [InlineData("var r = ((IEnumerable<Pessoa>)q).ToList();", "System.Linq.Enumerable")]
    [InlineData("var r = q.ToHashSet();", "System.Linq.Enumerable")]
    [InlineData("var r = q.ToDictionary(p => p.Idade);", "System.Linq.Enumerable")]
    [InlineData("var r = q.ToAsyncEnumerable();", "MemQuery.AsyncMaterializationExtensions")]
    [InlineData("var r = q.Where(p => p.Idade).GreaterThan(1).ToChannel();", "MemQuery.AsyncMaterializationExtensions")]
    public async Task OnQuery_FluentQueryWins_ElsewhereLinqStays(string body, string expected)
        => Assert.Equal(expected, await ContainingTypeOf(body).ConfigureAwait(true));

    [Fact]
    public async Task ImmutableArray_WithBothNamespaces_PicksFluentQueryOnQuery()
    {
        const string body = "var r = System.Collections.Immutable.ImmutableArray.ToImmutableArray(pessoas); var s = q.ToImmutableArray();";
        Assert.Equal("MemQuery.ListMaterializationExtensions", await ContainingTypeOf(body).ConfigureAwait(true));
    }

#if NET10_0_OR_GREATER
    // D9: no net10 a BCL traz System.Linq.AsyncEnumerable.ToAsyncEnumerable(IEnumerable<T>). Sobre Query<T> vence o
    // MemQuery; sobre outra sequência, a BCL.
    [Theory]
    [InlineData("var r = q.ToAsyncEnumerable();", "MemQuery.AsyncMaterializationExtensions")]
    [InlineData("var r = pessoas.ToAsyncEnumerable();", "System.Linq.AsyncEnumerable")]
    public async Task OnNet10_ToAsyncEnumerable_QueryPicksFluentQuery(string body, string expected)
        => Assert.Equal(expected, await ContainingTypeOf(body).ConfigureAwait(true));
#endif
}
