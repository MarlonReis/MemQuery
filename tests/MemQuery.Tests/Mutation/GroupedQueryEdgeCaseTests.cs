using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Ordem em que HAVING, ORDER BY e paginação se compõem nos grupos (ADR 0026).
public class GroupedQueryEdgeCaseTests
{
    private sealed record Item(string Grupo, int Peso);

    // Tamanhos: a = 3, b = 1, c = 2, d = 2 (nesta ordem de aparição).
    private static readonly Item[] Itens =
    [
        new("a", 1), new("b", 1), new("a", 2), new("c", 1), new("d", 1), new("c", 2), new("a", 3), new("d", 2),
    ];

    private static GroupedQuery<string, Item> Grupos() => Itens.AsQuery().GroupBy(i => i.Grupo);

    private static string[] Chaves(GroupedQuery<string, Item> q) => [.. q.ToList().Select(g => g.Key)];

    [Fact]
    public void Having_AfterSkipOrTake_FiltersThePage()
    {
        Assert.Equal(["b", "c", "d"], Chaves(Grupos().Skip(1).Having(_ => true)));
        Assert.Equal(["a", "b"], Chaves(Grupos().Take(2).Having(_ => true)));
    }

    [Fact]
    public void Having_KeepsTheOrderingForThenBy()
    {
        // ORDER BY COUNT(*), Grupo DESC: o HAVING no meio não descarta o primeiro critério.
        Assert.Equal(["b", "d", "c", "a"], Chaves(Grupos().OrderBy(g => g.Count()).Having(_ => true).ThenByDescending(g => g.Key)));
        Assert.Equal(["b", "d", "c", "a"], Chaves(Grupos().OrderBy(g => g.Count()).ThenByDescending(g => g.Key)));
    }

    [Fact]
    public void Skip_Zero_KeepsTheOrderingForThenBy()
        => Assert.Equal(["b", "d", "c", "a"], Chaves(Grupos().OrderBy(g => g.Count()).Skip(0).ThenByDescending(g => g.Key)));

    [Fact]
    public void OrderByDescending_IsStableAndDescending()
    {
        Assert.Equal(["a", "c", "d", "b"], Chaves(Grupos().OrderByDescending(g => g.Count())));
        Assert.Equal(["a", "c", "d", "b"], Chaves(Grupos().OrderBy(g => g.Key).OrderByDescending(g => g.Count())));   // substitui a ordem anterior
    }

    [Fact]
    public void OrderBy_AfterTake_OrdersOnlyThePage()
        => Assert.Equal(["b", "a"], Chaves(Grupos().Take(2).OrderByDescending(g => g.Key)));

    [Fact]
    public void Take_Twice_KeepsTheSmallest()
    {
        Assert.Equal(["a"], Chaves(Grupos().Take(3).Take(1)));
        Assert.Equal(["a"], Chaves(Grupos().Take(1).Take(3)));
    }

    [Fact]
    public void Select_IsDescribed()
        => Assert.Contains("(SELECT ... GROUP BY)", Grupos().Select(g => g.Key).ToString(), StringComparison.Ordinal);
}
