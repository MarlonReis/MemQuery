using System;
using System.Linq;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvErrorTests
{
    private static CsvFormatException Fails(string csv, CsvOptions? options = null)
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv(csv, options ?? CsvOptions.Default).AsRows().ToList());
        Assert.Equal("22P04", erro.SqlState);
        return erro;
    }

    [Fact]
    public void WrongColumnCount_ReportsLineRecordAndColumn_WithoutTheValue()
    {
        var erro = Fails("loja,valor\nCentro,10\nsegredo,1,extra\n");

        Assert.Equal(3, erro.LineNumber);
        Assert.Equal(2, erro.RecordNumber);
        Assert.Contains("3 colunas", erro.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("segredo", erro.Message, StringComparison.Ordinal);
        Assert.Null(erro.Field);
    }

    [Fact]
    public void StrayQuote_IsARowError_WithTheColumnName()
    {
        var erro = Fails("loja,valor\nCentro,1\"0\n");

        Assert.Equal("valor", erro.ColumnName);
        Assert.Equal(1, erro.ColumnIndex);
        Assert.Equal(2, erro.LineNumber);
        Assert.Null(erro.Field);
    }

    [Fact]
    public void CharacterAfterClosingQuote_IsARowError()
    {
        var erro = Fails("a,b\n\"x\"y,2\n");

        Assert.Equal(0, erro.ColumnIndex);
        Assert.Contains("aspas de fechamento", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SpaceBeforeQuote_WithoutTrim_IsAStrayQuote()
        => Fails("a,b\n1, \"x\"\n");

    [Fact]
    public void IncludeFieldInErrors_PutsTheValueInTheMessageAndInField()
    {
        var erro = Fails("a,b\n1,ab\"c\n", new CsvOptions { IncludeFieldInErrors = true });

        Assert.Equal("ab", erro.Field);
        Assert.Contains("'ab'", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Skip_JumpsInvalidRows_AndFillsTheReport()
    {
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };
        const string csv = "a,b\n1,2\n3\n4,\"x\"y\n5,6\"7\n8,\"multi\nlinha\"\n9,10,11\n12,13\n";

        var lidas = CsvQuery.FromCsv(csv, opcoes).AsRows().Select(r => r["a"]).ToList();

        Assert.Equal(["1", "8", "12"], lidas);
        Assert.Equal(4, relatorio.SkippedRows);
        Assert.Equal([3L, 4L, 5L, 8L], relatorio.Errors.Select(e => e.LineNumber!.Value));
        Assert.All(relatorio.Errors, e => Assert.Equal("22P04", e.SqlState));
    }

    [Fact]
    public void Skip_WithoutReport_StillSkips()
        => Assert.Single(CsvQuery.FromCsv("a,b\n1\n2,3\n", new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip }).AsRows());

    [Theory]
    [InlineData("a,b\n1,\"aberto\n")]
    [InlineData("a,b\n1,\"aberto\"\"")]
    [InlineData("a\n\"")]
    public void UnterminatedQuote_IsFatal_EvenWithSkip(string csv)
    {
        var erro = Fails(csv, new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip });

        Assert.Contains("aspas", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DuplicateHeader_IsFatal_EvenWithSkip()
    {
        var erro = Fails("loja,valor,LOJA\n1,2,3\n", new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip });

        Assert.Equal("LOJA", erro.ColumnName);
        Assert.Equal(1, erro.LineNumber);
        Assert.Equal(0, erro.RecordNumber);
    }

    [Fact]
    public void Limits_AreFatal_EvenWithSkip()
    {
        Assert.Contains("MaxFieldLength", Fails("a\n12345\n", new CsvOptions { MaxFieldLength = 4, OnInvalidRow = CsvInvalidRowHandling.Skip }).Message, StringComparison.Ordinal);
        Assert.Contains("MaxFieldLength", Fails("a\n\"12\"\"45\"\n", new CsvOptions { MaxFieldLength = 4 }).Message, StringComparison.Ordinal);
        Assert.Contains("MaxRecordLength", Fails("a,b\n123,456\n", new CsvOptions { MaxRecordLength = 5 }).Message, StringComparison.Ordinal);
        Assert.Contains("MaxColumns", Fails("a,b,c\n1,2,3\n", new CsvOptions { MaxColumns = 2, OnInvalidRow = CsvInvalidRowHandling.Skip }).Message, StringComparison.Ordinal);
        Assert.Contains("MaxRecords", Fails("a\n1\n2\n3\n", new CsvOptions { MaxRecords = 2, OnInvalidRow = CsvInvalidRowHandling.Skip }).Message, StringComparison.Ordinal);
        Assert.Equal(2, CsvQuery.FromCsv("a\n1\n2\n", new CsvOptions { MaxRecords = 2 }).AsRows().Count());
    }

    [Fact]
    public void HugeUnterminatedField_StopsAtTheLimit()
    {
        using var leitor = new TrickleReader("a\n\"" + new string('x', 1_000_000), 1024);
        var opcoes = new CsvOptions { MaxFieldLength = 10_000 };

        Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv(leitor, opcoes).AsRows().ToList());
        Assert.True(leitor.Reads < 20);
    }

    [Fact]
    public void ErrorMessages_UseOneBasedColumnsWithoutHeader()
    {
        var erro = Fails("x,1\"\n", new CsvOptions { HasHeader = false });

        Assert.Contains("coluna 2", erro.Message, StringComparison.Ordinal);
        Assert.Null(erro.ColumnName);
    }
}
