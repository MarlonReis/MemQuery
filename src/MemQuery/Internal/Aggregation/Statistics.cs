using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

/// <summary>Cálculos estatísticos das agregações (variância de Welford, percentis, moda).</summary>
internal static class Statistics
{
    /// <summary>Estado de Welford: numericamente estável, uma passada.</summary>
    internal readonly record struct Moments(long Count, double Mean, double M2)
    {
        public Moments Add(double x)
        {
            var count = Count + 1;
            var delta = x - Mean;
            var mean = Mean + (delta / count);
            return new(count, mean, M2 + (delta * (x - mean)));
        }

        public double? Variance(bool sample)
            => sample ? (Count > 1 ? M2 / (Count - 1) : null) : (Count > 0 ? M2 / Count : null);
    }

    public static double? PercentileCont<TNumber>(List<TNumber> values, double fraction) where TNumber : INumber<TNumber>
    {
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Select(v => double.CreateChecked(v)).Order().ToArray();
        var position = fraction * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + ((sorted[upper] - sorted[lower]) * (position - lower));
    }

    public static Maybe<TValue> PercentileDisc<TValue>(List<TValue> values, double fraction, IComparer<TValue> comparer)
    {
        if (values.Count == 0)
        {
            return Maybe<TValue>.None;
        }

        var sorted = values.Order(comparer).ToArray();

        // Primeiro valor cuja distribuição acumulada (posição / n) alcança a fração.
        var index = Math.Max((int)Math.Ceiling(fraction * sorted.Length) - 1, 0);
        return Maybe<TValue>.Some(sorted[index]);
    }

    public static Maybe<TValue> Mode<TValue>(List<TValue> values, IEqualityComparer<TValue> equality, IComparer<TValue> order)
    {
        if (values.Count == 0)
        {
            return Maybe<TValue>.None;
        }

        // Empate: o menor valor, para o resultado ser determinístico.
        var ranked = values.GroupBy(v => v, equality)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, order);

        // Stryker disable once Linq : a lista não está vazia (verificado acima), então First e FirstOrDefault dão o mesmo grupo.
        var best = ranked.First();
        return Maybe<TValue>.Some(best.Key);
    }
}
