using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 3b: agregações novas, FILTER, DISTINCT e GROUPING SETS/ROLLUP/CUBE.
public class AggregatesAndGroupingSetsTests
{
    private static Query<Funcionario> Q => Dados.Funcionarios.AsQuery();

    private static readonly int[] Numeros = [2, 4, 4, 4, 5, 5, 7, 9];

    private static TResult Agg<TResult>(IAggregator<int, TResult> aggregator, IEnumerable<int>? values = null)
        => (values ?? Numeros).AsQuery().Aggregate(x => x, aggregator);

    [Fact]
    public void Statistics_MatchKnownValues()
    {
        // Conjunto clássico: média 5, variância populacional 4, desvio 2.
        Assert.Equal(4.0, Agg(Aggregators.VariancePopulation<int>()));
        Assert.Equal(2.0, Agg(Aggregators.StdDevPopulation<int>()));
        Assert.Equal(32.0 / 7, Agg(Aggregators.VarianceSample<int>())!.Value, 12);
        Assert.Equal(Math.Sqrt(32.0 / 7), Agg(Aggregators.StdDevSample<int>())!.Value, 12);
        Assert.Null(Agg(Aggregators.VarianceSample<int>(), [1]));                    // n − 1 = 0
        Assert.Equal(0.0, Agg(Aggregators.VariancePopulation<int>(), [1]));
        Assert.Null(Agg(Aggregators.StdDevPopulation<int>(), []));
        Assert.Null(Agg(Aggregators.StdDevSample<int>(), [3]));

        Assert.Equal(4.5, Agg(Aggregators.Median<int>()));
        Assert.Equal(5.0, Agg(Aggregators.Median<int>(), [9, 1, 5]));
        Assert.Null(Agg(Aggregators.Median<int>(), []));
        Assert.Equal(2.0, Agg(Aggregators.PercentileCont<int>(0)));
        Assert.Equal(9.0, Agg(Aggregators.PercentileCont<int>(1)));
        Assert.Equal(4.0, Agg(Aggregators.PercentileCont<int>(0.25)));              // posição 1,75 entre 4 e 4
        Assert.Equal(6.2, Agg(Aggregators.PercentileCont<int>(0.8))!.Value, 12);     // posição 5,6 entre 5 e 7
        Assert.Equal(4, Agg(Aggregators.PercentileDisc<int>(0.5)).Value);
        Assert.Equal(2, Agg(Aggregators.PercentileDisc<int>(0)).Value);
        Assert.Equal(9, Agg(Aggregators.PercentileDisc<int>(1)).Value);
        Assert.Equal(7, Agg(Aggregators.PercentileDisc<int>(0.8)).Value);
        Assert.True(Agg(Aggregators.PercentileDisc<int>(0.5), []).IsMissing);
        Assert.Throws<ArgumentOutOfRangeException>(() => Aggregators.PercentileCont<int>(1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Aggregators.PercentileDisc<int>(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Aggregators.PercentileCont<int>(double.NaN));

        Assert.Equal(4, Agg(Aggregators.Mode<int>()).Value);
        Assert.Equal(1, Agg(Aggregators.Mode<int>(), [3, 1, 3, 1]).Value);          // empate: o menor
        Assert.True(Agg(Aggregators.Mode<int>(), []).IsMissing);
    }

    [Fact]
    public void Collections_Booleans_Bits_AndCounts()
    {
        var nomes = Q.Aggregate(f => f.Nome, Aggregators.StringAgg(", "));
        Assert.Equal("Ana, Bruno, Carla, Diego", nomes);                           // NULL é ignorado
        Assert.Equal("Diego, Carla, Bruno, Ana", Q.Aggregate(f => f.Nome, Aggregators.StringAgg(", ", Comparer<string?>.Create((a, b) => string.CompareOrdinal(b, a)))));
        Assert.Null(Q.Where(f => f.Id).EqualTo(99).Aggregate(f => f.Nome, Aggregators.StringAgg(",")));
        Assert.Throws<ArgumentNullException>(() => Aggregators.StringAgg(null!));

        Assert.Equal([10000m, 5000m, 7000m, 5000m], Q.Aggregate(f => f.Salario, Aggregators.ArrayAgg<decimal?>())!);
        Assert.Null(Agg(Aggregators.ArrayAgg<int>(), []));

        var flags = new[] { true, false, true }.AsQuery();
        Assert.False(flags.Aggregate(x => x, Aggregators.BoolAnd()));
        Assert.True(flags.Aggregate(x => x, Aggregators.BoolOr()));
        Assert.True(new[] { true }.AsQuery().Aggregate(x => x, Aggregators.BoolAnd()));
        Assert.False(new[] { false }.AsQuery().Aggregate(x => x, Aggregators.BoolOr()));
        Assert.Null(Array.Empty<bool>().AsQuery().Aggregate(x => x, Aggregators.BoolAnd()));
        Assert.Null(Array.Empty<bool>().AsQuery().Aggregate(x => x, Aggregators.BoolOr()));

        Assert.Equal(0b0100, Agg(Aggregators.BitAnd<int>(), [0b0110, 0b1100]));
        Assert.Equal(0b1110, Agg(Aggregators.BitOr<int>(), [0b0110, 0b1100]));
        Assert.Equal(0b1010, Agg(Aggregators.BitXor<int>(), [0b0110, 0b1100]));
        Assert.Null(Agg(Aggregators.BitAnd<int>(), []));
        Assert.Null(Agg(Aggregators.BitOr<int>(), []));
        Assert.Null(Agg(Aggregators.BitXor<int>(), []));

        Assert.Equal(5, Q.Aggregate(Aggregators.CountRows<Funcionario>()));
        Assert.Equal("Bruno", Q.Where(f => f.Id).GreaterThan(1).Aggregate(f => f.Nome, Aggregators.AnyValue<string?>()).Value);
        Assert.True(Q.Where(f => f.Id).EqualTo(99).Aggregate(f => f.Nome, Aggregators.AnyValue<string?>()).IsMissing);
    }

    [Fact]
    public void FilterAndDistinct()
    {
        Assert.Equal(17000m, Q.Aggregate(f => f.Salario, Aggregators.Sum<decimal>().Filter(s => s > 6000m)));
        Assert.Null(Q.Aggregate(f => f.Salario, Aggregators.Sum<decimal>().Filter(s => s > 99999m)));
        Assert.Equal(22000m, Q.Aggregate(f => f.Salario, Aggregators.Sum<decimal>().Distinct()));
        Assert.Equal(3, Q.Aggregate(f => f.Salario, Aggregators.Count<decimal>().Distinct()));
        Assert.Equal(1, Q.Aggregate(f => f.Nome, Aggregators.Count<string?>().Distinct(StringComparer.OrdinalIgnoreCase).Filter(n => n!.Length <= 3)));

        Assert.Equal(2, new[] { "a", "A", "b" }.AsQuery().Aggregate(x => x, Aggregators.Count<string>().Distinct(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(3, new[] { "a", "A", "b" }.AsQuery().Aggregate(x => x, Aggregators.Count<string>().Distinct()));

        // FILTER por outra coluna da linha, com lógica de três valores e independente do WHERE da consulta.
        Assert.Equal(15000m, Q.Aggregate(f => f.Salario, Aggregators.Sum<decimal>(), w => w.Where(f => f.Departamento!.Nome).EqualTo("TI")));
        var comOr = Q.Where(f => f.Id).EqualTo(1).Or(f => f.Id).EqualTo(2);
        Assert.Equal(10000m, comOr.Aggregate(f => f.Salario, Aggregators.Sum<decimal>(), w => w.Where(f => f.Idade).GreaterThan(30)));
        Assert.Throws<ArgumentNullException>(() => Q.Aggregate(f => f.Salario, Aggregators.Sum<decimal>(), null!));
        Assert.Throws<ArgumentNullException>(() => Aggregators.Sum<decimal>().Filter(null!));
        Assert.Throws<ArgumentNullException>(() => AggregatorExtensions.Distinct<int, int>(null!));
    }

    [Fact]
    public void AggregateWith_WorksInsideGroups()
    {
        var porDepartamento = Q.GroupBy(f => f.Departamento?.Nome)
            .Select(g => (Departamento: g.Key, Nomes: g.AggregateWith(f => f.Nome, Aggregators.StringAgg("+")), Mediana: g.AggregateWith(f => f.Salario, Aggregators.Median<decimal>())))
            .ToList();

        Assert.Equal(("TI", "Ana+Diego", (double?)7500.0), porDepartamento[0]);
        Assert.Equal(("RH", "Bruno", (double?)5000.0), porDepartamento[1]);
        Assert.Equal(((string?)null, "Carla", (double?)7000.0), porDepartamento[2]);        // Carla (NULL) e o 4 (sem nome)
        Assert.Throws<ArgumentNullException>(() => Dados.Funcionarios.AggregateWith(f => f.Nome, (IAggregator<string?, int>)null!));
        Assert.Throws<ArgumentNullException>(() => Dados.Funcionarios.AggregateWith<Funcionario, decimal, decimal?>(null!, Aggregators.Sum<decimal>()));
    }

    private static readonly Venda[] Vendas =
    [
        new(1, 1, 100m, 2023), new(2, 1, 250m, 2024), new(3, 2, 80m, 2024), new(4, null, 999m, 2024), new(5, 2, 10m, 2023),
    ];

    [Fact]
    public void Rollup_ProducesSubtotalsAndGrandTotal()
    {
        var linhas = Vendas.AsQuery().Rollup(v => v.Ano, v => v.FuncionarioId)
            .Select(g => (Ano: Show(g.Key1), Func: Show(g.Key2), g.GroupingId, Total: g.Rows.Sum(v => v.Valor)))
            .ToList();

        Assert.Equal(
            [
                ("2023", "1", 0, 100m), ("2024", "1", 0, 250m), ("2024", "2", 0, 80m), ("2024", "NULL", 0, 999m), ("2023", "2", 0, 10m),
                ("2023", "*", 1, 110m), ("2024", "*", 1, 1329m),
                ("*", "*", 3, 1439m),
            ],
            linhas);
    }

    [Fact]
    public void Cube_And_GroupingSets()
    {
        var cubo = Vendas.AsQuery().Cube(v => v.Ano, v => v.FuncionarioId).ToList();
        Assert.Equal([0, 1, 2, 3], cubo.Select(g => g.GroupingId).Distinct());
        Assert.Equal(5 + 2 + 3 + 1, cubo.Count);
        Assert.All(cubo.Where(g => g.GroupingId == 2), g => Assert.True(g.Key1.IsMissing && !g.Key2.IsMissing));
        Assert.True(cubo.Single(g => g.GroupingId == 2 && g.Key2.IsNull).Rows.Single().Id == 4);   // grupo dos NULL ≠ subtotal

        var conjuntos = Vendas.AsQuery().GroupingSets(v => v.Ano, v => v.FuncionarioId, (true, false), (false, true), (false, false)).ToList();
        Assert.Equal([1, 1, 2, 2, 2, 3], conjuntos.Select(g => g.GroupingId));
        Assert.Throws<ArgumentException>(() => Vendas.AsQuery().GroupingSets(v => v.Ano, v => v.FuncionarioId));
        Assert.Throws<ArgumentNullException>(() => Vendas.AsQuery().GroupingSets<int, int?>(v => v.Ano, v => v.FuncionarioId, null!));

        var um = Vendas.AsQuery().Rollup(v => v.Ano).ToList();
        Assert.Equal([("2023", 0), ("2024", 0), ("*", 1)], um.Select(g => (Show(g.Key1), g.GroupingId)));
        Assert.Throws<ArgumentNullException>(() => Vendas.AsQuery().Rollup<int>(null!));
    }

    [Fact]
    public void ThreeKeyVariants()
    {
        var q = Vendas.AsQuery();
        var rollup = q.Rollup(v => v.Ano, v => v.FuncionarioId, v => v.Valor > 50m).ToList();
        Assert.Equal([0, 1, 3, 7], rollup.Select(g => g.GroupingId).Distinct());
        Assert.Equal(1439m, rollup.Single(g => g.GroupingId == 7).Rows.Sum(v => v.Valor));
        Assert.True(rollup[0].Key3.HasValue);

        var cubo = q.Cube(v => v.Ano, v => v.FuncionarioId, v => v.Valor > 50m).ToList();
        Assert.Equal(8, cubo.Select(g => g.GroupingId).Distinct().Count());

        var sets = q.GroupingSets(v => v.Ano, v => v.FuncionarioId, v => v.Valor > 50m, (false, false, true)).ToList();
        Assert.Equal([6, 6], sets.Select(g => g.GroupingId));
        Assert.Equal([true, false], sets.Select(g => g.Key3.Value));
        Assert.Throws<ArgumentNullException>(() => q.GroupingSets<int, int?, bool>(v => v.Ano, v => v.FuncionarioId, v => true, null!));
        Assert.Throws<ArgumentNullException>(() => q.Cube<int, int, int>(v => 1, v => 2, null!));
    }

    private static string Show<TKey>(Maybe<TKey> key) => key.IsMissing ? "*" : key.IsNull ? "NULL" : key.Value!.ToString()!;
}
