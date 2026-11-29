using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Windows;

internal sealed class RankFunction<T> : IWindowFunction<T, int>
{
    public static RankFunction<T> Instance { get; } = new();

    public IReadOnlyList<int> Compute(WindowPartition<T> partition)
    {
        var values = new int[partition.Count];
        var rank = 1;
        for (var p = 0; p < values.Length; p++)
        {
            if (p > 0 && !partition.IsPeer(p - 1, p))
            {
                rank = p + 1;
            }

            values[p] = rank;
        }

        return values;
    }
}
