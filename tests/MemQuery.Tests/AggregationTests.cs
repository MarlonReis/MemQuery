using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

public class AggregationTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    [Fact]
    public void Sum_IgnoresNulls_AndResolvesNullableOverload()
    {
        Assert.Equal(27000m, Q.Sum(f => f.Salario));
        Assert.Equal(146, Q.Sum(f => f.Idade));
        Assert.Null(Q.Where(f => f.Id).EqualTo(99).Sum(f => f.Salario));            // SUM de conjunto vazio é NULL
        Assert.Null(Q.Where(f => f.Id).EqualTo(99).Sum(f => f.Idade));
        Assert.Equal(0m, Q.Where(f => f.Id).EqualTo(99).SumOrZero(f => f.Salario));
        Assert.Equal(0, Q.Where(f => f.Id).EqualTo(99).SumOrZero(f => f.Idade));
        Assert.Equal(27000m, Q.SumOrZero(f => f.Salario));
    }

    [Fact]
    public void Average_KeepsColumnType_AndNullWhenEmpty()
    {
        Assert.Equal(6750m, Q.Average(f => f.Salario));
        Assert.Equal(29, Q.Average(f => f.Idade));                     // 146 / 5 = 29 (divisão inteira, como no T-SQL)
        Assert.Equal(29.2, Q.AverageAsDouble(f => f.Idade));
        Assert.Equal(6750.0, Q.AverageAsDouble(f => f.Salario));
        Assert.Null(Q.Where(f => f.Id).EqualTo(99).Average(f => f.Salario));
        Assert.Null(Q.Where(f => f.Id).EqualTo(99).AverageAsDouble(f => f.Idade));
    }

    [Fact]
    public void Sum_OverflowThrows_InsteadOfWrapping()
    {
        var q = new[] { int.MaxValue, 1 }.AsQuery();
        Assert.Throws<OverflowException>(() => q.Sum(x => x));
    }

    [Fact]
    public void MinMax_IgnoreNulls_AndDeepPaths()
    {
        Assert.Equal(5000m, Q.Min(f => f.Salario).Value);
        Assert.Equal(10000m, Q.Max(f => f.Salario).Value);
        Assert.Equal("TI", Q.Max(f => f.Departamento!.Nome).Value);
        Assert.Equal("RH", Q.Min(f => f.Departamento!.Nome).Value);
        Assert.False(Q.Where(f => f.Id).EqualTo(99).Min(f => f.Idade).HasValue);
    }

    [Fact]
    public void Counts()
    {
        Assert.Equal(4, Q.CountNotNull(f => f.Salario));
        Assert.Equal(3, Q.CountDistinct(f => f.Salario));
        Assert.Equal(2, Q.CountDistinct(f => f.Departamento!.Nome));
        Assert.Equal(5, Q.Count());
    }

    [Fact]
    public void Coalesce()
    {
        var carla = Dados.Funcionarios[2];
        var r = Query.Coalesce(carla, f => f.Departamento!.Nome, f => f.Nome);
        Assert.Equal("Carla", r.Value);
        Assert.False(Query.Coalesce(carla, f => f.Departamento!.Nome).HasValue);
    }
}
