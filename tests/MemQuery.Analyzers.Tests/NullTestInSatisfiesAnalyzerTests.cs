using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Xunit;

namespace MemQuery.Analyzers.Tests;

/// <summary>MQ0005: teste de nulo de <see cref="string"/> dentro de <c>Satisfies</c>, que nunca recebe <c>NULL</c>.</summary>
public class NullTestInSatisfiesAnalyzerTests
{
    private const string Apoio = """
        public static class Texto
        {
            public static bool IsNullOrEmpty(string? s) => s is null;
        }

        public static class Outro
        {
            public static bool Satisfies(Func<string?, bool> teste) => teste(null);
        }

        namespace MemQuery
        {
            public static class Falso
            {
                public static bool Satisfies(Func<string?, bool> teste) => teste(null);
            }
        }
        """;

    private static async Task<Diagnostic[]> Mq0005Async(string body)
        => [.. (await AnalyzerHarness.AnalyzeCheckedAsync(body, Apoio).ConfigureAwait(true)).Where(d => d.Id == "MQ0005")];

    [Theory]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s));", "IsNullOrEmpty")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrWhiteSpace(s));", "IsNullOrWhiteSpace")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => !string.IsNullOrEmpty(s));", "IsNotNullOrEmpty")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => !string.IsNullOrWhiteSpace(s));", "IsNotNullOrWhiteSpace")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(string.IsNullOrWhiteSpace);", "IsNullOrWhiteSpace")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => { return string.IsNullOrEmpty(s); });", "IsNullOrEmpty")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => (bool)string.IsNullOrEmpty((string?)s));", "IsNullOrEmpty")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => !(bool)string.IsNullOrEmpty(s));", "IsNotNullOrEmpty")]
    [InlineData("var r = q.Where(p => p.Nome).Not().Satisfies(s => string.IsNullOrEmpty(s));", "IsNullOrEmpty")]
    [InlineData("ICondition<Pessoa, string?> c = q.Where(p => p.Nome); var r = c.Satisfies(s => string.IsNullOrEmpty(s));", "IsNullOrEmpty")]
    public async Task Reported_WithTheEquivalentOperator(string body, string replacement)
    {
        var diagnostic = Assert.Single(await Mq0005Async(body).ConfigureAwait(true));
        Assert.Equal($"O teste de 'Satisfies' nunca recebe NULL, então as linhas nulas ficam de fora: use '{replacement}()'", diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(replacement, diagnostic.Properties[NullTestInSatisfiesAnalyzer.OperatorProperty]);
        Assert.Equal("Satisfies", (await diagnostic.Location.SourceTree!.GetTextAsync().ConfigureAwait(true)).ToString(diagnostic.Location.SourceSpan));
    }

    [Theory]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => s!.Length == 0);")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(\"x\"));")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s) && s.Length > 1);")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => { var t = s; return string.IsNullOrEmpty(t); });")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => { throw new InvalidOperationException(); });")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => s!.Equals(s));")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.Equals(s, null));")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => Texto.IsNullOrEmpty(s));")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(Texto.IsNullOrEmpty);")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => !Texto.IsNullOrEmpty(s));")]
    [InlineData("bool Teste(string? x) => q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(x)).Any(); var r = Teste(null);")]
    [InlineData("var r = q.Where(p => p.Nome).IsNullOrEmpty();")]
    [InlineData("var r = Outro.Satisfies(s => string.IsNullOrEmpty(s));")]
    [InlineData("var r = MemQuery.Falso.Satisfies(s => string.IsNullOrEmpty(s));")]
    [InlineData("Func<string?, bool> f = string.IsNullOrEmpty; var r = q.Where(p => p.Nome).Satisfies(f);")]
    [InlineData("Func<string?, bool> f = string.IsNullOrEmpty; var r = q.Where(p => p.Nome).Satisfies(new Func<string?, bool>(f));")]
    public async Task NotReported_ForOtherTests(string body)
        => Assert.Empty(await Mq0005Async(body).ConfigureAwait(true));

    [Theory]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s)).ToList();", "var r = q.Where(p => p.Nome).IsNullOrEmpty().ToList();")]
    [InlineData("var r = q.Where(p => p.Nome).Satisfies(s => !string.IsNullOrWhiteSpace(s));", "var r = q.Where(p => p.Nome).IsNotNullOrWhiteSpace();")]
    [InlineData("var r = q.Where(p => p.Nome).Not().Satisfies(string.IsNullOrWhiteSpace);", "var r = q.Where(p => p.Nome).Not().IsNullOrWhiteSpace();")]
    public async Task Fix_UsesTheOperator(string code, string expected)
        => Assert.Equal(expected, await AnalyzerHarness.FixAsync(code, "MQ0005").ConfigureAwait(true));

    [Fact]
    public void Descriptor_HasTitleDescriptionAndCategory()
    {
        var descriptor = Assert.Single(new NullTestInSatisfiesAnalyzer().SupportedDiagnostics);
        Assert.Equal("MQ0005", descriptor.Id);
        Assert.Equal("Teste de nulo dentro de Satisfies", descriptor.Title.ToString(CultureInfo.InvariantCulture));
        Assert.StartsWith("Satisfies só testa valores não nulos", descriptor.Description.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("MemQuery", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
        Assert.Equal(["MQ0005"], new NullTestInSatisfiesCodeFixProvider().FixableDiagnosticIds.ToArray());
        Assert.NotNull(new NullTestInSatisfiesCodeFixProvider().GetFixAllProvider());
    }

    [Fact]
    public async Task NotReported_InGeneratedCode()
        => Assert.DoesNotContain(
            (await AnalyzerHarness.AnalyzeCheckedAsync("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s));", generated: true).ConfigureAwait(true)),
            d => d.Id == "MQ0005");

    [Fact]
    public void Initialize_RejectsNullContext()
        => Assert.Throws<ArgumentNullException>(() => new NullTestInSatisfiesAnalyzer().Initialize(null!));

    [Fact]
    public async Task Fix_HonorsCancellation()
    {
        var (document, diagnostic) = await AnalyzerHarness.DiagnoseAsync("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s));", "MQ0005").ConfigureAwait(true);
        var action = Assert.Single(await AnalyzerHarness.ActionsAsync(document, diagnostic, new NullTestInSatisfiesCodeFixProvider()).ConfigureAwait(true));

        Assert.Equal("Usar IsNullOrEmpty()", action.Title);
        Assert.Equal("MQ0005-IsNullOrEmpty", action.EquivalenceKey);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => action.GetOperationsAsync(new CancellationToken(canceled: true))).ConfigureAwait(true);
    }

    [Fact]
    public async Task Fix_IgnoresDiagnosticsItCannotHandle()
    {
        var (document, diagnostic) = await AnalyzerHarness.DiagnoseAsync("var r = q.Where(p => p.Nome).Satisfies(s => string.IsNullOrEmpty(s));", "MQ0005").ConfigureAwait(true);
        var root = (await document.GetSyntaxRootAsync().ConfigureAwait(true))!;
        var semPropriedade = Diagnostic.Create(diagnostic.Descriptor, diagnostic.Location);
        var noArquivo = Diagnostic.Create(diagnostic.Descriptor, Location.Create(root.SyntaxTree, root.Span), diagnostic.Properties);

        Assert.Empty(await AnalyzerHarness.ActionsAsync(document, semPropriedade, new NullTestInSatisfiesCodeFixProvider()).ConfigureAwait(true));
        Assert.Empty(await AnalyzerHarness.ActionsAsync(document, noArquivo, new NullTestInSatisfiesCodeFixProvider()).ConfigureAwait(true));
    }
}
