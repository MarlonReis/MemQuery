using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Bordas de condições e operações do núcleo (ADR 0026).
public class QueryEdgeCaseTests
{
    private static Query<Funcionario> F => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Between_IncludesBothBounds()
    {
        Assert.Equal([2, 3, 4], F.Where(f => f.Idade).Between(25, 31).Select(f => f.Id).ToArray());
        Assert.Equal([1, 5], F.Where(f => f.Idade).Not().Between(25, 31).Select(f => f.Id).ToArray());
        Assert.Empty(F.Where(f => f.Idade).Between(31, 25).ToArray());
    }

    [Fact]
    public void OrderByDescending_ReplacesThePreviousOrder()
    {
        var q = F.OrderBy(f => f.Id).OrderByDescending(f => f.Idade);
        Assert.Equal("SELECT * FROM Funcionario ORDER BY Idade DESC NULLS FIRST", q.ToString());
        Assert.Equal([1, 3, 4, 2, 5], q.Select(f => f.Id).ToArray());
    }

    [Fact]
    public void WithRecursive_KeepsTheOptions()
    {
        var agora = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var opcoes = new MemQueryOptions { TimeProvider = new Relogio(new DateTimeOffset(agora)) };
        var datas = Query.WithRecursive([agora.AddDays(2)], q => q.Where(d => d).GreaterThan(agora.AddDays(1)).Select(d => d.AddDays(-1)), options: opcoes);
        Assert.Equal([agora.AddDays(2), agora.AddDays(1)], datas.Where(d => d).InTheFuture().ToArray());
    }

    private sealed class Relogio(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    [Fact]
    public void TakeWithTies_AfterTake_NeedsANewOrderBy()
    {
        var q = F.OrderBy(f => f.Idade).Take(2);
        Assert.Throws<InvalidOperationException>(() => q.TakeWithTies(1));
    }

    [Fact]
    public void WithRecursive_UnionAll_KeepsDuplicates()
    {
        var todas = Query.WithRecursive([1, 1], q => q.Where(x => x).LessThan(3).Select(x => x + 1)).ToArray();
        Assert.Equal([1, 1, 2, 2, 3, 3], todas);

        var distintas = Query.WithRecursiveDistinct([1, 1], q => q.Where(x => x).LessThan(3).Select(x => x + 1)).ToArray();
        Assert.Equal([1, 2, 3], distintas);
    }
}
