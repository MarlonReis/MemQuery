using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class WhereTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static int[] Ids(Query<Funcionario> q) => [.. q.Select(f => f.Id)];

    [Fact]
    public void EqualTo_And_NotEqualTo_ExcludeNulls()
    {
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).EqualTo(5000m)));
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).NotEqualTo(5000m)));     // Carla (NULL) fica de fora
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).Not().EqualTo(5000m)));
    }

    [Fact]
    public void EqualToNull_IsNeverTrue()
    {
        Assert.Empty(Q.Where(f => f.Salario).EqualTo(null));
        Assert.Empty(Q.Where(f => f.Salario).NotEqualTo(null));
    }

    [Fact]
    public void Comparisons()
    {
        Assert.Equal([1, 4], Ids(Q.Where(f => f.Salario).GreaterThan(5000m)));
        Assert.Equal([1, 2, 4, 5], Ids(Q.Where(f => f.Salario).GreaterThanOrEqualTo(5000m)));
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Salario).LessThan(7000m)));
        Assert.Equal([2, 4, 5], Ids(Q.Where(f => f.Salario).LessThanOrEqualTo(7000m)));
        Assert.Empty(Q.Where(f => f.Salario).GreaterThan(null));
    }

    [Fact]
    public void Between_IsInclusive_And_ReversedBoundsMatchNothing()
    {
        Assert.Equal([2, 4, 5], Ids(Q.Where(f => f.Salario).Between(5000m, 7000m)));
        Assert.Empty(Q.Where(f => f.Salario).Between(7000m, 5000m));
        Assert.Equal([1], Ids(Q.Where(f => f.Salario).Not().Between(5000m, 7000m)));
        Assert.Empty(Q.Where(f => f.Salario).Between(null, 7000m));
    }

    [Fact]
    public void In_And_NotIn_WithNullInList()
    {
        Assert.Equal([1, 2, 5], Ids(Q.Where(f => f.Nome).In("Ana", "Bruno", "Diego", null)));
        Assert.Equal([3, 5], Ids(Q.Where(f => f.Nome).Not().In("Ana", "Bruno")));
        Assert.Empty(Q.Where(f => f.Nome).Not().In("Ana", null));           // NOT IN (..., NULL) nunca é TRUE
    }

    [Fact]
    public void In_MaterializesAtConstruction()
    {
        var nomes = new System.Collections.Generic.List<string?> { "Ana" };
        var q = Q.Where(f => f.Nome).In(nomes);
        nomes.Add("Bruno");
        Assert.Equal([1], Ids(q));
    }

    [Fact]
    public void IsNull_IncludesMissingPath()
    {
        Assert.Equal([3, 4], Ids(Q.Where(f => f.Departamento!.Nome).IsNull()));
        Assert.Equal([1, 2, 5], Ids(Q.Where(f => f.Departamento!.Nome).IsNotNull()));
        Assert.Equal([1, 2, 5], Ids(Q.Where(f => f.Departamento!.Nome).Not().IsNull()));
    }

    [Fact]
    public void DeepPath_NeverThrows()
        => Assert.Equal([1, 5], Ids(Q.Where(f => f.Departamento!.Gerente!.Nome).EqualTo("Ana")));

    [Fact]
    public void ColumnComparisons()
    {
        var q = new[] { (A: 1, B: 1), (A: 2, B: 1), (A: 0, B: 3) }.AsQuery();
        Assert.Single(q.Where(x => x.A).EqualToColumn(x => x.B));
        Assert.Equal(2, q.Where(x => x.A).NotEqualToColumn(x => x.B).Count());
        Assert.Single(q.Where(x => x.A).GreaterThanColumn(x => x.B));
        Assert.Single(q.Where(x => x.A).LessThanColumn(x => x.B));
    }

    [Fact]
    public void ColumnComparison_WithNull_IsNeverTrue()
    {
        var q = new[] { (A: (int?)null, B: (int?)1) }.AsQuery();
        Assert.Empty(q.Where(x => x.A).EqualToColumn(x => x.B));
        Assert.Empty(q.Where(x => x.A).NotEqualToColumn(x => x.B));
    }

    [Fact]
    public void AndOr_CombineLeftToRight()
    {
        Assert.Equal([5], Ids(Q.Where(f => f.Salario).EqualTo(5000m).And(f => f.Idade).LessThan(20)));
        Assert.Equal([1, 3], Ids(Q.Where(f => f.Idade).EqualTo(40).Or(f => f.Nome).EqualTo("Carla")));
    }

    [Fact]
    public void Groups()
    {
        var q = Q.Where(f => f.Idade).GreaterThan(20)
            .AndGroup(g => g.Where(f => f.Nome).EqualTo("Ana").Or(f => f.Nome).EqualTo("Bruno"));
        Assert.Equal([1, 2], Ids(q));

        var o = Q.Where(f => f.Idade).EqualTo(19)
            .OrGroup(g => g.Where(f => f.Idade).EqualTo(31).And(f => f.Salario).IsNotNull());
        Assert.Equal([4, 5], Ids(o));

        Assert.Equal(Ids(Q), Ids(Q.AndGroup(g => g)));
    }

    [Fact]
    public void Filter_IsAFreeCSharpPredicate()
        => Assert.Equal([1], Ids(Q.Filter(f => f.Telefones?.Count > 1)));

    [Fact]
    public void IsTrue_IsFalse()
    {
        Assert.Equal([2, 5], Ids(Q.Where(f => f.Idade < 30).IsTrue()));
        Assert.Equal([1, 3, 4], Ids(Q.Where(f => f.Idade < 30).IsFalse()));
    }

    [Fact]
    public void Exists_And_NotExists()
    {
        var vendas = Dados.Vendas;
        Assert.Equal([1, 2], Ids(Q.WhereExists(f => vendas.AsQuery().Where(v => v.FuncionarioId).EqualTo(f.Id))));
        Assert.Equal([3, 4, 5], Ids(Q.WhereNotExists(f => vendas.Where(v => v.FuncionarioId == f.Id))));
        Assert.Equal([1, 2, 5], Ids(Q.Where(f => f.Id).EqualTo(5).OrExists(f => vendas.Where(v => v.FuncionarioId == f.Id))));
    }

    [Fact]
    public void Exists_NullSubquery_ThrowsAtConstruction()
        => Assert.Throws<ArgumentNullException>(() => Q.WhereExists<int>(null!));

    [Fact]
    public void Query_IsImmutable()
    {
        var baseQuery = Q.Where(f => f.Idade).GreaterThan(20);
        var a = baseQuery.And(f => f.Nome).EqualTo("Ana");
        var b = baseQuery.And(f => f.Nome).EqualTo("Bruno");

        Assert.Equal([1, 2, 3, 4], Ids(baseQuery));
        Assert.Equal([1], Ids(a));
        Assert.Equal([2], Ids(b));
    }

    [Fact]
    public void Query_IsDeferred()
    {
        var lista = new System.Collections.Generic.List<Funcionario>(Dados.Funcionarios);
        var q = lista.AsQuery().Where(f => f.Idade).GreaterThan(30);
        lista.RemoveAt(0);
        Assert.Equal([3, 4], Ids(q));
    }

    [Fact]
    public void IsTrue_IsFalse_OnNullableBoolean_NullMatchesNeither()
    {
        bool?[] valores = [true, false, null];
        var q = valores.Select((v, i) => (Id: i, Ativo: v)).AsQuery();

        Assert.Equal([0], q.Where(r => r.Ativo).IsTrue().Select(r => r.Id).ToArray());
        Assert.Equal([1], q.Where(r => r.Ativo).IsFalse().Select(r => r.Id).ToArray());
        Assert.Equal([1, 2], q.Where(r => r.Ativo).Not().IsTrue().Select(r => r.Id).Order().ToArray());   // IS NOT TRUE
        Assert.Contains("IS TRUE", q.Where(r => r.Ativo).IsTrue().ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => ((ICondition<(int, bool?), bool?>)null!).IsTrue());
        Assert.Throws<ArgumentNullException>(() => ((ICondition<(int, bool?), bool?>)null!).IsFalse());
    }

    [Fact]
    public void IsTrue_OnForeignConditionImplementation_FallsBackToSatisfies()
    {
        bool?[] valores = [true, false, null];
        var q = valores.AsQuery();
        var externa = new CondicaoExterna(q.Where(v => v));

        Assert.Equal([true], externa.IsTrue().ToArray());
        Assert.Equal([false], externa.IsFalse().ToArray());
    }

    /// <summary>Implementação de terceiros de <see cref="ICondition{T, TProp}"/>, sem o teste booleano interno.</summary>
    private sealed class CondicaoExterna(ICondition<bool?, bool?> inner) : ICondition<bool?, bool?>
    {
        public FluentQueryOptions Options => inner.Options;

        public Query<bool?> Satisfies(IValueOperator<bool?> op) => inner.Satisfies(op);

        public Query<bool?> Satisfies(Func<bool?, bool> test) => inner.Satisfies(test);
    }
}
