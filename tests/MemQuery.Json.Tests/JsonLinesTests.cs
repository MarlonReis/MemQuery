using System;
using System.Linq;
using System.Text;
using Xunit;

namespace MemQuery.Json.Tests;

public class JsonLinesTests
{
    private const string Medidas = "{\"sensor\":\"a\",\"valor\":1}\n{\"sensor\":\"b\",\"valor\":2}\n{\"sensor\":\"c\",\"valor\":3}\n";

    private static readonly Medida[] Esperadas = [new("a", 1), new("b", 2), new("c", 3)];

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(4096)]
    public void Stream_ReadsOneItemPerLine(int chunk)
    {
        using var stream = new TrickleStream(Medidas, chunk);
        Assert.Equal(Esperadas, JsonQuery.FromJsonLines(stream).As(TestJsonContext.Default.Medida).ToList());
    }

    [Fact]
    public void Text_WithCrlfBlankLinesBomAndNoFinalNewline_IsAccepted()
    {
        var texto = "﻿{\"sensor\":\"a\",\"valor\":1}\r\n\r\n  \t\n {\"sensor\":\"b\",\"valor\":2} \r\n{\"sensor\":\"c\",\"valor\":3}";

        Assert.Equal(Esperadas, JsonQuery.FromJsonLines(texto).As(TestJsonContext.Default.Medida).ToList());
        using var stream = new TrickleStream(texto, 2);
        Assert.Equal(Esperadas, JsonQuery.FromJsonLines(stream).As(TestJsonContext.Default.Medida).ToList());
    }

    [Fact]
    public void Empty_HasNoItems()
    {
        Assert.Empty(JsonQuery.FromJsonLines("").As(TestJsonContext.Default.Medida));
        Assert.Empty(JsonQuery.FromJsonLines("\n\n").As(TestJsonContext.Default.Medida));
    }

    [Fact]
    public void AllReadingPaths_Work()
    {
        Ponto.Reads = 0;

        Assert.Equal(Esperadas, JsonQuery.FromJsonLines(Medidas).As<Medida>().ToList());
        Assert.Equal([new Ponto(1, 2)], JsonQuery.FromJsonLines("[1,2]\n").AsDeserializable<Ponto>().ToList());
        Assert.Equal([new Ponto(1, 2)], JsonQuery.FromJsonLines("[1,2]\n").As<Ponto>().ToList());
        Assert.Equal(2, Ponto.Reads);
        Assert.Equal(["[1, 2]", "3"], JsonQuery.FromJsonLines("  [1, 2]\n3").As(b => Encoding.UTF8.GetString(b)).ToList());
    }

    [Fact]
    public void ConversionError_ReportsTheLine_ButNotTheValue()
    {
        var texto = "{\"sensor\":\"a\",\"valor\":1}\n\n{\"sensor\":\"b\",\"valor\":\"segredo\"}\n";

        var erro = Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines(texto).As(TestJsonContext.Default.Medida).ToList());

        Assert.Equal(3, erro.LineNumber);
        Assert.Equal("$.valor", erro.Path);
        Assert.DoesNotContain("segredo", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"sensor\":\"a\",\"valor\":1} {\"sensor\":\"b\",\"valor\":2}")]
    [InlineData("{\"sensor\":\"a\",")]
    [InlineData("{\"sensor\":\"a\",\"valor\":1,}")]
    [InlineData("// comentário")]
    public void InvalidLines_AreRejected_WithTheLineNumber(string linha)
    {
        var texto = "{\"sensor\":\"a\",\"valor\":1}\n" + linha + "\n";

        var erro = Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines(texto).As(TestJsonContext.Default.Medida).ToList());

        Assert.Equal(2, erro.LineNumber);
    }

    [Fact]
    public void Limits_Apply()
    {
        var poucas = new JsonSourceOptions { MaxItems = 2 };
        var rasas = new JsonSourceOptions { MaxDepth = 1 };
        var pequenas = new JsonSourceOptions { MaxBytesPerItem = 20 };

        Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines(Medidas, poucas).As(TestJsonContext.Default.Medida).ToList());
        Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines("[[1]]\n", rasas).As(b => b.Length).ToList());
        using var stream = new TrickleStream(Medidas, 4);
        Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines(stream, pequenas).As(TestJsonContext.Default.Medida).ToList());
    }

    [Fact]
    public void ParserErrors_AreWrapped()
    {
        var erro = Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines("1\n2\n").As<int>(_ => throw new InvalidOperationException("x")).ToList());

        Assert.Equal(1, erro.LineNumber);
    }

    [Fact]
    public void Stream_EnumeratedTwice_Throws()
    {
        using var stream = new TrickleStream(Medidas, 100);
        var consulta = JsonQuery.FromJsonLines(stream).As(TestJsonContext.Default.Medida);
        _ = consulta.ToList();

        Assert.Throws<InvalidOperationException>(() => consulta.ToList());
    }

    [Fact]
    public void Enumerator_DoesNotSupportReset()
    {
        using var enumerator = JsonQuery.FromJsonLines("1").As(TestJsonContext.Default.Int32).AsEnumerable().GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Throws<NotSupportedException>(enumerator.Reset);
        Assert.False(enumerator.MoveNext());
    }
}
