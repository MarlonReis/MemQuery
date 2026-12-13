using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Aggregation;

/// <summary>AGGREGATE BY (ADR 0034): GROUP BY com uma agregação, um acumulador por grupo, semântica do SQL.</summary>
public class AggregateByTests
{
    private sealed record Venda(string? Loja, decimal? Valor, int Itens);

    private static readonly Venda[] Vendas =
    [
        new("Sul", 10m, 1),
        new("Norte", null, 2),
        new(null, 5m, 3),
        new("Sul", 2.5m, 4),
        new("Norte", null, 5),
        new(null, 1m, 6),
    ];

    [Fact]
    public void SomaPorChave_NaOrdemDaPrimeiraAparicao_ComNulosComoNoSql()
    {
        var totais = Query.From(Vendas).AggregateBy(v => v.Loja, v => v.Valor, Aggregators.Sum<decimal>()).ToList();

        // GROUP BY Loja: a chave nula é um grupo; SUM só de NULL é NULL, mas o grupo aparece.
        Assert.Equal([new("Sul", 12.5m), new("Norte", null), new(null, 6m)], totais);
    }

    [Fact]
    public void ColunaNaoAnulavel_ComAgregadoDoUsuario()
    {
        var produto = Query.From(Vendas).AggregateBy(v => v.Loja is null, v => v.Itens, new MergeableAccumulatorTests.Produto()).ToList();

        Assert.Equal([new(false, 40L), new(true, 18L)], produto);
    }

    [Fact]
    public void MesmoResultadoQueGroupBy()
    {
        var porAggregateBy = Query.From(Vendas).AggregateBy(v => v.Itens % 2, v => v.Valor, Aggregators.Count<decimal>()).ToList();
        var porGroupBy = Vendas.GroupBy(v => v.Itens % 2).Select(g => new KeyValuePair<int, int>(g.Key, g.Count(v => v.Valor is not null))).ToList();

        Assert.Equal(porGroupBy, porAggregateBy);
    }

    [Fact]
    public void EAdiada_ERepeteSobreUmaColecao()
    {
        var vendas = new List<Venda> { new("Sul", 1m, 1) };
        var consulta = Query.From(vendas).Where(v => v.Itens).GreaterThan(0).AggregateBy(v => v.Loja, v => v.Valor, Aggregators.Sum<decimal>());

        vendas.Add(new("Sul", 2m, 2));

        Assert.Equal([new("Sul", 3m)], consulta.ToList());
        Assert.Equal([new("Sul", 3m)], consulta.ToList());
        Assert.Equal("SELECT * FROM (AGGREGATE BY SELECT * FROM Venda WHERE Itens > 0)", consulta.ToString());
    }

    [Fact]
    public void Argumentos()
    {
        var q = Query.From(Vendas);

        Assert.Throws<ArgumentNullException>("keySelector", () => q.AggregateBy<string?, int, int>(null!, v => v.Itens, Aggregators.Count<int>()));
        Assert.Throws<ArgumentNullException>("aggregator", () => q.AggregateBy<string?, int, int>(v => v.Loja, v => v.Itens, null!));
        Assert.Throws<ArgumentNullException>("aggregator", () => q.AggregateBy<string?, decimal, decimal?>(v => v.Loja, v => v.Valor, null!));
    }
}
