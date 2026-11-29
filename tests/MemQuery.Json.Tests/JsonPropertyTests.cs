using System;
using System.Linq;
using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace MemQuery.Json.Tests;

/// <summary>Propriedades (FsCheck): ler o que o JsonSerializer gravou devolve os mesmos itens, em qualquer tamanho de pedaço.</summary>
public class JsonPropertyTests
{
    private static readonly Arbitrary<(Medida[] Medidas, int Chunk)> Casos = ArbMap.Default.ArbFor<(string?[], int[], int)>()
        .Convert(
            t => (t.Item1.Zip(t.Item2, (s, v) => new Medida(s ?? "", v)).ToArray(), 1 + (Math.Abs(t.Item3) % 64)),
            c => (c.Item1.Select(m => (string?)m.Sensor).ToArray(), c.Item1.Select(m => m.Valor).ToArray(), c.Item2));

    [Fact]
    public void Array_RoundTrip_ThroughAChunkedStream()
        => Prop.ForAll(Casos, caso =>
        {
            var json = JsonSerializer.Serialize(caso.Medidas.ToList(), TestJsonContext.Default.ListMedida);
            var lidas = JsonQuery.FromJson(new TrickleStream(json, caso.Chunk)).As(TestJsonContext.Default.Medida).FromArray().ToList();
            return lidas.SequenceEqual(caso.Medidas);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Array_UnderAPath_RoundTrip()
        => Prop.ForAll(Casos, caso =>
        {
            var itens = JsonSerializer.Serialize(caso.Medidas.ToList(), TestJsonContext.Default.ListMedida);
            var json = $$"""{"antes":{"x":[1,{"y":"]"}]},"dados":{"itens":{{itens}}},"depois":null}""";
            var lidas = JsonQuery.FromJson(new TrickleStream(json, caso.Chunk)).As(TestJsonContext.Default.Medida).FromArray("$.dados.itens").ToList();
            return lidas.SequenceEqual(caso.Medidas);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void JsonLines_RoundTrip()
        => Prop.ForAll(Casos, caso =>
        {
            var linhas = string.Concat(caso.Medidas.Select(m => JsonSerializer.Serialize(m, TestJsonContext.Default.Medida) + "\n"));
            var lidas = JsonQuery.FromJsonLines(new TrickleStream(linhas, caso.Chunk)).As(TestJsonContext.Default.Medida).ToList();
            return lidas.SequenceEqual(caso.Medidas);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void Parser_SeesBytesThatDeserializeToTheSameItem()
        => Prop.ForAll(Casos, caso =>
        {
            var json = JsonSerializer.Serialize(caso.Medidas.ToList(), TestJsonContext.Default.ListMedida);
            var lidas = JsonQuery.FromJson(json).As(bytes => JsonSerializer.Deserialize(bytes, TestJsonContext.Default.Medida)!).FromArray().ToList();
            return lidas.SequenceEqual(caso.Medidas);
        }).QuickCheckThrowOnFailure();

}
