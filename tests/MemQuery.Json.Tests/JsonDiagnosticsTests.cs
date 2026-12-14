using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace MemQuery.Json.Tests;

/// <summary>
/// Posição exata dos erros, limites nas fronteiras e o texto de cada mensagem: o que o usuário lê para achar o
/// problema no documento.
/// </summary>
public class JsonDiagnosticsTests
{
    private const string ItemInvalido = "{\"sensor\":\"a\",\"valor\":\"x\"}";

    private static JsonDeserializationException Fails(Func<object?> action) => Assert.Throws<JsonDeserializationException>(action);

    private static long PositionAlone() => Fails(() => JsonQuery.FromJson(ItemInvalido).As(TestJsonContext.Default.Medida).FromItem().ToList()).BytePositionInLine!.Value;

    [Theory]
    [InlineData("[" + ItemInvalido + "]", 1, 1)]
    [InlineData("   [" + ItemInvalido + "]", 1, 4)]
    [InlineData("[\n  " + ItemInvalido + "]", 2, 2)]
    [InlineData("[\n\n\n    " + ItemInvalido + "]", 4, 4)]
    public void Conversion_ReportsTheAbsoluteLineAndPositionOfTheItem(string json, long line, long offset)
    {
        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Medida).FromArray().ToList());

        Assert.Equal(line, erro.LineNumber);
        Assert.Equal(PositionAlone() + offset, erro.BytePositionInLine);
        Assert.Contains($"(linha {line}, posição {erro.BytePositionInLine})", erro.Message, StringComparison.Ordinal);
        Assert.Equal(typeof(Medida), erro.TargetType);
    }

    [Fact]
    public void Conversion_InACustomParser_HasNoDocumentPosition()
    {
        // O parser recebe só os bytes do item: a linha que o JsonSerializer conta não é a do documento.
        var erro = Fails(() => JsonQuery.FromJson("[\n" + ItemInvalido + "]")
            .As(b => JsonSerializer.Deserialize(b, TestJsonContext.Default.Medida)!)
            .FromArray()
            .ToList());

        Assert.Null(erro.LineNumber);
        Assert.Null(erro.BytePositionInLine);
        Assert.DoesNotContain("(linha", erro.Message, StringComparison.Ordinal);
        Assert.Equal("$[0].valor", erro.Path);
    }

    [Fact]
    public void Reflection_ReportsTheDocumentLine_AndIgnoresCase()
    {
        var erro = Fails(() => JsonQuery.FromJson("[\n" + ItemInvalido + "]").As<Medida>().FromArray().ToList());
        Assert.Equal(2, erro.LineNumber);

        var loja = JsonQuery.FromJson("{\"NOME\":\"Centro\",\"Cidade\":\"Recife\",\"FATURAMENTO\":10}").As<Loja>().Deserialize();
        Assert.Equal(new Loja("Centro", "Recife", 10m), loja);
    }

    [Fact]
    public void JsonLines_ReportsThePositionAfterLeadingWhitespace()
    {
        var semRecuo = Fails(() => JsonQuery.FromJsonLines(ItemInvalido).As(TestJsonContext.Default.Medida).ToList());
        var comRecuo = Fails(() => JsonQuery.FromJsonLines("{\"sensor\":\"b\",\"valor\":1}\n  \t" + ItemInvalido).As(TestJsonContext.Default.Medida).ToList());

        Assert.Equal(semRecuo.BytePositionInLine + 3, comRecuo.BytePositionInLine);
        Assert.Equal(2, comRecuo.LineNumber);
    }

    [Fact]
    public void JsonLines_MaxItems_IsInclusive()
    {
        var opcoes = new JsonSourceOptions { MaxItems = 2 };

        Assert.Equal([1, 2], JsonQuery.FromJsonLines("1\n2\n", opcoes).As(TestJsonContext.Default.Int32).ToList());
        var erro = Fails(() => JsonQuery.FromJsonLines("1\n2\n3\n", opcoes).As(TestJsonContext.Default.Int32).ToList());
        Assert.Equal("$", erro.Path);
        Assert.Contains("2", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MaxBytesPerItem_IsInclusive_ForMemoryAndStream()
    {
        const string json = "[1,2,3]";   // o maior item é ",2" (ou ",3"): 2 bytes
        var exato = new JsonSourceOptions { MaxBytesPerItem = 2 };
        var menor = new JsonSourceOptions { MaxBytesPerItem = 1 };

        Assert.Equal([1, 2, 3], JsonQuery.FromJson(json, exato).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Fails(() => JsonQuery.FromJson(json, menor).As(TestJsonContext.Default.Int32).FromArray().ToList());

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
        {
            Assert.Equal([1, 2, 3], JsonQuery.FromJson(stream, exato).As(TestJsonContext.Default.Int32).FromArray().ToList());
        }

        using var maior = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Fails(() => JsonQuery.FromJson(maior, menor).As(TestJsonContext.Default.Int32).FromArray().ToList());
    }

    [Theory]
    [InlineData("x", "começa com '$'")]
    [InlineData("$x", "cada passo começa com '.' ou '['")]
    [InlineData("$.", "depois de '.' vem o nome")]
    [InlineData("$['a", "fecha com ']")]
    [InlineData("$[", "Caminho JSON inválido: '$['")]
    public void InvalidPath_ExplainsTheRule(string path, string regra)
    {
        var erro = Assert.Throws<ArgumentException>(() => JsonQuery.FromJson("[]").As(TestJsonContext.Default.Int32).FromArray(path));

        Assert.Contains(regra, erro.Message, StringComparison.Ordinal);
        Assert.Contains("Use $, .nome, ['nome'] e [n]", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QuotedPath_AtTheStart_IsAccepted_AndAnEmptyNameIsQuotedInErrors()
    {
        Assert.Equal([7], JsonQuery.FromJson("{\"a b\":{\"c\":[7]}}").As(TestJsonContext.Default.Int32).FromArray("$['a b'].c").ToList());

        var erro = Fails(() => JsonQuery.FromJson("{\"x\":[1]}").As(TestJsonContext.Default.Int32).FromArray("$['']").ToList());
        Assert.Equal("$['']", erro.Path);
    }

    [Fact]
    public void IndexBeyondTheArray_IsNotFound()
    {
        var erro = Fails(() => JsonQuery.FromJson("[[1],[2]]").As(TestJsonContext.Default.Int32).FromArray("$[5]").ToList());

        Assert.Equal("$[5]", erro.Path);
        Assert.Contains("não existe", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"a\":1}", "um objeto")]
    [InlineData("[[1]]", "um array")]
    [InlineData("true", "um booleano")]
    [InlineData("false", "um booleano")]
    [InlineData("null", "null")]
    [InlineData("\"t\"", "um texto")]
    [InlineData("3", "um número")]
    public void WrongValueAtThePath_NamesWhatWasFound(string json, string encontrado)
    {
        ArgumentNullException.ThrowIfNull(json);

        // "$" espera um array; "$.a" espera um objeto para entrar em "a".
        var caminho = json.StartsWith('{') ? "$" : "$.a";
        var erro = Fails(() => JsonQuery.FromJson(json).As(TestJsonContext.Default.Int32).FromArray(caminho).ToList());

        Assert.EndsWith($"mas o valor é {encontrado}.", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TruncatedStream_SaysTheDocumentEndedEarly()
    {
        using var stream = new TrickleStream("{\"dados\":", 2);

        var erro = Fails(() => JsonQuery.FromJson(stream).As(TestJsonContext.Default.Int32).FromArray("$.dados").ToList());

        Assert.Contains("JSON", erro.Message, StringComparison.Ordinal);
        Assert.Equal("$.dados", erro.Path);
    }

    [Fact]
    public void GarbageAfterTheArray_IsRejectedWhenTheDocumentIsDrained()
    {
        var erro = Fails(() => JsonQuery.FromJson("[1] x").As(TestJsonContext.Default.Int32).FromArray().ToList());

        Assert.StartsWith("JSON inválido perto de '$'", erro.Message, StringComparison.Ordinal);
        Assert.Equal(1, erro.LineNumber);
    }
}
