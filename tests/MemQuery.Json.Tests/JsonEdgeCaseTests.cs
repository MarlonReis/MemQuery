using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MemQuery.Json.Internal;
using Xunit;

namespace MemQuery.Json.Tests;

/// <summary>
/// Fronteiras que os testes de mutação (Stryker) mostraram sem verificação: posições de erro com espaços à esquerda,
/// caminhos relativos vindos de exceções, memória limitada na leitura em streaming e o BOM só no começo do documento.
/// </summary>
public class JsonEdgeCaseTests
{
    private static JsonDeserializationException Fails(Func<object?> action) => Assert.Throws<JsonDeserializationException>(action);

    [Fact]
    public void Conversion_WithoutPosition_HasTheExactMessage()
    {
        var erro = Fails(() => JsonQuery.FromJson("[1]").As<int>(_ => throw new FormatException("x")).FromArray().ToList());

        Assert.Equal(
            "Não foi possível converter o valor em '$[0]' para Int32. Confira se o tipo das propriedades corresponde ao JSON; números entre aspas não são aceitos.",
            erro.Message);
    }

    [Fact]
    public void UnexpectedToken_ThatIsNotAValue_IsDescribedAsAnotherToken()
    {
        var erro = Fails(() => JsonQuery.FromJson("[]").As(TestJsonContext.Default.Int32).FromArray("$[0]").ToList());

        Assert.Equal("Esperado um array em '$[0]', mas o valor é outro token.", erro.Message);
        Assert.Equal("$[0]", erro.Path);
    }

    [Theory]
    [InlineData(JsonTokenType.StartObject, "um objeto")]
    [InlineData(JsonTokenType.StartArray, "um array")]
    [InlineData(JsonTokenType.String, "um texto")]
    [InlineData(JsonTokenType.Number, "um número")]
    [InlineData(JsonTokenType.True, "um booleano")]
    [InlineData(JsonTokenType.False, "um booleano")]
    [InlineData(JsonTokenType.Null, "null")]
    [InlineData(JsonTokenType.EndArray, "outro token")]
    [InlineData(JsonTokenType.PropertyName, "outro token")]
    public void Describe_NamesEachToken(JsonTokenType token, string expected) => Assert.Equal(expected, JsonErrors.Describe(token));

    [Fact]
    public void Truncated_SaysWhereTheDocumentEnded()
    {
        var erro = JsonErrors.Truncated("$.itens");

        Assert.Equal("O JSON terminou antes do esperado em '$.itens'. Confira se o documento foi gravado por completo.", erro.Message);
        Assert.Equal("$.itens", erro.Path);
        Assert.Null(erro.LineNumber);
    }

    [Theory]
    [InlineData("{bad", 0, 1)]
    [InlineData("   {bad", 3, 1)]
    [InlineData("\t \t{bad", 3, 1)]
    public void JsonLines_InvalidLine_ReportsThePositionCountingTheLeadingWhitespace(string linha, int leading, int afterBrace)
    {
        var erro = Fails(() => JsonQuery.FromJsonLines("1\n" + linha + "\n").As(TestJsonContext.Default.Int32).ToList());

        Assert.Equal(2, erro.LineNumber);
        Assert.Equal(leading + afterBrace, erro.BytePositionInLine);
        Assert.Contains($"(linha 2, posição {leading + afterBrace})", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"sensor\":\"a\",\"valor\":\"x\"}", 0)]
    [InlineData("    {\"sensor\":\"a\",\"valor\":\"x\"}", 4)]
    public void JsonLines_ConversionError_ReportsThePositionCountingTheLeadingWhitespace(string linha, int leading)
    {
        var sozinha = Fails(() => JsonQuery.FromJsonLines(linha.TrimStart()).As(TestJsonContext.Default.Medida).ToList());
        var erro = Fails(() => JsonQuery.FromJsonLines("{\"sensor\":\"a\",\"valor\":1}\n" + linha).As(TestJsonContext.Default.Medida).ToList());

        Assert.Equal(2, erro.LineNumber);
        Assert.Equal(sozinha.BytePositionInLine + leading, erro.BytePositionInLine);
    }

    [Fact]
    public void JsonLines_ParserError_IsAtTheRootOfTheLine()
    {
        var erro = Fails(() => JsonQuery.FromJsonLines("1\n").As<int>(_ => throw new OverflowException("x")).ToList());

        Assert.Equal("$", erro.Path);
        Assert.Equal(typeof(int), erro.TargetType);
        Assert.Contains("'$' (linha 1, posição", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonException_WithoutPath_KeepsThePathOfTheItem()
    {
        var erro = Fails(() => JsonQuery.FromJson("[1,2]").As<int>(b => b[0] == (byte)'2' ? throw new JsonException("x") : 1).FromArray().ToList());
        var linhas = Fails(() => JsonQuery.FromJsonLines("1\n").As<int>(_ => throw new JsonException("x")).ToList());

        Assert.Equal("$[1]", erro.Path);
        Assert.Equal("$", linhas.Path);
    }

    [Theory]
    [InlineData(null, "$[0]")]
    [InlineData("", "$[0]")]
    [InlineData("$", "$[0]")]
    [InlineData("$.valor", "$[0].valor")]
    [InlineData("$[2]", "$[0][2]")]
    [InlineData("x.valor", "$[0]")]
    public void Combine_AppendsOnlyARelativePathThatStartsAtTheRoot(string? relative, string expected)
        => Assert.Equal(expected, JsonPath.Combine("$[0]", relative));

    [Theory]
    [InlineData("$[x]", "[n] tem um índice inteiro não negativo")]
    [InlineData("$[1", "[n] tem um índice inteiro não negativo")]
    [InlineData("$['a", "['nome'] fecha com '] e o nome não tem apóstrofos")]
    [InlineData("$.", "depois de '.' vem o nome de uma propriedade")]
    [InlineData("$a", "cada passo começa com '.' ou '['")]
    [InlineData("a", "o caminho começa com '$'")]
    public void Parse_InvalidPath_ExplainsTheRule(string path, string rule)
    {
        var erro = Assert.Throws<ArgumentException>(() => JsonPath.Parse(path));

        Assert.Equal($"Caminho JSON inválido: '{path}'. Use $, .nome, ['nome'] e [n]; {rule}. (Parameter 'path')", erro.Message);
    }

    [Fact]
    public void Parse_OfTheRoot_ReusesTheRootPath()
    {
        Assert.Same(JsonPath.Root, JsonPath.Parse("$"));
        Assert.NotSame(JsonPath.Root, JsonPath.Parse("$.a"));
    }

    [Fact]
    public void Deserializable_JsonException_IsLocatedInTheDocument()
    {
        var erro = Fails(() => JsonQuery.FromJson("[\n  {}, \n  {}]").AsDeserializable<Falho>().FromArray().ToList());

        Assert.Equal(3, erro.LineNumber);
        Assert.Equal(2 + 5, erro.BytePositionInLine);
        Assert.Equal(typeof(Falho), erro.TargetType);
    }

    [Fact]
    public void Conversion_OnALaterLineOfTheItem_CountsLinesFromTheItemAndKeepsThePosition()
    {
        const string item = "{\"sensor\":\"a\",\n\"valor\":\"x\"}";
        var sozinho = Fails(() => JsonQuery.FromJson(item).As(TestJsonContext.Default.Medida).Deserialize());
        var erro = Fails(() => JsonQuery.FromJson("[\n\n   " + item + "]").As(TestJsonContext.Default.Medida).FromArray().ToList());

        Assert.Equal(2, sozinho.LineNumber);
        Assert.Equal(4, erro.LineNumber);
        Assert.Equal(sozinho.BytePositionInLine, erro.BytePositionInLine);
    }

    [Fact]
    public void InvalidJson_InsideAnItem_IsReportedAsInvalid_NotAsTruncated()
    {
        var erro = Fails(() => JsonQuery.FromJson("[{\"a\":1,}]").As(TestJsonContext.Default.Medida).FromArray().ToList());

        Assert.Equal(1, erro.LineNumber);
        Assert.StartsWith("JSON inválido perto de '$[0]'", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidJson_InsideASkippedValue_IsReportedAsInvalid()
    {
        var erro = Fails(() => JsonQuery.FromJson("{\"x\":[1,],\"itens\":[]}").As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());

        Assert.StartsWith("JSON inválido perto de '$'", erro.Message, StringComparison.Ordinal);
        Assert.NotNull(erro.LineNumber);
    }

    [Fact]
    public void Stream_WithAHugeMaxBytesPerItem_StartsWithASmallBuffer()
    {
        using var stream = new TrickleStream("[1,2,3]", 100);
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = long.MaxValue };

        Assert.Equal([1, 2, 3], JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Equal(16 * 1024, stream.LargestBuffer);
    }

    [Fact]
    public void Stream_WithManySmallItems_KeepsTheBufferSmall()
    {
        var json = "[" + string.Join(",", Enumerable.Range(0, 20_000)) + "]";
        using var stream = new TrickleStream(json, 1000);

        Assert.Equal(20_000, JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray().Count());
        Assert.True(json.Length > 4 * 16 * 1024);
        Assert.Equal(16 * 1024, stream.LargestBuffer);
    }

    [Fact]
    public void Stream_ValidatingTheRestOfALargeDocument_KeepsTheBufferSmall()
    {
        var json = "{\"itens\":[1],\"resto\":[" + string.Join(",", Enumerable.Range(0, 20_000)) + "]}";
        using var stream = new TrickleStream(json, 1000);

        Assert.Equal([1], JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());
        Assert.Equal(16 * 1024, stream.LargestBuffer);
    }

    [Fact]
    public void JsonLines_ABomOnALaterLine_IsInvalid()
    {
        var bytes = new byte[] { (byte)'1', (byte)'\n', 0xEF, 0xBB, 0xBF, (byte)'2', (byte)'\n' };
        using var stream = new TrickleStream(bytes, 1);

        var erro = Fails(() => JsonQuery.FromJsonLines(stream).As(TestJsonContext.Default.Int32).ToList());

        Assert.Equal(2, erro.LineNumber);
    }

    [Fact]
    public void FreshOptions_ReadByReflection_IgnoringCase()
    {
        var opcoes = new JsonSourceOptions();

        var loja = JsonQuery.FromJson("{\"NOME\":\"Centro\",\"cidade\":\"Recife\",\"Faturamento\":10}", opcoes).As<Loja>().Deserialize();

        Assert.Equal(new Loja("Centro", "Recife", 10m), loja);
        Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJson("{\"Nome\":\"a\",\"Cidade\":\"b\",\"Faturamento\":\"10\"}", opcoes).As<Loja>().Deserialize());
    }

    [Fact]
    public void Enumerables_WorkThroughTheNonGenericInterfaces()
    {
        var opcoes = JsonSourceOptions.Default;
        var input = new MemoryJsonInput(Encoding.UTF8.GetBytes("[1]"));
        IEnumerable valores = new JsonValueEnumerable<int>(input, JsonPath.Root, array: true, JsonReaders.FromTypeInfo(TestJsonContext.Default.Int32), absoluteLines: true, opcoes);
        IEnumerable linhas = new JsonLinesEnumerable<int>(new MemoryJsonInput(Encoding.UTF8.GetBytes("7\n")), JsonReaders.FromTypeInfo(TestJsonContext.Default.Int32), opcoes);

        Assert.Equal([1], Items(valores));
        Assert.Equal([7], Items(linhas));
    }

    private static List<object?> Items(IEnumerable source)
    {
        var itens = new List<object?>();
        var e = source.GetEnumerator();
        while (e.MoveNext())
        {
            itens.Add(e.Current);
        }

        Assert.Throws<NotSupportedException>(e.Reset);
        return itens;
    }
}

/// <summary>Tipo cuja leitura lança <see cref="JsonException"/> no segundo item, na posição 5 da primeira linha dele.</summary>
public sealed record Falho : IJsonDeserializable<Falho>
{
    [ThreadStatic]
    private static int _reads;

    public static Falho Deserialize(ref Utf8JsonReader reader)
    {
        if (++_reads % 2 == 0)
        {
            _reads = 0;
            throw new JsonException("x", "$", 0, 5);
        }

        reader.Skip();
        return new Falho();
    }
}
