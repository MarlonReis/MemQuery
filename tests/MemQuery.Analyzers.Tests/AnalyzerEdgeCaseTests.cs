using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MemQuery.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Xunit;

namespace MemQuery.Analyzers.Tests;

/// <summary>
/// Casos que os testes de mutação (Stryker) mostraram sem verificação: o texto dos descritores, cada operador que
/// completa uma condição booleana, código gerado, tipos parecidos com os do MemQuery e correções em casos de borda.
/// </summary>
public class AnalyzerEdgeCaseTests
{
    private const string Apoio = """
        namespace MemQuery.Falso
        {
            public sealed class Consulta
            {
                public Consulta Where(System.Func<int, bool> f) => this;

                public Consulta EqualTo(object? valor) => this;
            }
        }

        public sealed class Outra
        {
            public Outra Where(System.Func<Pessoa, bool> f) => this;

            public Outra EqualTo(object? valor) => this;
        }

        public static class Extras
        {
            public static System.Collections.Generic.HashSet<Pessoa> ToHashSet(this MemQuery.Query<Pessoa> q) => new();
        }

        public static class Ajuda
        {
            public static System.Collections.Generic.List<Pessoa> ToList(MemQuery.Query<Pessoa> q) => new();

            public static System.Collections.Generic.List<Pessoa> ToList() => new();
        }
        """;

    private static async Task<string[]> IdsAsync(string body, bool generated = false)
        => [.. (await AnalyzerHarness.AnalyzeCheckedAsync(body, Apoio, generated).ConfigureAwait(true)).Select(d => d.Id)];

    [Fact]
    public void Descriptors_HaveTheirTitlesAndDescriptions()
    {
        var todos = new MemQueryAnalyzer().SupportedDiagnostics.Concat(new MaterializationAnalyzer().SupportedDiagnostics)
            .ToDictionary(d => d.Id, d => (Titulo: d.Title.ToString(CultureInfo.InvariantCulture), Descricao: d.Description.ToString(CultureInfo.InvariantCulture), d.Category));

        Assert.Equal("Expressão booleana passada como coluna", todos["MQ0001"].Titulo);
        Assert.StartsWith("No MemQuery, Where(e => e.Coluna) inicia uma condição sobre a coluna.", todos["MQ0001"].Descricao, StringComparison.Ordinal);
        Assert.Equal("Comparação com NULL é sempre UNKNOWN", todos["MQ0002"].Titulo);
        Assert.StartsWith("Como no SQL, comparar com NULL resulta em UNKNOWN", todos["MQ0002"].Descricao, StringComparison.Ordinal);
        Assert.Equal("Resultado do MemQuery descartado", todos["MQ0003"].Titulo);
        Assert.StartsWith("Os métodos do MemQuery são puros.", todos["MQ0003"].Descricao, StringComparison.Ordinal);
        Assert.Equal("Materialização indireta de uma consulta", todos["MQ0004"].Titulo);
        Assert.StartsWith("new HashSet<T>(query), query.ToHashSet(), query.ToDictionary(...)", todos["MQ0004"].Descricao, StringComparison.Ordinal);
        Assert.All(todos.Values, d => Assert.Equal("MemQuery", d.Category));
    }

    [Theory]
    [InlineData("IsTrue()")]
    [InlineData("IsFalse()")]
    [InlineData("Not().IsTrue()")]
    [InlineData("Satisfies(v => v)")]
    [InlineData("EqualTo(true)")]
    [InlineData("NotEqualTo(true)")]
    [InlineData("In(true)")]
    [InlineData("IsNull()")]
    [InlineData("IsNotNull()")]
    [InlineData("IsDistinctFrom(true)")]
    [InlineData("IsNotDistinctFrom(true)")]
    public async Task FQ0001_EachCompletion_MakesTheConditionValid(string completion)
        => Assert.DoesNotContain("MQ0001", await IdsAsync($"var r = q.Where(p => p.Idade > 18).{completion};").ConfigureAwait(true));

    [Fact]
    public async Task FQ0001_AColumnThatIsNotALambda_IsNotReported()
        => Assert.Empty(await IdsAsync("System.Linq.Expressions.Expression<Func<Pessoa, bool>> coluna = p => p.Idade > 18; var r = q.Where(coluna).IsTrue(); var s = q.Where(coluna);").ConfigureAwait(true));

    [Theory]
    [InlineData("q.Where(p => p.Idade > 18);")]
    [InlineData("var r = new HashSet<Pessoa>(q);")]
    public async Task GeneratedCode_IsNotAnalyzed(string body)
    {
        Assert.NotEmpty(await IdsAsync(body).ConfigureAwait(true));   // fora de código gerado, cada exemplo é reportado
        Assert.Empty(await IdsAsync(body, generated: true).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("var r = new Outra().Where(p => p.Idade > 18).EqualTo(null);")]
    [InlineData("var r = new MemQuery.Falso.Consulta().Where(x => x > 1).EqualTo(null);")]
    [InlineData("new Outra().Where(p => p.Idade > 18);")]
    public async Task LookAlikeTypes_OutsideTheMemQueryAssembly_AreNotReported(string body)
        => Assert.Empty(await IdsAsync(body).ConfigureAwait(true));

    [Fact]
    public async Task FQ0002_OnlyForEqualToAndNotEqualTo()
        => Assert.DoesNotContain("MQ0002", await IdsAsync("var r = q.Where(p => p.Nome).GreaterThan(null);").ConfigureAwait(true));

    [Fact]
    public async Task FQ0003_NotReportedForMethodsThatAreNotPure()
        => Assert.DoesNotContain("MQ0003", await IdsAsync("q.ToString();").ConfigureAwait(true));

    [Theory]
    [InlineData("var r = Extras.ToHashSet(q);")]
    [InlineData("var r = pessoas.ToHashSet();")]
    [InlineData("var r = Ajuda.ToList(q).ToHashSet();")]
    [InlineData("var r = Ajuda.ToList().ToHashSet();")]
    [InlineData("var r = q.ToList().ToLookup(p => p.Idade);")]
    [InlineData("var r = q.Select(p => new KeyValuePair<int, string?>(p.Idade, p.Nome)).ToList().ToDictionary();")]
    public async Task FQ0004_NotReportedOutsideEnumerableOrWithoutAQuery(string body)
        => Assert.DoesNotContain("MQ0004", await IdsAsync(body).ConfigureAwait(true));

    [Fact]
    public async Task FQ0004_WithAComparer_AsksForTheThrowPolicy()
    {
        var (_, comComparador) = await AnalyzerHarness.DiagnoseAsync("var r = q.ToDictionary(p => p.Idade, EqualityComparer<int>.Default);", "MQ0004").ConfigureAwait(true);
        var (_, semComparador) = await AnalyzerHarness.DiagnoseAsync("var r = q.ToDictionary(p => p.Idade);", "MQ0004").ConfigureAwait(true);

        Assert.Equal("Throw", comComparador.Properties[MaterializationAnalyzer.PolicyProperty]);
        Assert.Equal("ToMap", comComparador.Properties[MaterializationAnalyzer.MethodProperty]);
        Assert.False(semComparador.Properties.ContainsKey(MaterializationAnalyzer.PolicyProperty));
    }

    [Fact]
    public async Task FQ0004_Fix_ParenthesizesAComplexSource()
        => Assert.Equal("var r = (true ? q : q).ToSet();", await AnalyzerHarness.FixAsync("var r = new HashSet<Pessoa>(true ? q : q);", "MQ0004").ConfigureAwait(true));

    [Fact]
    public async Task FQ0004_Fix_AddsTheMemQueryUsing_WhenMissing()
    {
        const string source = """
            using System.Collections.Generic;

            public static class E
            {
                public static void R(List<int> l)
                {
                    var q = MemQuery.Query.From(l);
                    var r = new HashSet<int>(q);
                }
            }
            """;

        var corrigido = await AnalyzerHarness.FixRawAsync(source, "MQ0004").ConfigureAwait(true);

        Assert.StartsWith("using System.Collections.Generic;\r\nusing MemQuery;", corrigido.ReplaceLineEndings("\r\n"), StringComparison.Ordinal);
        Assert.Contains("var r = q.ToSet();", corrigido, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = q.Where(p => p.Idade > 18).ToList();", "MQ0001")]
    [InlineData("var r = q.Where(p => p.Salario).EqualTo(null);", "MQ0002")]
    [InlineData("var r = q.ToHashSet();", "MQ0004")]
    public async Task Fixes_HonorCancellation(string body, string id)
    {
        var (document, diagnostic) = await AnalyzerHarness.DiagnoseAsync(body, id).ConfigureAwait(true);
        var fixer = id == "MQ0004" ? (Microsoft.CodeAnalysis.CodeFixes.CodeFixProvider)new MaterializationCodeFixProvider() : new MemQueryCodeFixProvider();
        var action = Assert.Single(await AnalyzerHarness.ActionsAsync(document, diagnostic, fixer).ConfigureAwait(true));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => action.GetOperationsAsync(new CancellationToken(canceled: true))).ConfigureAwait(true);
    }

    [Fact]
    public async Task Fixes_IgnoreDiagnosticsTheyCannotHandle()
    {
        var (document, diagnostic) = await AnalyzerHarness.DiagnoseAsync("var r = q.ToHashSet();", "MQ0004").ConfigureAwait(true);
        var root = (await document.GetSyntaxRootAsync().ConfigureAwait(true))!;
        var semPropriedade = Diagnostic.Create(diagnostic.Descriptor, diagnostic.Location);
        var noArquivo = Diagnostic.Create(new DiagnosticDescriptor("MQ0002", "t", "m", "MemQuery", DiagnosticSeverity.Warning, true), Location.Create(root.SyntaxTree, root.Span));

        Assert.Empty(await AnalyzerHarness.ActionsAsync(document, semPropriedade, new MaterializationCodeFixProvider()).ConfigureAwait(true));
        Assert.Empty(await AnalyzerHarness.ActionsAsync(document, noArquivo, new MemQueryCodeFixProvider()).ConfigureAwait(true));
    }
}
