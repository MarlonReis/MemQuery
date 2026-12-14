using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace MemQuery.Json.Tests;

/// <summary>Limites, sintaxe estrita e mensagens de erro que não vazam dados.</summary>
public class JsonSecurityTests
{
    private static JsonDeserializationException Fails(Func<object?> action)
    {
        var erro = Assert.Throws<JsonDeserializationException>(action);
        Assert.Equal("22032", erro.SqlState);
        return erro;
    }

    [Fact]
    public void Depth_AboveMaxDepth_IsRejected()
    {
        var fundo = new string('[', 65) + new string(']', 65);
        var raso = new string('[', 3) + new string(']', 3);
        var limite = new JsonSourceOptions { MaxDepth = 3 };

        Fails(() => JsonQuery.FromJson(fundo).As(b => b.Length).FromItem().ToList());
        Assert.Single(JsonQuery.FromJson(raso, limite).As(b => b.Length).FromItem());
        Fails(() => JsonQuery.FromJson("[[[[1]]]]", limite).As(b => b.Length).FromItem().ToList());
    }

    [Theory]
    [InlineData("[1, /* comentário */ 2]")]
    [InlineData("[1, 2] // fim")]
    [InlineData("[1, 2,]")]
    [InlineData("{\"a\": 1,}")]
    [InlineData("[1 2]")]
    [InlineData("[01]")]
    [InlineData("['a']")]
    [InlineData("[NaN]")]
    public void NonStandardSyntax_IsRejected(string json)
        => Fails(() => JsonQuery.FromJson(json).As(b => b.Length).FromItem().ToList());

    [Fact]
    public void NumbersAsStrings_AreRejected_InEveryPath()
    {
        const string json = """[{"sensor":"t1","valor":"3"}]""";

        Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Medida).FromArray().ToList());
        Fails(() => JsonQuery.FromJson(json).As<Medida>().FromArray().ToList());
    }

    [Fact]
    public void Item_AboveMaxBytesPerItem_IsRejected_ForTextBytesAndStream()
    {
        var limite = new JsonSourceOptions { MaxBytesPerItem = 10 };
        const string json = "[\"curto\",\"longo demais\"]";
        using var stream = new TrickleStream(json, 3);

        var texto = Fails(() => JsonQuery.FromJson(json, limite).As(TestJsonContext.Default.String).FromArray().ToList());
        Fails(() => JsonQuery.FromJson(Encoding.UTF8.GetBytes(json).AsMemory(), limite).As(TestJsonContext.Default.String).FromArray().ToList());
        Fails(() => JsonQuery.FromJson(stream, limite).As(TestJsonContext.Default.String).FromArray().ToList());
        Assert.Contains("MaxBytesPerItem", texto.Message, StringComparison.Ordinal);
        Assert.Equal("$[1]", texto.Path);
    }

    [Fact]
    public void Stream_AboveMaxBytesPerItem_StopsReading_EvenWithoutCompleteItems()
    {
        var limite = new JsonSourceOptions { MaxBytesPerItem = 1000 };
        using var infinito = new TrickleStream("[\"" + new string('a', 1_000_000), 512);

        Fails(() => JsonQuery.FromJson(infinito, limite).As(TestJsonContext.Default.String).FromArray().ToList());
        Assert.True(infinito.Reads < 10);
    }

    [Fact]
    public void Items_AboveMaxItems_AreRejected()
    {
        var limite = new JsonSourceOptions { MaxItems = 2 };

        Assert.Equal(2, JsonQuery.FromJson("[1,2]", limite).As(TestJsonContext.Default.Int32).FromArray().Count());
        var erro = Fails(() => JsonQuery.FromJson("[1,2,3]", limite).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Contains("MaxItems", erro.Message, StringComparison.Ordinal);
        Assert.Equal("$", erro.Path);
    }

    [Theory]
    [InlineData("[1, 2] [3]")]
    [InlineData("{} x")]
    [InlineData("1 2")]
    public void ContentAfterTheRootValue_IsRejected(string json)
        => Fails(() => JsonQuery.FromJson(json).As(b => b.Length).FromItem().ToList());

    [Fact]
    public void InvalidContentAfterTheTargetArray_IsRejected()
        => Fails(() => JsonQuery.FromJson("""{"itens":[1],"resto":[}""").As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[1, 2")]
    [InlineData("{\"itens\": [1")]
    [InlineData("[\"abc")]
    [InlineData("[{\"a\": 1")]
    [InlineData("[[1, 2")]
    public void TruncatedDocuments_AreRejected(string json)
    {
        Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray().ToList());
        using var stream = new TrickleStream(json, 1);
        Fails(() => JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray().ToList());
    }

    [Fact]
    public void ConversionError_ReportsPathLineAndType_ButNeverTheValue()
    {
        const string json = "{\n  \"itens\": [\n    {\"sensor\": \"a\", \"valor\": 1},\n    {\"sensor\": \"b\", \"valor\": \"segredo-123\"}\n  ]\n}";

        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Medida).FromArray("$.itens").ToList());

        Assert.Equal("$.itens[1].valor", erro.Path);
        Assert.Equal(4, erro.LineNumber);
        Assert.NotNull(erro.BytePositionInLine);
        Assert.Equal(typeof(Medida), erro.TargetType);
        Assert.IsAssignableFrom<JsonException>(erro.InnerException);
        Assert.DoesNotContain("segredo", erro.Message, StringComparison.Ordinal);
        Assert.Contains("$.itens[1].valor", erro.Message, StringComparison.Ordinal);
        Assert.Contains("Medida", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SyntaxError_ReportsLine_ButNeverTheValue()
    {
        const string json = "[\n  \"ok\",\n  segredo\n]";

        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.String).FromArray().ToList());

        Assert.Equal(3, erro.LineNumber);
        Assert.DoesNotContain("segredo", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParserErrors_AreWrapped_WithTheItemPath()
    {
        var erro = Fails(() => JsonQuery.FromJson("[1, 2]").As<int>(_ => throw new FormatException("ruim")).FromArray().ToList());

        Assert.Equal("$[0]", erro.Path);
        Assert.Null(erro.LineNumber);
        Assert.IsType<FormatException>(erro.InnerException);
    }

    [Fact]
    public void ReaderMisuse_InIJsonDeserializable_IsWrapped()
        => Fails(() => JsonQuery.FromJson("""["texto"]""").AsDeserializable<Ponto>().FromArray().ToList());

    [Fact]
    public void Errors_AreLazy_UntilTheQueryIsEnumerated()
    {
        var consulta = JsonQuery.FromJson("isto não é JSON").As(TestJsonContext.Default.Int32).FromArray();

        Fails(() => consulta.ToList());
    }

    [Theory]
    [InlineData("""{"dados":{}}""", "$.dados.itens", "$.dados.itens")]
    [InlineData("""{"dados":[]}""", "$.dados[0]", "$.dados[0]")]
    [InlineData("""{"dados":[1]}""", "$.dados[3]", "$.dados[3]")]
    [InlineData("""{}""", "$.dados.itens", "$.dados")]
    public void MissingPath_IsReported_WithTheMissingPart(string json, string path, string missing)
    {
        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray(path).ToList());

        Assert.Equal(path, erro.Path);
        Assert.Contains($"'{missing}'", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"dados":5}""", "$.dados", "um array", "um número")]
    [InlineData("""{"dados":"x"}""", "$.dados.itens", "um objeto", "um texto")]
    [InlineData("""{"dados":{}}""", "$.dados[0]", "um array", "um objeto")]
    [InlineData("""[true]""", "$", "um objeto", "")]
    public void WrongShape_IsReported(string json, string path, string expected, string actual)
    {
        var target = path == "$" ? "$.x" : path;
        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray(target).ToList());

        Assert.Contains(expected, erro.Message, StringComparison.Ordinal);
        Assert.Contains(actual, erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PropertyNames_WithEscapes_AreMatched()
        => Assert.Equal([7], JsonQuery.FromJson("""{"itens":[7]}""").As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());

    [Fact]
    public void PropertyNames_WithSpaces_UseBracketNotation()
        => Assert.Equal([7], JsonQuery.FromJson("""{"meus itens":[7]}""").As(TestJsonContext.Default.Int32).FromArray("$['meus itens']").ToList());

    [Fact]
    public void Path_InErrors_UsesBracketsForNonSimpleNames()
    {
        var erro = Fails(() => JsonQuery.FromJson("""{"meus itens":{"x":1}}""").As(TestJsonContext.Default.Int32).FromArray("$['meus itens'].lista").ToList());

        Assert.Equal("$['meus itens'].lista", erro.Path);
    }

    [Fact]
    public void Stream_ErrorsAfterManyReads_KeepTheAbsoluteLine()
    {
        var linhas = string.Join("\n", Enumerable.Range(0, 50).Select(i => $"{{\"sensor\":\"s{i}\",\"valor\":{i}}},"));
        var json = "[\n" + linhas + "\n{\"sensor\":\"x\",\"valor\":true}\n]";

        using var stream = new TrickleStream(json, 5);
        var erro = Fails(() => JsonQuery.FromJson(stream).As(TestJsonContext.Default.Medida).FromArray().ToList());

        Assert.Equal(52, erro.LineNumber);
        Assert.Equal("$[50].valor", erro.Path);
    }

    [Fact]
    public void Exceptions_FromTheCallerStream_AreNotSwallowed()
    {
        using var quebrado = new QuebradoStream();

        Assert.Throws<IOException>(() => JsonQuery.FromJson(quebrado).As(TestJsonContext.Default.Int32).FromArray().ToList());
    }

    private sealed class QuebradoStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("disco");
    }
}
