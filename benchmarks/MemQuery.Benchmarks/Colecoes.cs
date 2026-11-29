using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace MemQuery.Benchmarks;

/// <summary>
/// Materialização em coleções (ADR 0019): o método do LINQ ou da BCL (linha de base) contra o equivalente do
/// MemQuery sobre a mesma consulta. O orçamento em <c>budget.json</c> limita a razão de cada par.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class Colecoes
{
    private IReadOnlyList<Linha> _linhas = [];

    /// <summary>Número de linhas.</summary>
    [Params(10_000)]
    public int N { get; set; }

    /// <summary>Gera os dados uma vez por configuração.</summary>
    [GlobalSetup]
    public void Setup() => _linhas = Dados.Linhas(N);

    /// <summary>Departamentos distintos com <c>ToHashSet</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("ToSet")]
    public int ToSetLinq() => _linhas.Select(l => l.Departamento).ToHashSet().Count;

    /// <summary>Departamentos distintos com <c>ToSet</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("ToSet")]
    public int ToSetFluentQuery() => _linhas.AsQuery().Select(l => l.Departamento).ToSet().Count;

    /// <summary>Índice por id com <c>ToDictionary</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("ToMap")]
    public int ToMapLinq() => _linhas.ToDictionary(l => l.Id).Count;

    /// <summary>Índice por id com <c>ToMap</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("ToMap")]
    public int ToMapFluentQuery() => _linhas.AsQuery().ToMap(l => l.Id).Count;

    /// <summary>Índice congelado por id com <c>ToFrozenDictionary</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark(Baseline = true), BenchmarkCategory("ToFrozenMap")]
    public int ToFrozenMapBcl() => _linhas.ToFrozenDictionary(l => l.Id).Count;

    /// <summary>Índice congelado por id com <c>ToFrozenMap</c>.</summary>
    /// <returns>Quantidade.</returns>
    [Benchmark, BenchmarkCategory("ToFrozenMap")]
    public int ToFrozenMapFluentQuery() => _linhas.AsQuery().ToFrozenMap(l => l.Id).Count;

    /// <summary>Os pares que o modo <c>--budget</c> confere antes de medir.</summary>
    /// <returns>Nome, resultado da linha de base e do MemQuery.</returns>
    public IEnumerable<(string Nome, int Base, int MemQuery)> Pares() =>
    [
        ("ToSet", ToSetLinq(), ToSetFluentQuery()),
        ("ToMap", ToMapLinq(), ToMapFluentQuery()),
        ("ToFrozenMap", ToFrozenMapBcl(), ToFrozenMapFluentQuery()),
    ];
}
