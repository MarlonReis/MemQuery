using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Windows;

internal sealed class RunningTotalFunction<T, TNumber>(Func<T, TNumber> value) : IWindowFunction<T, TNumber>
    where TNumber : INumber<TNumber>
{
    private readonly Func<T, TNumber> _value = value ?? throw new ArgumentNullException(nameof(value));

    public IReadOnlyList<TNumber> Compute(WindowPartition<T> partition)
    {
        var values = new TNumber[partition.Count];
        var total = TNumber.Zero;
        for (var p = 0; p < values.Length; p++)
        {
            total = checked(total + _value(partition.Rows[p]));
            values[p] = total;
        }

        return values;
    }
}
