using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace MemQuery.Benchmarks;

/// <summary>
/// Cada par compara a mesma consulta em LINQ (linha de base) e no MemQuery. O orçamento em
/// <c>budget.json</c> limita a razão MemQuery/LINQ de cada par.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class Consultas
{
    private IReadOnlyList<Linha> _linhas = [];
    private IReadOnlyList<Depto> _departamentos = [];

    /// <summary>Número de linhas.</summary>
    [Params(10_000)]
    public int N { get; set; }

    /// <summary>Gera os dados uma vez por configuração.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _linhas = Dados.Linhas(N);
        _departamentos = Dados.Departamentos();
    }

    /// <summary>WHERE salario &gt; 10000 em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("Where")]
    public int WhereLinq() => _linhas.Count(l => l.Salario > 10000m);

    /// <summary>WHERE salario &gt; 10000 no MemQuery.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("Where")]
    public int WhereFluentQuery() => _linhas.AsQuery().Where(l => l.Salario).GreaterThan(10000m).Count();

    /// <summary>WHERE com AND/OR em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("AndOr")]
    public int AndOrLinq() => _linhas.Count(l => (l.Departamento == 3 && l.Salario > 5000m) || l.Nome == "Nome7");

    /// <summary>WHERE com AND/OR no MemQuery.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("AndOr")]
    public int AndOrFluentQuery() => _linhas.AsQuery()
        .Where(l => l.Departamento).EqualTo(3).And(l => l.Salario).GreaterThan(5000m)
        .Or(l => l.Nome).EqualTo("Nome7")
        .Count();

    /// <summary>ORDER BY + FETCH FIRST em LINQ.</summary>
    /// <returns>Soma dos ids.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("OrderByTake")]
    public int OrderByTakeLinq() => _linhas.OrderByDescending(l => l.Salario).Take(100).Sum(l => l.Id);

    /// <summary>ORDER BY + FETCH FIRST no MemQuery.</summary>
    /// <returns>Soma dos ids.</returns>
    [Benchmark, BenchmarkCategory("OrderByTake")]
    public int OrderByTakeFluentQuery() => _linhas.AsQuery().OrderByDescending(l => l.Salario, NullOrdering.Last).Take(100).Sum(l => l.Id) ?? 0;

    /// <summary>JOIN em LINQ.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("Join")]
    public int JoinLinq() => _linhas.Join(_departamentos, l => l.Departamento, d => d.Id, (l, d) => d.Nome).Count();

    /// <summary>JOIN no MemQuery.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("Join")]
    public int JoinFluentQuery() => _linhas.AsQuery().InnerJoin(_departamentos, l => l.Departamento, d => d.Id, (l, d) => d.Nome).Count();

    /// <summary>GROUP BY + SUM em LINQ.</summary>
    /// <returns>Número de grupos.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("GroupBy")]
    public int GroupByLinq() => _linhas.GroupBy(l => l.Departamento).Select(g => g.Sum(l => l.Salario)).Count();

    /// <summary>GROUP BY + SUM no MemQuery.</summary>
    /// <returns>Número de grupos.</returns>
    [Benchmark, BenchmarkCategory("GroupBy")]
    public int GroupByFluentQuery() => _linhas.AsQuery().GroupBy(l => l.Departamento).Select(g => g.Sum(l => l.Salario)).Count();

    /// <summary>ROW_NUMBER por departamento em LINQ.</summary>
    /// <returns>Soma das posições.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("RowNumber")]
    public int RowNumberLinq() => _linhas
        .GroupBy(l => l.Departamento)
        .SelectMany(g => g.OrderBy(l => l.Id).Select((l, i) => i + 1))
        .Sum();

    /// <summary>ROW_NUMBER por departamento no MemQuery.</summary>
    /// <returns>Soma das posições.</returns>
    [Benchmark, BenchmarkCategory("RowNumber")]
    public int RowNumberFluentQuery() => _linhas.AsQuery()
        .WithRowNumber(l => l.Id, partitionBy: l => l.Departamento)
        .Sum(r => r.RowNumber) ?? 0;
}
