using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using MemQuery.InPlace;
using Xunit;

namespace MemQuery.Tests;

// Fase 4: pacote opcional MemQuery.InPlace. Mesma semântica do DML funcional, alterando a própria lista.
public class InPlaceTests
{
    private sealed record Item(string? Sku, int? Qtd);

    private static List<Item> Estoque() => [new("a", 1), new("b", null), new("c", 3)];

    [Fact]
    public void InsertAndTruncate()
    {
        var lista = Estoque();
        Assert.Equal(2, lista.InsertInPlace([new Item("d", 4), new Item("e", 5)]));
        Assert.Equal(5, lista.Count);
        lista.TruncateInPlace();
        Assert.Empty(lista);
    }

    [Fact]
    public void Update_KeepsUnknownRowsAndWorksOnArrays()
    {
        var lista = Estoque();
        Assert.Equal(1, lista.UpdateInPlace(i => i with { Qtd = 0 }, w => w.Where(i => i.Qtd).LessThan(3)));
        Assert.Equal([0, null, 3], lista.Select(i => i.Qtd));

        Item[] array = [.. Estoque()];
        Assert.Equal(3, array.UpdateInPlace(i => i with { Qtd = 7 }));
        Assert.All(array, i => Assert.Equal(7, i.Qtd));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delete_RemovesTrueRowsKeepingOrder(bool usarList)
    {
        IList<Item> lista = usarList ? Estoque() : new Collection<Item>(Estoque());
        Assert.Equal(1, lista.DeleteInPlace(w => w.Where(i => i.Qtd).GreaterThan(2)));
        Assert.Equal(["a", "b"], lista.Select(i => i.Sku));
        Assert.Equal(2, lista.DeleteInPlace());
        Assert.Empty(lista);
    }

    [Fact]
    public void Upsert_UpdatesInPositionAndAppends()
    {
        var lista = Estoque();
        var contagem = lista.UpsertInPlace([new Item("b", 2), new Item("z", 9)], i => i.Sku);
        Assert.Equal(new UpsertCounts(1, 1), contagem);
        Assert.Equal([("a", 1), ("b", 2), ("c", 3), ("z", 9)], lista.Select(i => (i.Sku!, i.Qtd ?? -1)));

        Assert.Throws<CardinalityViolationException>(() => lista.UpsertInPlace([new Item("a", 1), new Item("a", 2)], i => i.Sku));
        Assert.Equal(4, lista.Count);   // falhou: a lista não foi alterada

        var somando = lista.UpsertInPlace([new Item("a", 10)], i => i.Sku, (atual, novo) => atual with { Qtd = atual.Qtd + novo.Qtd });
        Assert.Equal(new UpsertCounts(0, 1), somando);
        Assert.Equal(11, lista[0].Qtd);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Merge_WritesTheResultBack(bool usarList)
    {
        IList<Item> lista = usarList ? Estoque() : new Collection<Item>(Estoque());
        var afetadas = lista.MergeInPlace([("a", 5), ("x", 1)], i => i.Sku, s => s.Item1, m => m
            .WhenMatchedUpdate((i, s) => i with { Qtd = s.Item2 })
            .WhenNotMatchedInsert(s => new Item(s.Item1, s.Item2))
            .WhenNotMatchedBySourceDelete(i => i.Qtd is null));

        Assert.Equal(3, afetadas);
        Assert.Equal([("a", 5), ("c", 3), ("x", 1)], lista.Select(i => (i.Sku!, i.Qtd ?? -1)));
    }

    [Fact]
    public void ValidatesArguments()
    {
        IList<Item> nula = null!;
        Assert.Throws<ArgumentNullException>(() => nula.InsertInPlace([]));
        Assert.Throws<ArgumentNullException>(() => Estoque().InsertInPlace(null!));
        Assert.Throws<ArgumentNullException>(() => nula.UpdateInPlace(i => i));
        Assert.Throws<ArgumentNullException>(() => Estoque().UpdateInPlace(null!));
        Assert.Throws<ArgumentNullException>(() => Estoque().UpdateInPlace(null!, w => w));
        Assert.Throws<ArgumentNullException>(() => nula.DeleteInPlace());
        Assert.Throws<ArgumentNullException>(() => nula.TruncateInPlace());
        Assert.Throws<ArgumentNullException>(() => nula.UpsertInPlace([], i => i.Sku));
        Assert.Throws<ArgumentNullException>(() => nula.MergeInPlace(Array.Empty<Item>(), i => i.Sku, s => s.Sku, m => m));
        Assert.Throws<ArgumentNullException>(() => Estoque().MergeInPlace(Array.Empty<Item>(), i => i.Sku, s => s.Sku, null!));
        Assert.Throws<ArgumentException>(() => Estoque().DeleteInPlace(w => w.OrderBy(i => i.Qtd)));
        Assert.Throws<NotSupportedException>(() => new[] { new Item("a", 1) }.DeleteInPlace());
    }
}
