using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Xunit;

namespace MemQuery.Analyzers.Tests;

public class MaterializationAnalyzerTests
{
    [Theory]
    [InlineData("var r = new HashSet<Pessoa>(q);", "ToSet()")]
    [InlineData("var r = new HashSet<Pessoa>(q.Where(p => p.Idade).GreaterThan(1), EqualityComparer<Pessoa>.Default);", "ToSet()")]
    [InlineData("var r = q.ToHashSet();", "ToSet()")]
    [InlineData("var r = q.ToList().ToHashSet();", "ToSet()")]
    [InlineData("var r = q.ToArray().ToHashSet();", "ToSet()")]
    [InlineData("var r = q.ToDictionary(p => p.Idade);", "ToMap()")]
    [InlineData("var r = q.ToList().ToDictionary(p => p.Idade, p => p.Nome);", "ToMap()")]
    [InlineData("var r = q.ToArray().ToDictionary(p => p.Nome ?? \"\", StringComparer.OrdinalIgnoreCase);", "ToMap()")]
    public async Task FQ0004_IndirectMaterialization(string code, string method)
    {
        var diagnostic = Assert.Single((await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true)).Where(d => d.Id == "MQ0004"));
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Contains($"'{method}'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = q.ToSet();")]
    [InlineData("var r = q.ToMap(p => p.Idade);")]
    [InlineData("var r = pessoas.ToHashSet();")]
    [InlineData("var r = new HashSet<Pessoa>(pessoas);")]
    [InlineData("var r = pessoas.ToList().ToDictionary(p => p.Idade);")]
    [InlineData("var r = new HashSet<Pessoa>(10);")]
    [InlineData("var r = new HashSet<Pessoa>(q) { new Pessoa(null, 1, null, null) };")]
    [InlineData("var lista = q.ToList(); var r = lista.ToHashSet();")]
    [InlineData("var r = q.Select(p => new KeyValuePair<int, string?>(p.Idade, p.Nome)).ToList().ToDictionary();")]
    public async Task FQ0004_NotReportedForOtherUses(string code)
        => Assert.DoesNotContain(await AnalyzerHarness.AnalyzeAsync(code).ConfigureAwait(true), d => d.Id == "MQ0004");

    [Theory]
    [InlineData("var r = new HashSet<Pessoa>(q);", "var r = q.ToSet();")]
    [InlineData("var r = new HashSet<Pessoa>(q, EqualityComparer<Pessoa>.Default);", "var r = q.ToSet(EqualityComparer<Pessoa>.Default);")]
    [InlineData("var r = q.ToList().ToHashSet();", "var r = q.ToSet();")]
    [InlineData("var r = q.Where(p => p.Idade).GreaterThan(1).ToHashSet();", "var r = q.Where(p => p.Idade).GreaterThan(1).ToSet();")]
    [InlineData("var r = q.ToList().ToDictionary(p => p.Idade);", "var r = q.ToMap(p => p.Idade);")]
    [InlineData("var r = q.ToArray().ToDictionary(p => p.Idade, p => p.Nome);", "var r = q.ToMap(p => p.Idade, p => p.Nome);")]
    [InlineData("var r = q.ToList().ToDictionary(p => p.Nome ?? \"\", StringComparer.OrdinalIgnoreCase);", "var r = q.ToMap(p => p.Nome ?? \"\", StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.Throw);")]
    [InlineData("var r = q.ToDictionary(elementSelector: p => p.Nome, keySelector: p => p.Idade);", "var r = q.ToMap(p => p.Idade, p => p.Nome);")]
    [InlineData("var r = new HashSet<Pessoa>(pessoas.AsQuery());", "var r = pessoas.AsQuery().ToSet();")]
    public async Task FQ0004_FixUsesTheDirectMethod(string code, string expected)
        => Assert.Equal(expected, await AnalyzerHarness.FixAsync(code, "MQ0004").ConfigureAwait(true));

    [Fact]
    public async Task FQ0004_FixedCodeCompilesAndIsClean()
    {
        var fixedCode = await AnalyzerHarness.FixAsync("var r = q.ToList().ToDictionary(p => p.Nome ?? \"\", StringComparer.Ordinal);", "MQ0004").ConfigureAwait(true);
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(fixedCode).ConfigureAwait(true);
        Assert.DoesNotContain(diagnostics, d => d.Id == "MQ0004");
        var compilation = (await AnalyzerHarness.CreateDocument(fixedCode).Project.GetCompilationAsync().ConfigureAwait(true))!;
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Descriptors_AreRegistered()
    {
        var analyzer = new MaterializationAnalyzer();
        Assert.Equal(["MQ0004"], analyzer.SupportedDiagnostics.Select(d => d.Id).ToArray());
        Assert.Equal(["MQ0004"], new MaterializationCodeFixProvider().FixableDiagnosticIds.ToArray());
        Assert.NotNull(new MaterializationCodeFixProvider().GetFixAllProvider());
        Assert.Throws<System.ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
