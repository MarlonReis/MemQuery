using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace MemQuery.Analyzers.Tests;

/// <summary>Formas de código que só a cobertura de ramos mostrou sem teste (ADR 0026).</summary>
public class AnalyzerCoverageTests
{
    private const string Apoio = """
        public static class Global
        {
            public static int Um() => 1;
        }
        """;

    private static async Task<string[]> IdsAsync(string body)
        => [.. (await AnalyzerHarness.AnalyzeCheckedAsync(body, Apoio).ConfigureAwait(true)).Select(d => d.Id)];

    [Fact]
    public async Task FQ0001_QuerySyntax_PointsAtTheWhereClause()
    {
        var diagnosticos = await AnalyzerHarness.AnalyzeCheckedAsync("var r = from p in q where p.Idade > 18 select p;").ConfigureAwait(true);
        var mq = Assert.Single(diagnosticos, d => d.Id == "MQ0001");
        Assert.Equal("where p.Idade > 18", (await mq.Location.SourceTree!.GetTextAsync().ConfigureAwait(true)).ToString(mq.Location.SourceSpan));

        // O corretor não tem o que trocar numa cláusula where.
        var (document, diagnostic) = await AnalyzerHarness.DiagnoseAsync("var r = from p in q where p.Idade > 18 select p;", "MQ0001").ConfigureAwait(true);
        Assert.Empty(await AnalyzerHarness.ActionsAsync(document, diagnostic, new MemQueryCodeFixProvider()).ConfigureAwait(true));
    }

    [Fact]
    public async Task FQ0001_MethodCallBody_IsReported()
        => Assert.Contains("MQ0001", await IdsAsync("var r = q.Where(p => p.Nome!.StartsWith(\"A\"));").ConfigureAwait(true));

    [Fact]
    public async Task FQ0001_ConstantBody_IsNotReported()
        => Assert.DoesNotContain("MQ0001", await IdsAsync("var r = q.Where(p => true);").ConfigureAwait(true));

    [Fact]
    public async Task GlobalNamespaceCalls_AreIgnored()
        => Assert.Empty(await IdsAsync("var r = Global.Um();").ConfigureAwait(true));

    [Fact]
    public async Task FQ0004_InstanceIntermediateOutsideAQuery_IsNotReported()
        => Assert.DoesNotContain("MQ0004", await IdsAsync("var r = new List<Pessoa>().ToArray().ToHashSet();").ConfigureAwait(true));

    private const string OutrosHashSets = """
        namespace Outro
        {
            public sealed class HashSet<T>
            {
                public HashSet(System.Collections.Generic.IEnumerable<T> itens) { }
            }
        }

        namespace System.Collections.Generic
        {
            // Mesmo nome e namespace do HashSet<T> da BCL, mas sem parâmetro de tipo.
            public sealed class HashSet
            {
                public HashSet(IEnumerable<int> itens) { }
            }
        }
        """;

    [Theory]
    [InlineData("var r = new Outro.HashSet<Pessoa>(q);")]
    [InlineData("var r = new HashSet(q.Select(p => p.Idade));")]
    public async Task FQ0004_HashSetFromAnotherNamespace_IsNotReported(string code)
        => Assert.DoesNotContain("MQ0004", (await AnalyzerHarness.AnalyzeCheckedAsync(code, OutrosHashSets).ConfigureAwait(true)).Select(d => d.Id));

    [Theory]
    [InlineData("var r = q.Select(p => new KeyValuePair<int, string?>(p.Idade, p.Nome)).ToList().ToDictionary(EqualityComparer<int>.Default);")]
    [InlineData("var r = q.ToList().Concat(pessoas).ToHashSet();")]
    [InlineData("var r = q.ToList().Distinct().ToHashSet();")]
    [InlineData("var r = pessoas.ToArray().ToHashSet();")]
    [InlineData("var r = new HashSet<Pessoa>();")]
    public async Task FQ0004_OtherChains_AreNotReported(string code)
        => Assert.DoesNotContain("MQ0004", await IdsAsync(code).ConfigureAwait(true));

    [Theory]
    [InlineData("var h = new { Q = q }; var r = new HashSet<Pessoa>(h.Q);", "var h = new { Q = q }; var r = h.Q.ToSet();")]
    [InlineData("var qs = new[] { q }; var r = new HashSet<Pessoa>(qs[0]);", "var qs = new[] { q }; var r = qs[0].ToSet();")]
    [InlineData("var r = new HashSet<Pessoa>(DateTime.Now.Second > 0 ? q : q);", "var r = (DateTime.Now.Second > 0 ? q : q).ToSet();")]
    public async Task FQ0004_Fix_ParenthesizesOnlyWhenNeeded(string code, string expected)
        => Assert.Equal(expected, await AnalyzerHarness.FixAsync(code, "MQ0004").ConfigureAwait(true));

    [Fact]
    public async Task FQ0001_UnaryBody_IsReported()
        => Assert.Contains("MQ0001", await IdsAsync("var r = q.Where(p => !(p.Idade > 1));").ConfigureAwait(true));

    [Theory]
    [InlineData("System.Linq.Expressions.Expression<Func<Pessoa, bool>> e = p => p.Idade > 1; var r = q.Where(e);")]
    [InlineData("var r = SqlBool.And(SqlBool.True, SqlBool.False);")]
    public async Task FQ0001_WithoutAnInlineLambda_IsNotReported(string code)
        => Assert.DoesNotContain("MQ0001", await IdsAsync(code).ConfigureAwait(true));

    [Fact]
    public async Task FQ0002_DefaultOfANullableValue_IsReported()
        => Assert.Contains("MQ0002", await IdsAsync("var r = q.Where(p => p.Salario).EqualTo(default);").ConfigureAwait(true));

    [Theory]
    [InlineData("var r = q.Where(p => p.Nome).EqualTo(\"a\");")]
    [InlineData("string? x = null; var r = q.Where(p => p.Nome).EqualTo(x);")]
    public async Task FQ0002_NonNullOrUnknownValues_AreNotReported(string code)
        => Assert.DoesNotContain("MQ0002", await IdsAsync(code).ConfigureAwait(true));
}
