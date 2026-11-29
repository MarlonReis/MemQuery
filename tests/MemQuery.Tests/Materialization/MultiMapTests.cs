using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Materialization;

public class MultiMapTests
{
    private sealed record Item(string? Chave, int Valor);

    private static readonly Item[] Itens = [new("b", 1), new("a", 2), new(null, 3), new("b", 4), new("A", 5)];

    [Fact]
    public void ToLookup_GroupsNullLikeGroupBy_AndKeepsTheOrderInsideEachKey()
    {
        var fonte = new CountingSource<Item>(Itens);

        var lookup = fonte.AsQuery().ToLookup(i => i.Chave, i => i.Valor);

        Assert.Equal(1, fonte.Enumerations);
        Assert.Equal([1, 4], lookup["b"]);
        Assert.Equal([3], lookup[null]);
        Assert.Empty(lookup["z"]);
        Assert.Equal(4, lookup.Count);
        Assert.Equal(2, Itens.AsQuery().ToLookup(i => i.Chave)["b"].Count());
    }

    [Fact]
    public void ToLookup_UsesTheCollationOrTheComparer()
    {
        var semCaixa = Query.From(Itens, new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase });

        Assert.Equal([2, 5], semCaixa.ToLookup(i => i.Chave, i => i.Valor)["a"]);
        Assert.Equal([2], semCaixa.ToLookup(i => i.Chave, i => i.Valor, StringComparer.Ordinal)["a"]);
        Assert.Equal(2, Itens.AsQuery().ToLookup(i => i.Chave, StringComparer.OrdinalIgnoreCase)["A"].Count());
    }

    [Fact]
    public void ToMultiMap_ListsEachKey_InQueryOrder_AndRejectsNullKeys()
    {
        var semNulo = Itens.AsQuery().Where(i => i.Chave).IsNotNull();

        var mapa = semNulo.ToMultiMap(i => i.Chave!, i => i.Valor);

        Assert.Equal([1, 4], mapa["b"]);
        Assert.Equal(3, mapa.Count);
        Assert.Equal(2, semNulo.ToMultiMap(i => i.Chave!)["b"].Count);
        Assert.Equal([2, 5], semNulo.ToMultiMap(i => i.Chave!, i => i.Valor, StringComparer.OrdinalIgnoreCase)["a"]);
        Assert.Single(semNulo.ToMultiMap(i => i.Chave!, StringComparer.OrdinalIgnoreCase)["A"], i => i.Valor == 5);
        Assert.Equal(3, Assert.Throws<NullKeyException>(() => Itens.AsQuery().ToMultiMap(i => i.Chave!)).RowNumber);
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        var q = Itens.AsQuery();

        Assert.Throws<ArgumentNullException>(() => ((Query<Item>)null!).ToLookup(i => i.Chave));
        Assert.Throws<ArgumentNullException>(() => q.ToLookup<Item, string?>(null!));
        Assert.Throws<ArgumentNullException>(() => q.ToLookup<Item, string?, int>(i => i.Chave, null!));
        Assert.Throws<ArgumentNullException>(() => q.ToMultiMap<Item, string, int>(i => i.Chave!, null!));
    }

    [Fact]
    public void GroupedQuery_ToMapToMultiMapAndToLookup()
    {
        var grupos = Itens.AsQuery().Where(i => i.Chave).IsNotNull().GroupBy(i => i.Chave!);

        Assert.Equal(5, grupos.ToMap(g => g.Sum(i => i.Valor))["b"]);
        Assert.Equal([1, 4], grupos.ToMultiMap()["b"].Select(i => i.Valor));
        Assert.Equal(3, grupos.ToLookup().Count);

        var comNulo = Itens.AsQuery().GroupBy(i => i.Chave);
        Assert.Single(comNulo.ToLookup()[null]);
#pragma warning disable CS8714, CS8622 // a chave anulável é justamente o caso testado
        Assert.Throws<NullKeyException>(() => comNulo.ToMap(g => g.Count()));
#pragma warning restore CS8714, CS8622
        Assert.Throws<ArgumentNullException>(() => grupos.ToMap<string, Item, int>(null!));
        Assert.Throws<ArgumentNullException>(() => ((GroupedQuery<string, Item>)null!).ToLookup());
    }
}
