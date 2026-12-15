using System;
using System.Linq;
using System.Text;
using Xunit;

namespace MemQuery.Csv.Tests;

// Últimos sobreviventes do Stryker no CSV (ADR 0026).
public class CsvMutationTests
{
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void NewLine_AcceptsTheThreeBreaks(string quebra)
        => Assert.Equal(quebra, new CsvOptions { NewLine = quebra }.NewLine);

    [Fact]
    public void NewLine_RejectsOtherText()
    {
        var erro = Assert.Throws<ArgumentException>(() => new CsvOptions { NewLine = ";" });
        Assert.StartsWith("NewLine precisa ser \"\\r\\n\", \"\\n\" ou \"\\r\".", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Writing_UsesToStringForOtherTypes()
    {
        var mapa = CsvMap.For<int>(m => m.Column("texto", _ => new StringBuilder("abc")));
        Assert.Equal("texto\r\nabc\r\n", new[] { 1 }.ToCsv(mapa));
    }

    [Fact]
    public void QuotedFieldStartingWithLineFeed_CountsTheLine()
    {
        var linhas = CsvQuery.FromCsv("h\n\"\nx\"\nb\n").AsRows().Select(r => r.LineNumber).ToArray();
        Assert.Equal([2L, 4L], linhas.Select(l => (long)l).ToArray());
    }

    [Fact]
    public void EmptyText_WithHeader_HasNoRecords()
        => Assert.Empty(CsvQuery.FromCsv("").As<TresComPadrao>().ToList());

    [Theory]
    [InlineData("\nx")]
    [InlineData("\rx")]
    public void Writing_QuotesAFieldThatStartsWithABreak(string texto)
    {
        var mapa = CsvMap.For<int>(m => m.Column("t", _ => texto));
        Assert.Equal("t\r\n\"" + texto + "\"\r\n", new[] { 1 }.ToCsv(mapa, new CsvOptions { EscapeFormulas = false }));
    }

    private static readonly CsvOptions SemCabecalho = new() { HasHeader = false };

    [Fact]
    public void ClosingQuote_EndsTheRecord_AtLfCrOrEndOfText()
        => Assert.Equal(new string?[] { "a", "b", "c" }, CsvQuery.FromCsv("\"a\"\n\"b\"\r\"c\"", SemCabecalho).AsRows().Select(r => r[0]).ToArray());

    [Fact]
    public void Trim_SkipsTabsAfterTheClosingQuote()
    {
        var linha = CsvQuery.FromCsv("\"a\"\t,b\n", new CsvOptions { HasHeader = false, Trim = true }).AsRows().Single();
        Assert.Equal("a", linha[0]);
        Assert.Equal("b", linha[1]);
    }

    [Fact]
    public void Skip_DiscardsTheBadLine_UpToCrOrEndOfText()
    {
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };

        var lidas = CsvQuery.FromCsv("a,b\n\"x\"y,2\r1,2\n\"x\"y", opcoes).AsRows().Select(r => r["a"]).ToArray();

        Assert.Equal(new string?[] { "1" }, lidas);
        Assert.Equal([2L, 4L], relatorio.Errors.Select(e => e.LineNumber!.Value));
    }

    [Fact]
    public void Error_InAColumnWithoutName_UsesItsNumber()
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("a,\n1,2\"3\n").AsRows().ToList());
        Assert.Contains("coluna 2)", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IncludeFieldInErrors_WithoutAField_AddsNoValue()
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("a,b\n1,2,3\n", new CsvOptions { IncludeFieldInErrors = true }).AsRows().ToList());
        Assert.EndsWith(").", erro.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Valor:", erro.Message, StringComparison.Ordinal);
    }
}
