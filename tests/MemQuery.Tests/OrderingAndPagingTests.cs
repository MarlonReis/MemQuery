using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class OrderingAndPagingTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    [Fact]
    public void OrderBy_Default_PutsNullsLastAscending_AndFirstDescending()
    {
        // D5/ADR 0006: o nulo se comporta como o maior valor (PostgreSQL, Oracle).
        Assert.Equal([2, 5, 4, 1, 3], Ids(Q.OrderBy(f => f.Salario)));
        Assert.Equal([3, 1, 4, 2, 5], Ids(Q.OrderByDescending(f => f.Salario)));
    }

    [Fact]
    public void OrderBy_SqlServer_PutsNullsFirstAscending_AndLastDescending()
    {
        Assert.Equal([3, 2, 5, 4, 1], Ids(Q.OrderBy(f => f.Salario, NullOrdering.SqlServer)));
        Assert.Equal([1, 4, 2, 5, 3], Ids(Q.OrderByDescending(f => f.Salario, NullOrdering.SqlServer)));
    }

    [Fact]
    public void OrderBy_NullOrdering_IsAppliedAfterDirection()
    {
        Assert.Equal([2, 5, 4, 1, 3], Ids(Q.OrderBy(f => f.Salario, NullOrdering.Last)));
        Assert.Equal([3, 1, 4, 2, 5], Ids(Q.OrderByDescending(f => f.Salario, NullOrdering.First)));
    }

    [Fact]
    public void OrderBy_IsStable_And_ThenByAppends()
    {
        Assert.Equal([5, 2, 3, 4, 1], Ids(Q.OrderBy(f => f.Idade)));
        Assert.Equal([5, 2, 3, 4, 1], Ids(Q.OrderBy(f => f.Idade).ThenByDescending(f => f.Salario)));   // 3 tem salário NULL: primeiro no DESC
        Assert.Equal([5, 2, 4, 3, 1], Ids(Q.OrderBy(f => f.Idade).ThenByDescending(f => f.Salario, NullOrdering.Last)));
        Assert.Equal([1, 3, 4, 2, 5], Ids(Q.OrderByDescending(f => f.Idade).ThenBy(f => f.Id)));
    }

    [Fact]
    public void OrderBy_AgainReplacesPreviousOrdering()
        => Assert.Equal(Ids(Q.OrderBy(f => f.Id)), Ids(Q.OrderBy(f => f.Idade).OrderBy(f => f.Id)));

    [Fact]
    public void OrderBy_DeepPath_And_Comparer()
    {
        Assert.Equal([2, 1, 5, 3, 4], Ids(Q.OrderBy(f => f.Departamento!.Nome).ThenBy(f => f.Id)));     // 3 e 4: caminho ausente = NULL, por último
        var porNomeSemCaixa = new[] { "b", "A", "a", "B" }.AsQuery().OrderBy(s => s, comparer: StringComparer.OrdinalIgnoreCase);
        Assert.Equal(["A", "a", "b", "B"], porNomeSemCaixa.ToArray());
    }

    [Fact]
    public void OrderBy_Strings_IsOrdinal()
        => Assert.Equal(["B", "a", "b"], new[] { "b", "a", "B" }.AsQuery().OrderBy(s => s).ToArray());

    [Fact]
    public void SkipTake()
    {
        Assert.Equal([2, 3], Ids(Q.Skip(1).Take(2)));
        Assert.Equal([2, 3], Ids(Q.Take(3).Skip(1)));               // como no LINQ
        Assert.Equal([3, 4, 5], Ids(Q.Skip(1).Skip(1)));
        Assert.Equal([1, 2], Ids(Q.Take(4).Take(2)));
        Assert.Empty(Q.Take(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Skip(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Take(-1));
    }

    [Fact]
    public void WhereAfterTake_FiltersTheTakenRows()
        => Assert.Equal([2], Ids(Q.Take(2).Where(f => f.Idade).LessThan(30)));

    [Fact]
    public void OrderByAfterTake_OrdersTheTakenRows()
        => Assert.Equal([2, 1], Ids(Q.Take(2).OrderBy(f => f.Idade)));

    [Fact]
    public void FullPipeline()
    {
        var q = Q.Where(f => f.Salario).IsNotNull()
            .OrderByDescending(f => f.Salario)
            .ThenBy(f => f.Id)
            .Skip(1)
            .Take(2);
        Assert.Equal([4, 2], Ids(q));
    }
}
