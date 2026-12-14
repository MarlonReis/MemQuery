using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace MemQuery.Json.Tests;

/// <summary>
/// Limites por item (ADR 0032): <see cref="JsonSourceOptions.MaxBytesPerItem"/> vale para cada elemento, linha ou valor,
/// nunca para o documento, e <see cref="JsonSourceOptions.MaxItems"/> só limita quando é definido.
/// </summary>
public class JsonPerItemLimitsTests
{
    private static JsonDeserializationException Fails(Func<object?> action)
    {
        var erro = Assert.Throws<JsonDeserializationException>(action);
        Assert.Equal("22032", erro.SqlState);
        Assert.Contains("MaxBytesPerItem", erro.Message, StringComparison.Ordinal);
        return erro;
    }

    private static string Array(int itens) => "[" + string.Join(",", Enumerable.Range(0, itens).Select(i => i % 10)) + "]";

    private static string Linhas(int linhas) => string.Concat(Enumerable.Range(0, linhas).Select(i => $"{i % 10}\n"));

    [Fact]
    public void Document_MuchLargerThanTheLimit_Reads_WhenEveryItemFits()
    {
        var json = Array(5_000);   // 10 KB, itens de 1 ou 2 bytes
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 2 };

        Assert.Equal(5_000, JsonQuery.FromJson(json, opcoes).As(TestJsonContext.Default.Int32).FromArray().Count());
        Assert.Equal(5_000, JsonQuery.FromJson(Encoding.UTF8.GetBytes(json).AsMemory(), opcoes).As(TestJsonContext.Default.Int32).FromArray().Count());
        using var stream = new TrickleStream(json, 4096);
        Assert.Equal(5_000, JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray().Count());
    }

    [Fact]
    public void JsonLines_LineAboveTheLimit_AlreadyWhollyInTheBuffer_SaysWhichLine()
    {
        // Com limite 1, o buffer começa com 4 bytes e a primeira leitura pede 4 (1 + 1 e os 3 do BOM): "12\n" chega
        // inteiro, com o "\n", e o limite é conferido na linha completa, não na janela.
        using var stream = new TrickleStream("12\n", 4096);

        var erro = Fails(() => JsonQuery.FromJsonLines(stream, new JsonSourceOptions { MaxBytesPerItem = 1 }).As(b => b.Length).ToList());
        Assert.Equal("$", erro.Path);
        Assert.Equal(1, erro.LineNumber);
        Assert.StartsWith("A linha 1 passou do limite de 1 bytes por item", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValueAboveTheLimit_SaysWhichValue()
    {
        var erro = Fails(() => JsonQuery.FromJson("[1,22]", new JsonSourceOptions { MaxBytesPerItem = 2 }).As(TestJsonContext.Default.Int32).FromArray().ToList());

        Assert.Equal("$[1]", erro.Path);
        Assert.Null(erro.LineNumber);
        Assert.StartsWith("O valor em '$[1]' passou do limite de 2 bytes por item.", erro.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(4096)]
    public void Stream_NeverReadsMoreThanOneByteBeyondTheLimit(int pedaco)
    {
        // "[" e uma string sem fim: o item nunca fecha. A janela para com MaxBytesPerItem + 1 bytes pendentes, mais o
        // "[" já confirmado (e, na primeira leitura, no máximo 3 bytes a mais para olhar o BOM, que aqui cabem no limite).
        using var stream = new TrickleStream("[\"" + new string('a', 10_000), pedaco);

        Fails(() => JsonQuery.FromJson(stream, new JsonSourceOptions { MaxBytesPerItem = 20 }).As(TestJsonContext.Default.String).FromArray().ToList());
        Assert.Equal(22, stream.BytesRead);
    }

    [Fact]
    public void Stream_KeepsTheBufferNearTheLimit_NotNearTheDocument()
    {
        var json = Array(200_000);   // 400 KB
        using var stream = new TrickleStream(json, 1 << 20);
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 8 };

        Assert.Equal(200_000, JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray().Count());
        Assert.True(stream.LargestBuffer <= 16, $"buffer de {stream.LargestBuffer} bytes");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(4096)]
    public void ItemWithItsSeparator_IsInclusive_InEveryChunkSize(int pedaco)
    {
        const string json = "[10, 200,3]";   // itens: "10" (2), ", 200" (5) e ",3" (2)
        var exato = new JsonSourceOptions { MaxBytesPerItem = 5 };
        var menor = new JsonSourceOptions { MaxBytesPerItem = 4 };

        using (var cabe = new TrickleStream(json, pedaco))
        {
            Assert.Equal([10, 200, 3], JsonQuery.FromJson(cabe, exato).As(TestJsonContext.Default.Int32).FromArray().ToList());
        }

        using var naoCabe = new TrickleStream(json, pedaco);
        Assert.Equal("$[1]", Fails(() => JsonQuery.FromJson(naoCabe, menor).As(TestJsonContext.Default.Int32).FromArray().ToList()).Path);
        Assert.Equal([10, 200, 3], JsonQuery.FromJson(json, exato).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Equal("$[1]", Fails(() => JsonQuery.FromJson(json, menor).As(TestJsonContext.Default.Int32).FromArray().ToList()).Path);
    }

    [Fact]
    public void ItemsAlreadyDelivered_StayDelivered_WhenALaterItemIsTooLarge()
    {
        using var stream = new TrickleStream("[1,2,\"longo demais\",4]", 3);
        var lidos = new System.Collections.Generic.List<string>();
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 4 };

        Fails(() =>
        {
            foreach (var item in JsonQuery.FromJson(stream, opcoes).As(b => Encoding.UTF8.GetString(b)).FromArray())
            {
                lidos.Add(item);
            }

            return null;
        });

        Assert.Equal(["1", "2"], lidos);
    }

    [Fact]
    public void WholeValue_FromItem_IsOneItem()
    {
        const string json = "{\"nome\":\"Sul\"}";   // 14 bytes
        var exato = new JsonSourceOptions { MaxBytesPerItem = 14 };
        var menor = new JsonSourceOptions { MaxBytesPerItem = 13 };

        Assert.Equal(14, JsonQuery.FromJson(json, exato).As(b => b.Length).FromItem().Single());
        Assert.Equal("$", Fails(() => JsonQuery.FromJson(json, menor).As(b => b.Length).FromItem().ToList()).Path);
        using var stream = new TrickleStream(json, 5);
        Assert.Equal("$", Fails(() => JsonQuery.FromJson(stream, menor).As(b => b.Length).FromItem().ToList()).Path);
    }

    [Fact]
    public void SkippedSibling_AboveTheLimit_IsRejected_InMemoryAndStream()
    {
        const string json = "{\"grande\":\"xxxxxxxxxxxxxxxxxxxx\",\"itens\":[1,2]}";
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 8 };

        Assert.Equal("$", Fails(() => JsonQuery.FromJson(json, opcoes).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList()).Path);   // o valor pulado está em "$"
        using var stream = new TrickleStream(json, 3);
        Assert.Equal("$", Fails(() => JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList()).Path);
        Assert.Equal([1, 2], JsonQuery.FromJson(json, new JsonSourceOptions { MaxBytesPerItem = 24 }).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());
    }

    [Fact]
    public void LongTokenAfterTheValue_IsRejected_OnlyInTheStream()
    {
        // Depois do valor lido, o resto só é validado: na memória já está todo lido; no Stream, nada guarda mais que o limite.
        const string json = "{\"itens\":[1],\"fim\":\"xxxxxxxxxxxxxxxxxxxxxxxx\"}";
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 8 };

        Assert.Equal([1], JsonQuery.FromJson(json, opcoes).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList());
        using var stream = new TrickleStream(json, 3);
        Assert.Equal("$.itens", Fails(() => JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray("$.itens").ToList()).Path);
    }

    [Fact]
    public void ByteOrderMark_DoesNotCount_EvenWithATinyLimit()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'[', (byte)'7', (byte)']' };
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 1 };

        using var stream = new TrickleStream(bytes, 1);
        Assert.Equal([7], JsonQuery.FromJson(stream, opcoes).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Equal([7], JsonQuery.FromJson(bytes.AsMemory(), opcoes).As(TestJsonContext.Default.Int32).FromArray().ToList());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4096)]
    public void JsonLines_LineIsInclusive_AndCountsTheCarriageReturn(int pedaco)
    {
        const string texto = "1\n\"abcd\"\r\n3";   // linhas de 1, 7 ("abcd" com aspas e \r) e 1 bytes
        var exato = new JsonSourceOptions { MaxBytesPerItem = 7 };
        var menor = new JsonSourceOptions { MaxBytesPerItem = 6 };

        using (var cabe = new TrickleStream(texto, pedaco))
        {
            Assert.Equal(["1", "\"abcd\"", "3"], JsonQuery.FromJsonLines(cabe, exato).As(b => Encoding.UTF8.GetString(b)).ToList());
        }

        using var naoCabe = new TrickleStream(texto, pedaco);
        var erro = Fails(() => JsonQuery.FromJsonLines(naoCabe, menor).As(b => b.Length).ToList());
        Assert.Equal(2, erro.LineNumber);
        Assert.StartsWith("A linha 2 passou do limite de 6 bytes por item", erro.Message, StringComparison.Ordinal);
        Assert.Equal("$", erro.Path);
        Assert.Equal(2, Fails(() => JsonQuery.FromJsonLines(texto, menor).As(b => b.Length).ToList()).LineNumber);
    }

    [Fact]
    public void JsonLines_LastLineWithoutNewline_IsInclusive()
    {
        const string texto = "1\n12345";
        var exato = new JsonSourceOptions { MaxBytesPerItem = 5 };
        var menor = new JsonSourceOptions { MaxBytesPerItem = 4 };

        using (var cabe = new TrickleStream(texto, 2))
        {
            Assert.Equal([1, 12345], JsonQuery.FromJsonLines(cabe, exato).As(TestJsonContext.Default.Int32).ToList());
        }

        using var naoCabe = new TrickleStream(texto, 2);
        Assert.Equal(2, Fails(() => JsonQuery.FromJsonLines(naoCabe, menor).As(TestJsonContext.Default.Int32).ToList()).LineNumber);
        Assert.Equal(2, Fails(() => JsonQuery.FromJsonLines(texto, menor).As(TestJsonContext.Default.Int32).ToList()).LineNumber);
    }

    [Fact]
    public void JsonLines_ManyLines_ReadWithATinyLimit()
    {
        var texto = Linhas(20_000);
        using var stream = new TrickleStream(texto, 1 << 20);
        var opcoes = new JsonSourceOptions { MaxBytesPerItem = 1 };

        Assert.Equal(20_000, JsonQuery.FromJsonLines(stream, opcoes).As(TestJsonContext.Default.Int32).Count());
        Assert.True(stream.LargestBuffer <= 8, $"buffer de {stream.LargestBuffer} bytes");
    }

    [Fact]
    public void MaxItems_IsUnlimitedByDefault_AndAcceptsNull()
    {
        Assert.Null(new JsonSourceOptions().MaxItems);
        var semLimite = new JsonSourceOptions { MaxItems = null };

        Assert.Equal(5_000, JsonQuery.FromJson(Array(5_000), semLimite).As(TestJsonContext.Default.Int32).FromArray().Count());
        Assert.Equal(5_000, JsonQuery.FromJsonLines(Linhas(5_000), semLimite).As(TestJsonContext.Default.Int32).Count());
    }

    [Fact]
    public void MaxItems_WhenSet_StillLimitsArraysAndLines()
    {
        var tres = new JsonSourceOptions { MaxItems = 3 };

        Assert.Equal(3, JsonQuery.FromJson(Array(3), tres).As(TestJsonContext.Default.Int32).FromArray().Count());
        var erro = Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJson(Array(4), tres).As(TestJsonContext.Default.Int32).FromArray().ToList());
        Assert.Contains("limite de 3 itens", erro.Message, StringComparison.Ordinal);
        Assert.Equal(3, JsonQuery.FromJsonLines(Linhas(3), tres).As(TestJsonContext.Default.Int32).Count());
        erro = Assert.Throws<JsonDeserializationException>(() => JsonQuery.FromJsonLines(Linhas(4), tres).As(TestJsonContext.Default.Int32).ToList());
        Assert.Contains("limite de 3 itens", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Options_ValidateTheNewLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxBytesPerItem = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxItems = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSourceOptions { MaxItems = -1 });
        Assert.Equal(1, new JsonSourceOptions { MaxBytesPerItem = 1 }.MaxBytesPerItem);
        Assert.Equal(1, new JsonSourceOptions { MaxItems = 1 }.MaxItems);
    }
}
