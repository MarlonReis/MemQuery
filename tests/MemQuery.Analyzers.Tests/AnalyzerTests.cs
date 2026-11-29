using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace MemQuery.Analyzers.Tests;

public class AnalyzerTests
{
    [Theory]
    [InlineData("var r = q.Where(p => p.Idade > 18).ToList();", "Where")]
    [InlineData("var r = q.Where(p => p.Nome).EqualTo(\"a\").And(p => p.Idade >= 18 && p.Ativo == true);", "And")]
    [InlineData("var r = q.Where(p => p.Nome).EqualTo(\"a\").Or(p => !(p.Idade > 18));", "Or")]
    [InlineData("var r = q.Where(p => p.Nome!.StartsWith(\"A\"));", "Where")]
    public async Task FQ0001_BooleanExpressionAsColumn(string code, string method)
    {
        var diagnostic = Assert.Single((await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true)).Where(d => d.Id == "FQ0001"));
        Assert.Contains($"'{method}'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = q.Where(p => p.Idade > 18).IsTrue();")]
    [InlineData("var r = q.Where(p => p.Idade > 18).Not().IsTrue();")]
    [InlineData("var r = q.Where(p => p.Ativo).EqualTo(true);")]
    [InlineData("var r = q.Where(p => p.Idade).GreaterThan(18);")]
    [InlineData("var r = q.Filter(p => p.Idade > 18);")]
    [InlineData("var r = pessoas.Where(p => p.Idade > 18).ToList();")]
    public async Task FQ0001_NotReportedForValidUses(string code)
        => Assert.DoesNotContain(await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true), d => d.Id == "FQ0001");

    [Fact]
    public async Task FQ0001_FixUsesFilter()
    {
        var fixedCode = await AnalyzerHarness.FixAsync("var r = q.Where(p => p.Idade > 18).ToList();", "FQ0001").ConfigureAwait(true);
        Assert.Equal("var r = q.Filter(p => p.Idade > 18).ToList();", fixedCode);
    }

    [Fact]
    public async Task FQ0001_OrHasNoAutomaticFix()
    {
        const string code = "var r = q.Where(p => p.Nome).EqualTo(\"a\").Or(p => p.Idade > 18);";
        Assert.Equal(code, await AnalyzerHarness.FixAsync(code, "FQ0001").ConfigureAwait(true));
    }

    [Theory]
    [InlineData("var r = q.Where(p => p.Salario).EqualTo(null);", "IsNull")]
    [InlineData("var r = q.Where(p => p.Nome).NotEqualTo(null);", "IsNotNull")]
    [InlineData("var r = q.Where(p => p.Nome).NotEqualTo(default);", "IsNotNull")]
    public async Task FQ0002_ComparisonWithNull(string code, string replacement)
    {
        var diagnostic = Assert.Single((await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true)).Where(d => d.Id == "FQ0002"));
        Assert.Contains(replacement, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = q.Where(p => p.Salario).EqualTo(null).ToList();", "var r = q.Where(p => p.Salario).IsNull().ToList();")]
    [InlineData("var r = q.Where(p => p.Nome).NotEqualTo(null);", "var r = q.Where(p => p.Nome).IsNotNull();")]
    public async Task FQ0002_FixUsesNullTest(string code, string expected)
        => Assert.Equal(expected, await AnalyzerHarness.FixAsync(code, "FQ0002").ConfigureAwait(true));

    [Theory]
    [InlineData("var r = q.Where(p => p.Salario).EqualTo(0m);")]
    [InlineData("var r = q.Where(p => p.Salario).IsNull();")]
    public async Task FQ0002_NotReportedForValidUses(string code)
        => Assert.DoesNotContain(await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true), d => d.Id == "FQ0002");

    [Theory]
    [InlineData("q.Update(p => p with { Idade = p.Idade + 1 });", "Update")]
    [InlineData("q.Where(p => p.Idade).GreaterThan(18);", "GreaterThan")]
    [InlineData("q.OrderBy(p => p.Nome);", "OrderBy")]
    [InlineData("q.Delete();", "Delete")]
    public async Task FQ0003_DiscardedResult(string code, string method)
    {
        var diagnostic = Assert.Single((await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true)).Where(d => d.Id == "FQ0003"));
        Assert.Contains($"'{method}'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = q.Update(p => p with { Idade = 1 });")]
    [InlineData("_ = q.Delete();")]
    [InlineData("pessoas.Add(new Pessoa(null, 1, null, null));")]
    [InlineData("foreach (var p in q.Where(p => p.Idade).GreaterThan(18)) { }")]
    public async Task FQ0003_NotReportedWhenResultIsUsed(string code)
        => Assert.DoesNotContain(await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true), d => d.Id == "FQ0003");

    [Fact]
    public void Descriptors_AreRegistered()
    {
        var analyzer = new FluentQueryAnalyzer();
        Assert.Equal(["FQ0001", "FQ0002", "FQ0003"], analyzer.SupportedDiagnostics.Select(d => d.Id).ToArray());
        Assert.Equal(["FQ0001", "FQ0002"], new FluentQueryCodeFixProvider().FixableDiagnosticIds.ToArray());
        Assert.NotNull(new FluentQueryCodeFixProvider().GetFixAllProvider());
        Assert.Throws<System.ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
