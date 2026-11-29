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
}
