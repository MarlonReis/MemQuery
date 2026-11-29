using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Windows;

internal sealed class RowNumberFunction<T> : IWindowFunction<T, int>
{
    public static RowNumberFunction<T> Instance { get; } = new();

    public IReadOnlyList<int> Compute(WindowPartition<T> partition)
    {
        var values = new int[partition.Count];
        for (var p = 0; p < values.Length; p++)
        {
            values[p] = p + 1;
        }

        return values;
    }
}
