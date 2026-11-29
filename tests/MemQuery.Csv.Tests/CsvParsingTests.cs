using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvParsingTests
{
    private static string?[][] Read(string csv, CsvOptions? options = null)
        => [.. CsvQuery.FromCsv(csv, options ?? CsvOptions.Default).AsRows().Select(r => r.Values.ToArray())];

    private static string?[][] ReadChunked(string csv, int chunk, CsvOptions? options = null)
    {
        using var reader = new TrickleReader(csv, chunk);
        return [.. CsvQuery.FromCsv(reader, options ?? CsvOptions.Default).AsRows().Select(r => r.Values.ToArray())];
    }

    public static TheoryData<int> Chunks => new() { 1, 2, 3, 5, 16 * 1024 };

    [Fact]
    public void SimpleFile_IsReadWithTheHeader()
    {
        var linhas = CsvQuery.FromCsv("loja,valor\nCentro,10\nNorte,20\n").AsRows().ToList();

        Assert.Equal(2, linhas.Count);
        Assert.Equal("Centro", linhas[0]["loja"]);
        Assert.Equal("20", linhas[1]["VALOR"]);
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void QuotedFields_KeepDelimitersQuotesAndNewlines(int chunk)
    {
        const string csv = "a,b,c\r\n\"x,y\",\"diz \"\"oi\"\"\",\"linha 1\r\nlinha 2\nlinha 3\"\r\n\"\",,\"\"\"\"\r\n";
        string?[][] esperado = [["x,y", "diz \"oi\"", "linha 1\r\nlinha 2\nlinha 3"], ["", null, "\""]];

        Assert.Equal(esperado, Read(csv));
        Assert.Equal(esperado, ReadChunked(csv, chunk));
    }

    [Theory]
    [InlineData("h\nA\nB\nC")]
    [InlineData("h\r\nA\r\nB\r\nC\r\n")]
    [InlineData("h\rA\rB\rC\r")]
    [InlineData("h\n\nA\n\r\nB\n\n\nC\n\n")]
    public void LineEndings_LfCrlfCrAndBlankLines(string csv)
    {
        string?[][] esperado = [["A"], ["B"], ["C"]];

        Assert.Equal(esperado, Read(csv));
        Assert.Equal(esperado, ReadChunked(csv, 1));
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void LineNumbers_CountNewlinesInsideQuotes(int chunk)
    {
        const string csv = "a,b\n1,\"x\r\ny\"\n2,\"p\rq\nr\"\n3,z\n";
        using var reader = new TrickleReader(csv, chunk);

        var linhas = CsvQuery.FromCsv(reader).AsRows().Select(r => (r.LineNumber, r.RecordNumber)).ToList();

        Assert.Equal([(2L, 1L), (4L, 2L), (7L, 3L)], linhas);
    }

    [Fact]
    public void Bom_IsIgnored_InTextReaderAndStream()
    {
        Assert.Equal([["1"]], Read("﻿a\n1\n"));
        using var utf8 = new MemoryStream(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("a\n1\n")).ToArray());
        using var utf16 = new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("a\nçã\n")).ToArray());

        Assert.Equal("1", CsvQuery.FromCsv(utf8).AsRows().Single()["a"]);
        Assert.Equal("çã", CsvQuery.FromCsv(utf16).AsRows().Single()["a"]);
        Assert.Equal([["1"]], ReadChunked("﻿a\n1\n", 1));
    }

    [Fact]
    public void EmptyFields_AreNullUnlessQuoted_OrEmptyAsNullIsOff()
    {
        Assert.Equal([[null, "", null]], Read("a,b,c\n,\"\",\n"));
        Assert.Equal([["", "", ""]], Read("a,b,c\n,\"\",\n", new CsvOptions { EmptyAsNull = false }));
    }

    [Fact]
    public void Trim_RemovesSpacesAroundFields_ButNotInsideQuotes()
    {
        var trim = new CsvOptions { Trim = true };

        Assert.Equal([["x", " y ", "z w"]], Read(" a , b ,c\n  x\t,  \" y \"  ,z w  \n", trim));
        Assert.Equal([[" x ", " y"]], Read("a,b\n x , y\n"));
    }

    [Fact]
    public void Comments_AreSkipped_OnlyAtTheStartOfALine()
    {
        var comentarios = new CsvOptions { CommentPrefix = '#' };

        Assert.Equal([["1", "#2"], ["3", "4"]], Read("# cabeçalho a seguir\na,b\n1,#2\n# meio\n3,4\n#fim", comentarios));
        Assert.Equal([["# não é comentário"]], Read("a\n# não é comentário\n"));
    }

    [Fact]
    public void CustomDelimiterAndQuote()
    {
        var opcoes = new CsvOptions { Delimiter = ';', Quote = '\'' };

        Assert.Equal([["1;2", "it's", "\"x\""]], Read("a;b;c\n'1;2';'it''s';\"x\"\n", opcoes));
    }

    [Fact]
    public void TrailingDelimiter_MakesAnEmptyLastField()
        => Assert.Equal([["1", null]], Read("a,b\n1,"));

    [Fact]
    public void WithoutHeader_ColumnsAreNamedByIndex_AndTheFirstRecordSetsTheWidth()
    {
        var semCabecalho = new CsvOptions { HasHeader = false };
        var linhas = CsvQuery.FromCsv("x,1\ny,2\n", semCabecalho).AsRows().ToList();

        Assert.Equal(["0", "1"], linhas[0].Keys);
        Assert.Equal("y", linhas[1]["0"]);
        Assert.Equal(1, linhas[0].RecordNumber);
        Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("x,1\ny\n", semCabecalho).AsRows().ToList());
    }

    [Fact]
    public void EmptyText_OrOnlyHeader_HasNoRows()
    {
        Assert.Empty(Read(""));
        Assert.Empty(Read("\n\n"));
        Assert.Empty(Read("a,b\n"));
        Assert.Empty(Read("", new CsvOptions { HasHeader = false }));
    }

    [Fact]
    public void HeaderNames_CanBeEmpty()
    {
        var linha = CsvQuery.FromCsv("a,,c\n1,2,3\n").AsRows().Single();

        Assert.Equal("2", linha[1]);
        Assert.Equal(["a", "", "c"], linha.Keys);
    }

    [Fact]
    public void TextSource_CanBeEnumeratedManyTimesAndInParallel()
    {
        var csv = "a,b\n" + string.Concat(Enumerable.Range(0, 500).Select(i => $"{i},\"x\ny\"\n"));
        var consulta = CsvQuery.FromCsv(csv).AsRows();

        var somas = Enumerable.Range(0, 16).AsParallel().Select(_ => consulta.Sum(r => r.Get<int>("a"))).ToList();

        Assert.All(somas, s => Assert.Equal(124_750, s));
    }

    [Fact]
    public void ReaderAndStream_AreReadOnce_AndNotDisposed()
    {
        using var leitor = new TrickleReader("a\n1\n", 100);
        using var stream = new TrackedStream(Encoding.UTF8.GetBytes("a\n1\n"));
        var porLeitor = CsvQuery.FromCsv(leitor).AsRows();
        var porStream = CsvQuery.FromCsv(stream).AsRows();

        Assert.Equal(0, leitor.Reads);
        Assert.Single(porLeitor.ToList());
        Assert.Single(porStream.ToList());
        Assert.Contains("ToList", Assert.Throws<InvalidOperationException>(() => porLeitor.ToList()).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => porStream.ToList());
        Assert.False(leitor.Disposed);
        Assert.False(stream.Disposed);
    }

    [Fact]
    public void Enumerator_DoesNotSupportReset()
    {
        using var enumerator = CsvQuery.FromCsv("a\n1\n").AsRows().AsEnumerable().GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Throws<NotSupportedException>(enumerator.Reset);
        Assert.False(enumerator.MoveNext());
        Assert.False(enumerator.MoveNext());
    }

    [Fact]
    public void Query_ComposesWithTheCore()
    {
        var centro = CsvQuery.FromCsv("loja,valor\nCentro,10\nNorte,20\nCentro,5\n").AsRows()
            .Where(r => r["loja"]).EqualTo("Centro")
            .Sum(r => r.Get<int>("valor"));

        Assert.Equal(15, centro);
    }
}
