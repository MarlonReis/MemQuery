using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace MemQuery.Json.Tests;

public class JsonQueryTests
{
    private const string Lojas = """
        {
          "dados": {
            "total": 3,
            "extra": { "a": [1, 2, {"b": "]"}], "c": "itens" },
            "itens": [
              { "nome": "Centro", "cidade": "Recife", "faturamento": 1500.50 },
              { "nome": "Norte", "cidade": "Natal", "faturamento": 800 },
              { "nome": "Praia", "cidade": "Recife", "faturamento": 2300 }
            ],
            "depois": [true, false]
          }
        }
        """;

    private static readonly Loja[] Esperadas =
    [
        new("Centro", "Recife", 1500.50m),
        new("Norte", "Natal", 800m),
        new("Praia", "Recife", 2300m),
    ];

    public static TheoryData<int> Chunks => new() { 1, 2, 3, 7, 64, 100_000 };

    [Fact]
    public void FromArray_WithPath_ReadsEveryItemInOrder()
        => Assert.Equal(Esperadas, JsonQuery.FromJson(Lojas).As(TestJsonContext.Default.Loja).FromArray("$.dados.itens").ToList());

    [Theory]
    [InlineData("$.dados.itens")]
    [InlineData("$['dados']['itens']")]
    [InlineData("$.dados['itens']")]
    public void FromArray_AcceptsDotAndBracketNotation(string path)
        => Assert.Equal(3, JsonQuery.FromJson(Lojas).As(TestJsonContext.Default.Loja).FromArray(path).Count());

    [Fact]
    public void FromArray_WithIndexSegments_NavigatesIntoArrays()
    {
        const string json = """{"grupos":[{"itens":[1]},{"itens":[2,3]}],"fim":null}""";

        Assert.Equal([2, 3], JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray("$.grupos[1].itens").ToList());
        Assert.Equal([1], JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray("$.grupos[0]['itens']").ToList());
    }

    [Fact]
    public void FromArray_WithoutPath_ReadsTheRootArray_AndDollarIsTheRoot()
    {
        Assert.Equal([1, 2, 3], JsonQuery.FromJson("[1, 2, 3]").As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Equal([1, 2, 3], JsonQuery.FromJson("[1, 2, 3]").As(TestJsonContext.Default.Int32).FromArray("$").ToList());
        Assert.Empty(JsonQuery.FromJson("[]").As(TestJsonContext.Default.Int32).FromArray());
    }

    [Fact]
    public void FromItem_AndDeserialize_ReadTheRootValue()
    {
        const string json = """{ "nome": "Sul", "cidade": "Recife", "faturamento": 10 }""";
        var documento = JsonQuery.FromJson(json).As(TestJsonContext.Default.Loja);

        Assert.Equal(new Loja("Sul", "Recife", 10m), documento.Deserialize());
        Assert.Equal([new Loja("Sul", "Recife", 10m)], documento.FromItem().ToList());
        Assert.Equal(42, JsonQuery.FromJson(" 42 ").As(TestJsonContext.Default.Int32).Deserialize());
    }

    [Fact]
    public void Bytes_WithBom_AreAccepted()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("[1,2]")).ToArray();

        Assert.Equal([1, 2], JsonQuery.FromJson(bytes.AsMemory()).As(TestJsonContext.Default.Int32).FromArray().ToList());
        using var stream = new TrickleStream(bytes, 1);
        Assert.Equal([1, 2], JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray().ToList());
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void Stream_ReadInSmallChunks_GivesTheSameResult(int chunk)
    {
        using var stream = new TrickleStream(Lojas, chunk);

        Assert.Equal(Esperadas, JsonQuery.FromJson(stream).As(TestJsonContext.Default.Loja).FromArray("$.dados.itens").ToList());
    }

    [Fact]
    public void Stream_WithItemsLargerThanTheInitialBuffer_GrowsTheBuffer()
    {
        var grande = new string('x', 100_000);
        var json = $$"""[{"nome":"{{grande}}","cidade":"A","faturamento":1},{"nome":"b","cidade":"B","faturamento":2}]""";
        using var stream = new TrickleStream(json, 4096);

        var lojas = JsonQuery.FromJson(stream).As(TestJsonContext.Default.Loja).FromArray().ToList();

        Assert.Equal(grande, lojas[0].Nome);
        Assert.Equal("b", lojas[1].Nome);
    }

    [Fact]
    public void Stream_IsNotDisposed_AndIsReadLazily()
    {
        using var stream = new TrickleStream("[1]", 1);
        var consulta = JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray();

        Assert.Equal(0, stream.Reads);
        Assert.Equal([1], consulta.ToList());
        Assert.False(stream.Disposed);
    }

    [Fact]
    public void Stream_EnumeratedTwice_ThrowsAndSuggestsToList()
    {
        using var stream = new TrickleStream("[1]", 10);
        var consulta = JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray();
        _ = consulta.ToList();

        var erro = Assert.Throws<InvalidOperationException>(() => consulta.ToList());
        Assert.Contains("ToList", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TextSource_CanBeEnumeratedManyTimesAndInParallel()
    {
        var consulta = JsonQuery.FromJson(Lojas).As(TestJsonContext.Default.Loja).FromArray("$.dados.itens");

        var resultados = Enumerable.Range(0, 16).AsParallel().Select(_ => consulta.ToList()).ToList();

        Assert.All(resultados, r => Assert.Equal(Esperadas, r));
    }

    [Fact]
    public async Task StreamSources_AreIndependent_AcrossThreads()
    {
        var tarefas = Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            using var stream = new TrickleStream(Lojas, 1 + i);
            return JsonQuery.FromJson(stream).As(TestJsonContext.Default.Loja).FromArray("$.dados.itens").ToList();
        }));

        foreach (var resultado in await Task.WhenAll(tarefas))
        {
            Assert.Equal(Esperadas, resultado);
        }
    }

    [Fact]
    public void Query_ComposesWithTheCore()
    {
        var recife = JsonQuery.FromJson(Lojas).As(TestJsonContext.Default.Loja).FromArray("$.dados.itens")
            .Where(l => l.Cidade).EqualTo("Recife")
            .OrderByDescending(l => l.Faturamento)
            .Select(l => l.Nome)
            .ToList();

        Assert.Equal(["Praia", "Centro"], recife);
    }

    [Fact]
    public void Parser_ReceivesTheExactBytesOfEachItem()
    {
        var textos = JsonQuery.FromJson("""[ {"a" : 1} , "x", 3 , [ ] ]""")
            .As(bytes => Encoding.UTF8.GetString(bytes))
            .FromArray()
            .ToList();

        Assert.Equal(["""{"a" : 1}""", "\"x\"", "3", "[ ]"], textos);
    }

    [Fact]
    public void AsDeserializable_UsesTheStaticAbstractMember()
    {
        Ponto.Reads = 0;

        var pontos = JsonQuery.FromJson("[[1, 2], [3.5, -4]]").AsDeserializable<Ponto>().FromArray().ToList();

        Assert.Equal([new Ponto(1, 2), new Ponto(3.5, -4)], pontos);
        Assert.Equal(2, Ponto.Reads);
    }

    [Fact]
    public void AsReflection_DetectsIJsonDeserializable_BeforeJsonSerializer()
    {
        Ponto.Reads = 0;

        var pontos = JsonQuery.FromJson("[[1, 2]]").As<Ponto>().FromArray().ToList();

        Assert.Equal([new Ponto(1, 2)], pontos);
        Assert.Equal(1, Ponto.Reads);
    }

    [Fact]
    public void AsReflection_FallsBackToJsonSerializer_IgnoringCase()
        => Assert.Equal(Esperadas, JsonQuery.FromJson(Lojas).As<Loja>().FromArray("$.dados.itens").ToList());

    [Fact]
    public void AsReflection_UsesTheGivenSerializerOptions()
    {
        var sensivel = new JsonSourceOptions { SerializerOptions = new System.Text.Json.JsonSerializerOptions() };

        var lido = JsonQuery.FromJson("""{"sensor":"t1","valor":3}""", sensivel).As<Medida>().Deserialize();

        Assert.Null(lido.Sensor);   // sem PropertyNameCaseInsensitive, "sensor" não casa com Sensor
        Assert.Equal(0, lido.Valor);
    }

    [Fact]
    public void Arguments_AreValidated()
    {
        var fonte = JsonQuery.FromJson("[]");

        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJson((string)null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJson((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJson("[]", null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJson(ReadOnlyMemory<byte>.Empty, null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJson(Stream.Null, null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJsonLines((string)null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJsonLines((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJsonLines("", null!));
        Assert.Throws<ArgumentNullException>(() => JsonQuery.FromJsonLines(Stream.Null, null!));
        Assert.Throws<ArgumentNullException>(() => fonte.As((System.Text.Json.Serialization.Metadata.JsonTypeInfo<int>)null!));
        Assert.Throws<ArgumentNullException>(() => fonte.As((JsonItemParser<int>)null!));
        Assert.Throws<ArgumentNullException>(() => fonte.As(TestJsonContext.Default.Int32).FromArray(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dados")]
    [InlineData("$.")]
    [InlineData("$..itens")]
    [InlineData("$[x]")]
    [InlineData("$[-1]")]
    [InlineData("$[1")]
    [InlineData("$['a")]
    [InlineData("$['a'b']")]
    [InlineData("$*")]
    public void FromArray_WithInvalidPath_ThrowsArgumentException_Eagerly(string path)
    {
        var documento = JsonQuery.FromJson("[]").As(TestJsonContext.Default.Int32);

        var erro = Assert.Throws<ArgumentException>(() => documento.FromArray(path));
        Assert.Equal("path", erro.ParamName);
    }

    [Fact]
    public void Options_RejectNonPositiveLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxDepth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxBytesPerItem = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxItems = 0 });
        Assert.Equal(64, JsonSourceOptions.Default.MaxDepth);
        Assert.Equal(50L * 1024 * 1024, JsonSourceOptions.Default.MaxBytesPerItem);
        Assert.Null(JsonSourceOptions.Default.MaxItems);
        Assert.Null(JsonSourceOptions.Default.SerializerOptions);
    }

    [Fact]
    public void Enumerator_DoesNotSupportReset()
    {
        using var enumerator = JsonQuery.FromJson("[1]").As(TestJsonContext.Default.Int32).FromArray().AsEnumerable().GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Throws<NotSupportedException>(enumerator.Reset);
        Assert.False(enumerator.MoveNext());
        Assert.False(enumerator.MoveNext());
    }

    [Fact]
    public void Nulls_InTheArray_AreKept()
    {
        var textos = JsonQuery.FromJson("""["a", null]""").As(TestJsonContext.Default.String).FromArray().ToList();

        Assert.Equal(new string?[] { "a", null }, textos);
    }

}
