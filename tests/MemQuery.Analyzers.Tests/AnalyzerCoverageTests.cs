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
}
