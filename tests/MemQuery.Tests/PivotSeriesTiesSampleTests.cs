using System;
using System.Linq;
using Xunit;

namespace MemQuery.Tests;

// Fase 3e: PIVOT/UNPIVOT, GENERATE_SERIES, WITH TIES e TABLESAMPLE.
public class PivotSeriesTiesSampleTests
{
    private sealed record Venda(string Loja, int Ano, decimal? Valor);

    private sealed record Trimestre(string Loja, int? T1, int? T2);

    private static readonly Venda[] Vendas =
    [
        new("A", 2023, 10m), new("A", 2024, 20m), new("B", 2023, 5m), new("A", 2024, 1m), new("B", 2025, null), new("C", 2022, 7m),
    ];

    [Fact]
    public void Pivot_WithDiscoveredColumns()
    {
        var linhas = Vendas.AsQuery().Pivot(v => v.Loja, v => v.Ano, v => v.Valor, Aggregators.ArrayAgg<decimal?>()).ToList();
        Assert.Equal(["A", "B", "C"], linhas.Select(l => l.Key));
        Assert.Equal([2023, 2024, 2025, 2022], linhas[0].Values.Keys);
        Assert.Equal([20m, 1m], linhas[0][2024]!);
        Assert.Null(linhas[1][2025]);                     // valor nulo não chega à agregação
        Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => linhas[0][1999]);
    }

    [Fact]
    public void Pivot_WithFixedColumns_IgnoresOthersAndFillsEmptyCells()
    {
        var linhas = Vendas.AsQuery().Pivot(v => v.Loja, v => v.Ano, v => v.Valor ?? 0m, Aggregators.SumOrZero<decimal>(), [2024, 2023, 2024]).ToList();
        Assert.Equal([2024, 2023], linhas[0].Values.Keys);
        Assert.Equal((21m, 10m), (linhas[0][2024], linhas[0][2023]));
        Assert.Equal((0m, 5m), (linhas[1][2024], linhas[1][2023]));
        Assert.Equal((0m, 0m), (linhas[2][2024], linhas[2][2023]));       // C só tem 2022, fora da lista

        var semColuna = new[] { ("x", (string?)null, 1), ("x", "a", 2) }.AsQuery().Pivot(r => r.Item1, r => r.Item2, r => r.Item3, Aggregators.Sum<int>()).Single();
        Assert.Equal(["a"], semColuna.Values.Keys);       // coluna nula é ignorada
        Assert.Throws<ArgumentNullException>(() => Vendas.AsQuery().Pivot<string, int, decimal?, int>(null!, v => v.Ano, v => v.Valor, Aggregators.Count<decimal?>()));
    }

    [Fact]
    public void Unpivot_TurnsColumnsIntoRows()
    {
        var q = new[] { new Trimestre("A", 1, null), new Trimestre("B", 3, 4) }.AsQuery();
        Assert.Equal([("A", "T1", 1), ("B", "T1", 3), ("B", "T2", 4)], q.Unpivot(("T1", t => t.T1), ("T2", t => t.T2)).Select(x => (x.Item.Loja, x.Column, x.Value!.Value)).ToArray());
        Assert.Equal(4, q.Unpivot(true, ("T1", t => t.T1), ("T2", t => t.T2)).Count());
        Assert.Throws<ArgumentException>(() => q.Unpivot<int?>());
        Assert.Throws<ArgumentNullException>(() => q.Unpivot<int?>(null!));
    }

    [Fact]
    public void GenerateSeries()
    {
        Assert.Equal([1, 4, 7, 10], Query.GenerateSeries(1, 10, 3).ToArray());
        Assert.Equal([1, 4, 7], Query.GenerateSeries(1, 9, 3).ToArray());
        Assert.Equal([5, 4, 3], Query.GenerateSeries(5, 3, -1).ToArray());
        Assert.Equal([1, 2, 3], Query.GenerateSeries(1, 3).ToArray());
        Assert.Empty(Query.GenerateSeries(1, 3, -1));
        Assert.Empty(Query.GenerateSeries(3, 1));
        Assert.Equal([0.0, 0.5, 1.0], Query.GenerateSeries(0.0, 1.0, 0.5).ToArray());
        Assert.Equal([(byte)250, (byte)252, (byte)254], Query.GenerateSeries<byte>(250, 255, 2).ToArray());      // para antes do estouro
        Assert.Equal([int.MaxValue - 1, int.MaxValue], Query.GenerateSeries(int.MaxValue - 1, int.MaxValue).ToArray());
        Assert.Equal([1e16], Query.GenerateSeries(1e16, 2e16, 1.0).Take(5).ToArray());                        // passo pequeno demais para o double
        Assert.Throws<ArgumentException>(() => Query.GenerateSeries(1, 3, 0));
        Assert.Contains("GENERATE_SERIES(1, 10, 3)", Query.GenerateSeries(1, 10, 3).ToString(), StringComparison.Ordinal);

        var d = new DateTime(2024, 2, 27, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal([d, d.AddDays(1), d.AddDays(2)], Query.GenerateSeries(d, d.AddDays(2), TimeSpan.FromDays(1)).ToArray());
        Assert.Equal([d.AddDays(2), d.AddDays(1), d], Query.GenerateSeries(d.AddDays(2), d, TimeSpan.FromDays(-1)).ToArray());
        Assert.Single(Query.GenerateSeries(DateTime.MaxValue, DateTime.MaxValue, TimeSpan.FromDays(1)));
        Assert.Single(Query.GenerateSeries(DateTime.MinValue, DateTime.MinValue, TimeSpan.FromDays(-1)));
        Assert.Throws<ArgumentException>(() => Query.GenerateSeries(d, d, TimeSpan.Zero));
    }

    [Fact]
    public void TakeWithTies_IncludesPeersOfTheLastRow()
    {
        var notas = new[] { ("Ana", 9), ("Bia", 10), ("Caio", 8), ("Duda", 9), ("Eva", 7) }.AsQuery();
        Assert.Equal(["Bia", "Ana", "Duda"], notas.OrderByDescending(n => n.Item2).TakeWithTies(2).Select(n => n.Item1).ToArray());
        Assert.Equal(["Bia"], notas.OrderByDescending(n => n.Item2).TakeWithTies(1).Select(n => n.Item1).ToArray());
        Assert.Equal(["Bia", "Ana"], notas.OrderByDescending(n => n.Item2).ThenBy(n => n.Item1).TakeWithTies(2).Select(n => n.Item1).ToArray());
        Assert.Equal(["Ana", "Duda"], notas.OrderByDescending(n => n.Item2).Skip(1).TakeWithTies(1).Select(n => n.Item1).ToArray());
        Assert.Equal(5, notas.OrderBy(n => n.Item2).TakeWithTies(99).Count());
        Assert.Empty(notas.OrderBy(n => n.Item2).TakeWithTies(0));
        Assert.Equal(["Ana", "Duda"], notas.OrderByDescending(n => n.Item2).Take(3).Skip(1).OrderBy(n => n.Item1).TakeWithTies(2).Select(n => n.Item1).ToArray());
        Assert.Throws<InvalidOperationException>(() => notas.TakeWithTies(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => notas.OrderBy(n => n.Item2).TakeWithTies(-1));
        Assert.Contains("WITH TIES", notas.OrderBy(n => n.Item2).TakeWithTies(2).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Sample_IsBernoulli_AndRepeatableWithSeed()
    {
        var q = Enumerable.Range(1, 10_000).AsQuery();
        var a = q.Sample(10, seed: 42).ToArray();
        Assert.Equal(a, q.Sample(10, seed: 42).ToArray());
        Assert.InRange(a.Length, 800, 1200);
        Assert.Empty(q.Sample(0));
        Assert.Equal(10_000, q.Sample(100).Count());
        Assert.InRange(q.Sample(50).Count(), 4500, 5500);
        Assert.Throws<ArgumentOutOfRangeException>(() => q.Sample(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.Sample(double.NaN));
        Assert.Contains("TABLESAMPLE BERNOULLI (10) REPEATABLE (42)", q.Sample(10, 42).ToString(), StringComparison.Ordinal);
    }
}
