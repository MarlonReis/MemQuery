using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Xunit;

namespace MemQuery.Tests;

public class ExtensibilityTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void TimeProvider_IsInjectedThroughOptions()
    {
        var em2019 = new FluentQueryOptions { TimeProvider = new FixedClock(new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero)) };
        var q = Dados.Funcionarios.AsQuery(em2019);

        Assert.Equal([1, 3], Ids(q.Where(f => f.Admissao).InThePast()));
        Assert.Equal([2, 4, 5], Ids(q.Where(f => f.Admissao).InTheFuture()));
    }

    [Fact]
    public void Options_AreInheritedByDerivedQueries()
    {
        var opcoes = new FluentQueryOptions();
        var q = Dados.Funcionarios.AsQuery(opcoes);

        Assert.Same(opcoes, q.Select(f => f).Options);
        Assert.Same(opcoes, q.InnerJoin(Dados.Vendas, f => (int?)f.Id, v => v.FuncionarioId, (f, v) => f).Options);
        Assert.Same(opcoes, q.GroupBy(f => f.Idade).Select(g => g.Key).Options);
        Assert.Same(opcoes, q.Select(f => f.Telefones).Flatten().Options);
        Assert.Same(opcoes, new QueryFactory(opcoes).From(Dados.Vendas).Options);
        Assert.Same(FluentQueryOptions.Default, Q.Options);
    }

    [Fact]
    public void RegexTimeout_MustBePositive()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new FluentQueryOptions { RegexTimeout = TimeSpan.Zero });

    [Fact]
    public void Cache_ReusesStructurallyEqualSelectors()
    {
        var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);
        Expression<Func<Funcionario, string?>> a = f => f.Departamento!.Nome;
        Expression<Func<Funcionario, string?>> b = x => x.Departamento!.Nome;
        Expression<Func<Funcionario, string?>> c = f => f.Nome;

        var fa = cache.CompileColumn(a);
        var fb = cache.CompileColumn(b);
        _ = cache.CompileColumn(c);

        Assert.Same(fa, fb);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void Cache_DistinguishesConstants_AndSkipsClosures()
    {
        var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);
        var limite = 30;

        var maior30 = cache.CompileColumn<Funcionario, bool>(f => f.Idade > 30);
        var maior20 = cache.CompileColumn<Funcionario, bool>(f => f.Idade > 20);
        var closure = cache.CompileColumn<Funcionario, bool>(f => f.Idade > limite);

        Assert.NotSame(maior30, maior20);
        Assert.Equal(2, cache.Count);
        Assert.False(maior30(Dados.Funcionarios[1]).Value);
        Assert.True(maior20(Dados.Funcionarios[1]).Value);
        limite = 10;
        Assert.True(cache.CompileColumn<Funcionario, bool>(f => f.Idade > limite)(Dados.Funcionarios[1]).Value);
        Assert.True(closure(Dados.Funcionarios[4]).Value);    // closure lê o valor atual de "limite" (19 > 10)
    }

    [Fact]
    public void Cache_IsThreadSafe()
    {
        var cache = new CachingExpressionCompiler(NullSafeExpressionCompiler.Instance);
        var results = new Func<Funcionario, Maybe<int>>[64];

        System.Threading.Tasks.Parallel.For(0, results.Length, i => results[i] = cache.CompileColumn<Funcionario, int>(f => f.Idade));

        Assert.Equal(1, cache.Count);
        Assert.All(results, r => Assert.Same(results[0], r));
    }

    private sealed class Idade2x : IColumnAccessor<Funcionario, int>
    {
        public string Name => "Idade * 2";

        public Maybe<int> Get(Funcionario row) => row is null ? Maybe<int>.None : Maybe<int>.Some(row.Idade * 2);
    }

    private sealed class Par : IValueOperator<int>
    {
        public bool Test(int value) => value % 2 == 0;

        public string Describe() => "IS EVEN";
    }

    [Fact]
    public void CustomColumn_And_CustomOperator()
    {
        var q = Q.Where(new Idade2x()).GreaterThan(70);
        Assert.Equal([1], Ids(q));
        Assert.Equal("SELECT * FROM Funcionario WHERE Idade * 2 > 70", q.ToString());

        var pares = Q.Where(f => f.Idade).Satisfies(new Par());
        Assert.Equal([1], Ids(pares));
        Assert.EndsWith("WHERE Idade IS EVEN", pares.ToString(), StringComparison.Ordinal);
    }

    private sealed class Concat : IAggregator<string?, string>
    {
        public IAccumulator<string?, string> CreateAccumulator() => new Acc();

        private sealed class Acc : IAccumulator<string?, string>
        {
            private readonly List<string> _items = [];

            public string Result => string.Join(",", _items);

            public void Add(string? value) => _items.Add(value!);
        }
    }

    [Fact]
    public void CustomAggregator_SkipsNulls()
    {
        Assert.Equal("Ana,Bruno,Carla,Diego", Q.Aggregate(f => f.Nome, new Concat()));
        Assert.Equal(5, Q.Aggregate(Aggregators.Count<Funcionario>()));
        Assert.Equal(19, Q.Aggregate(f => f.Idade, Aggregators.Min<int>()).Value);
    }

    [Fact]
    public void ToString_DescribesTheQueryInSql()
    {
        var q = Q.Where(f => f.Departamento!.Nome).EqualTo("TI")
            .And(f => f.Salario).Between(5000m, 9000m)
            .OrGroup(g => g.Where(f => f.Nome).Like("A%").And(f => f.Idade).IsNotNull())
            .AndNotGroup(g => g.Where(f => f.Idade).In(1, 2))
            .OrderByDescending(f => f.Salario, NullOrdering.Last)
            .ThenBy(f => f.Id)
            .Skip(1)
            .Take(10);

        Assert.Equal(
            "SELECT * FROM Funcionario WHERE Departamento.Nome = 'TI' AND Salario BETWEEN 5000 AND 9000 OR (Nome LIKE 'A%' AND Idade IS NOT NULL) AND NOT (Idade IN (1, 2)) ORDER BY Salario DESC NULLS LAST, Id ASC NULLS LAST OFFSET 1 ROWS FETCH FIRST 10 ROWS ONLY",
            q.ToString());

        Assert.Equal("SELECT * FROM Funcionario WHERE Nome = NULL", Q.Where(f => f.Nome).EqualTo(null).ToString());
        Assert.StartsWith("SELECT * FROM (SELECT SELECT * FROM Funcionario", Q.Select(f => f).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ToString_SubqueryAfterTake()
        => Assert.Equal(
            "SELECT * FROM (SELECT * FROM Funcionario FETCH FIRST 2 ROWS ONLY) WHERE Idade < 30",
            Q.Take(2).Where(f => f.Idade).LessThan(30).ToString());
}
