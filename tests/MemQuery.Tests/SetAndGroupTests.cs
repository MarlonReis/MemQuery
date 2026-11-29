using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class SetAndGroupTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Sets()
    {
        var a = new[] { 1, 2, 2, 3 }.AsQuery();
        int[] b = [2, 3, 4];

        Assert.Equal([1, 2, 3, 4], a.Union(b).ToArray());
        Assert.Equal([1, 2, 2, 3, 2, 3, 4], a.UnionAll(b).ToArray());
        Assert.Equal([2, 3], a.Intersect(b).ToArray());
        Assert.Equal([1], a.Except(b).ToArray());

        var s = new[] { "a", "B" }.AsQuery();
        Assert.Equal(["a", "B"], s.Union(["A", "b"], StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.Equal(["a", "B"], s.Intersect(["A", "b"], StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.Empty(s.Except(["A", "b"], StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void GroupBy_Having_OrderBy_Select()
    {
        var r = Q.GroupBy(f => f.Idade > 30)
            .Having(g => g.Count() > 1)
            .OrderByDescending(g => g.Count())
            .Select(g => new { g.Key, Qtde = g.Count() })
            .ToArray();

        Assert.Equal(2, r.Length);
        Assert.True(r[0].Key);
        Assert.Equal(3, r[0].Qtde);
    }

    [Fact]
    public void GroupBy_NullKeysFormOneGroup()
    {
        var g = Q.GroupBy(f => f.Departamento?.Nome).ToList();
        Assert.Equal(3, g.Count);
        Assert.Equal(2, g.Single(x => x.Key is null).Count());
    }

    [Fact]
    public void GroupedQuery_TakeThenSkip_FollowsCallOrder()
    {
        var g = Q.GroupBy(f => f.Id).OrderBy(x => x.Key);
        Assert.Equal([2, 3], g.Take(3).Skip(1).Select(x => x.Key).ToArray());
        Assert.Equal([2, 3], g.Skip(1).Take(2).Select(x => x.Key).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => g.Take(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.Skip(-1));
    }

    [Fact]
    public void GroupedQuery_OrderByReplaces_ThenByAppends()
    {
        var g = Q.GroupBy(f => f.Idade);
        Assert.Equal([19, 25, 31, 40], g.OrderByDescending(x => x.Key).OrderBy(x => x.Key).Select(x => x.Key).ToArray());
        Assert.Equal([31, 19, 25, 40], g.OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Select(x => x.Key).ToArray());
        Assert.Equal(4, g.Count());
    }
}
