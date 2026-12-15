using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MemQuery.Tests.Mutation;

// Comparadores personalizados, estouro e ordem de chegada nos agregadores (ADR 0026).
public class AggregatorEdgeCaseTests
{
    private static readonly IComparer<int> Inversa = Comparer<int>.Create((a, b) => b.CompareTo(a));

    private static Query<int> Numeros(params int[] valores) => valores.AsQuery();

    [Fact]
    public void Sums_AndAverage_Overflow()
    {
        Assert.Throws<OverflowException>(() => Numeros(int.MaxValue, 1).Aggregate(x => x, Aggregators.SumOrZero<int>()));
        Assert.Throws<OverflowException>(() => Numeros(int.MaxValue, 1).Aggregate(x => x, Aggregators.Average<int>()));
    }

    [Fact]
    public void StringAgg_WithoutOrder_KeepsArrivalOrder()
    {
        string?[] nomes = ["b", "a", "c"];
        Assert.Equal("b,a,c", nomes.AsQuery().Aggregate(x => x, Aggregators.StringAgg(",")));
        Assert.Equal("a,b,c", nomes.AsQuery().Aggregate(x => x, Aggregators.StringAgg(",", StringComparer.Ordinal)));
    }

    [Fact]
    public void BoolOr_KeepsAnEarlierTrue()
    {
        bool[] valores = [true, false];
        Assert.True(valores.AsQuery().Aggregate(x => x, Aggregators.BoolOr()));
        Assert.False(valores.AsQuery().Aggregate(x => x, Aggregators.BoolAnd()));
    }

    [Fact]
    public void Comparers_AreHonored()
    {
        Assert.Equal(1, Numeros(1, 2, 3).Aggregate(x => x, Aggregators.Max(Inversa)).Value);
        Assert.Equal(3, Numeros(1, 2, 3).Aggregate(x => x, Aggregators.Min(Inversa)).Value);
        Assert.Equal(3, Numeros(1, 2, 3).Aggregate(x => x, Aggregators.PercentileDisc(0, Inversa)).Value);
        Assert.Equal(3, Numeros(1, 3).Aggregate(x => x, Aggregators.Mode(Inversa)).Value);   // empate: o "menor" na ordem dada

        string[] textos = ["a", "A", "b"];
        Assert.Equal(2, textos.AsQuery().Aggregate(x => x, Aggregators.CountDistinct<string>(StringComparer.OrdinalIgnoreCase)));
        Assert.Equal(3, textos.AsQuery().Aggregate(x => x, Aggregators.CountDistinct<string>()));
    }
}
