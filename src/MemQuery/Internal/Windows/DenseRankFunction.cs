using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Windows;

internal sealed class DenseRankFunction<T> : IWindowFunction<T, int>
{
    public static DenseRankFunction<T> Instance { get; } = new();

    public IReadOnlyList<int> Compute(WindowPartition<T> partition)
    {
        var values = new int[partition.Count];
        var rank = 1;
        for (var p = 0; p < values.Length; p++)
        {
            if (p > 0 && !partition.IsPeer(p - 1, p))
            {
                rank++;
            }

            values[p] = rank;
        }

        return values;
    }
}
