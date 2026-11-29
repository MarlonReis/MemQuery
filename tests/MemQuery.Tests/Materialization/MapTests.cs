using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class MapTests
{
    private sealed record Item(string? Chave, int Valor);

    private delegate IReadOnlyDictionary<string, int> Mapper(Query<Item> query, StringComparer? comparer, DuplicateKeyPolicy duplicates);

    private static readonly Dictionary<string, Mapper> Maps = new(StringComparer.Ordinal)
    {
        ["ToMap"] = (q, c, d) => q.ToMap(i => i.Chave!, i => i.Valor, c, d),
        ["ToSortedMap"] = (q, c, d) => q.ToSortedMap(i => i.Chave!, i => i.Valor, c, d),
        ["ToSortedList"] = (q, c, d) => q.ToSortedList(i => i.Chave!, i => i.Valor, c, d),
        ["ToImmutableMap"] = (q, c, d) => q.ToImmutableMap(i => i.Chave!, i => i.Valor, c, d),
        ["ToFrozenMap"] = (q, c, d) => q.ToFrozenMap(i => i.Chave!, i => i.Valor, c, d),
        ["ToReadOnlyMap"] = (q, c, d) => q.ToReadOnlyMap(i => i.Chave!, i => i.Valor, c, d),
        ["ToConcurrentMap"] = (q, c, d) => q.ToConcurrentMap(i => i.Chave!, i => i.Valor, c, d),
#if NET9_0_OR_GREATER
        ["ToOrderedMap"] = (q, c, d) => q.ToOrderedMap(i => i.Chave!, i => i.Valor, c, d),
#endif
    };

    public static TheoryData<string> Nomes => [.. Maps.Keys];

    private static Query<Item> Items(params Item[] items) => items.AsQuery();

    [Theory]
    [MemberData(nameof(Nomes))]
    public void UniqueKeys_BecomeOneEntryEach_AndTheQueryRunsOnce(string mapa)
    {
        var fonte = new CountingSource<Item>([new("b", 2), new("a", 1), new("c", 3)]);

        var resultado = Maps[mapa](fonte.AsQuery(), null, DuplicateKeyPolicy.Throw);

        Assert.Equal(1, fonte.Enumerations);
        Assert.Equal(3, resultado.Count);
        Assert.Equal(2, resultado["b"]);
    }

    [Theory]
    [MemberData(nameof(Nomes))]
    public void DuplicateKey_ThrowsByDefault_WithTheKeyAndTheRow(string mapa)
    {
        var erro = Assert.Throws<DuplicateKeyException>(() => Maps[mapa](Items(new("a", 1), new("b", 2), new("a\n", 3), new("a", 4)), null, DuplicateKeyPolicy.Throw));

        Assert.Equal("a", erro.KeyText);
        Assert.Equal(4, erro.RowNumber);
        Assert.Equal("23505", erro.SqlState);
    }

    [Theory]
    [MemberData(nameof(Nomes))]
    public void KeepFirstAndKeepLast_PickTheRowInQueryOrder(string mapa)
    {
        var q = Items(new("a", 1), new("b", 2), new("a", 3)).OrderBy(i => i.Valor);

        Assert.Equal(1, Maps[mapa](q, null, DuplicateKeyPolicy.KeepFirst)["a"]);
        Assert.Equal(3, Maps[mapa](q, null, DuplicateKeyPolicy.KeepLast)["a"]);
        Assert.Equal(2, Maps[mapa](q, null, DuplicateKeyPolicy.KeepLast).Count);
    }

    [Theory]
    [MemberData(nameof(Nomes))]
    public void NullKey_ThrowsNullKeyException_WithTheRow(string mapa)
    {
        foreach (var politica in new[] { DuplicateKeyPolicy.Throw, DuplicateKeyPolicy.KeepFirst, DuplicateKeyPolicy.KeepLast })
        {
            var erro = Assert.Throws<NullKeyException>(() => Maps[mapa](Items(new("a", 1), new(null, 2)), null, politica));
            Assert.Equal(2, erro.RowNumber);
            Assert.Equal("23502", erro.SqlState);
        }
    }

    [Theory]
    [MemberData(nameof(Nomes))]
    public void TextKeys_UseTheCollation_UnlessAComparerIsGiven(string mapa)
    {
        var semCaixa = Query.From<Item>([new("TI", 1), new("ti", 2)], new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase });

        Assert.Throws<DuplicateKeyException>(() => Maps[mapa](semCaixa, null, DuplicateKeyPolicy.Throw));
        Assert.Equal(2, Maps[mapa](semCaixa, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(1, Maps[mapa](Items(new("TI", 1), new("ti", 2)), StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.KeepFirst)["ti"]);
    }

    [Theory]
    [MemberData(nameof(Nomes))]
    public void InvalidPolicyAndNullArguments_AreRejected(string mapa)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Maps[mapa](Items(), null, (DuplicateKeyPolicy)9));
        Assert.Throws<ArgumentNullException>(() => Maps[mapa](null!, null, DuplicateKeyPolicy.Throw));
    }

    [Fact]
    public void KeyOnlyAndPolicyOverloads_KeepTheRowAsValue()
    {
        var q = Items(new("a", 1), new("b", 2), new("a", 3));

        Assert.Equal(1, q.ToMap(i => i.Chave!, DuplicateKeyPolicy.KeepFirst)["a"].Valor);
        Assert.Equal(3, q.ToSortedMap(i => i.Chave!, DuplicateKeyPolicy.KeepLast)["a"].Valor);
        Assert.Equal(2, q.ToSortedList(i => i.Chave!, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToImmutableMap(i => i.Chave!, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToFrozenMap(i => i.Chave!, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToReadOnlyMap(i => i.Chave!, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToConcurrentMap(i => i.Chave!, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToSortedMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToSortedList(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToImmutableMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToFrozenMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToReadOnlyMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);
        Assert.Equal(2, q.ToConcurrentMap(i => i.Chave!, i => i.Valor, DuplicateKeyPolicy.KeepFirst).Count);

        var unicos = Items(new("a", 1), new("b", 2));
        Assert.Equal(2, unicos.ToMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToSortedMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToSortedList(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToImmutableMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToFrozenMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToReadOnlyMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToConcurrentMap(i => i.Chave!).Count);
        Assert.Equal(2, unicos.ToMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToSortedMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToSortedList(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToImmutableMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToFrozenMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToReadOnlyMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToConcurrentMap(i => i.Chave!, i => i.Valor).Count);
        Assert.Equal(2, unicos.ToMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToSortedMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToSortedList(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToImmutableMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToFrozenMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToReadOnlyMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Equal(2, unicos.ToConcurrentMap(i => i.Chave!, StringComparer.Ordinal, DuplicateKeyPolicy.Throw).Count);
        Assert.Throws<ArgumentNullException>(() => unicos.ToMap<Item, string>(null!));
        Assert.Throws<ArgumentNullException>(() => unicos.ToMap<Item, string, int>(i => i.Chave!, null!));
    }

    [Fact]
    public void SortedMaps_AreInKeyOrder()
    {
        var q = Items(new("b", 2), new("C", 3), new("a", 1));

        Assert.Equal(new[] { "C", "a", "b" }, q.ToSortedMap(i => i.Chave!).Keys);
        Assert.Equal(["a", "b", "C"], q.ToSortedList(i => i.Chave!, StringComparer.OrdinalIgnoreCase, DuplicateKeyPolicy.Throw).Keys);
    }

    [Fact]
    public void ValueTypeKeys_AndNullableKeys()
    {
        int?[] chaves = [1, null];

        Assert.Equal(2, Query.From([1, 2]).ToMap(x => x).Count);
#pragma warning disable CS8714 // a chave anulável é justamente o caso testado: o compilador avisa, a execução lança NullKeyException
        Assert.Equal(2, Assert.Throws<NullKeyException>(() => Query.From(chaves).ToMap(x => x)).RowNumber);
#pragma warning restore CS8714
    }

#if NET9_0_OR_GREATER
    [Fact]
    public void OrderedMap_KeepsTheQueryOrder_AndKeepLastKeepsTheFirstPosition()
    {
        var q = Items(new("b", 1), new("a", 2), new("b", 3), new("c", 4));

        var ultima = q.ToOrderedMap(i => i.Chave!, i => i.Valor, null, DuplicateKeyPolicy.KeepLast);
        Assert.Equal(["b", "a", "c"], ultima.Keys);
        Assert.Equal(3, ultima["b"]);
        Assert.Equal(["b", "a", "c"], q.ToOrderedMap(i => i.Chave!, null, DuplicateKeyPolicy.KeepFirst).Keys);
        Assert.Equal(["a", "c"], Items(new("a", 1), new("c", 2)).ToOrderedMap(i => i.Chave!).Keys);
        Assert.Equal([1, 2], Items(new("a", 1), new("c", 2)).ToOrderedMap(i => i.Chave!, i => i.Valor).Values);
    }
#endif

    [Fact]
    public void ConcurrentMap_PreallocatesAndUsesTheComparer()
    {
        var mapa = Query.From<Item>([new("A", 1)], new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase }).ToConcurrentMap(i => i.Chave!);

        Assert.True(mapa.ContainsKey("a"));
    }
}
