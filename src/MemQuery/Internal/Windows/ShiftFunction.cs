using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Windows;

internal sealed class ShiftFunction<T, TValue>(Func<T, TValue> value, int shift, Maybe<TValue> defaultValue) : IWindowFunction<T, Maybe<TValue>>
{
    private readonly Func<T, TValue> _value = value ?? throw new ArgumentNullException(nameof(value));

    public IReadOnlyList<Maybe<TValue>> Compute(WindowPartition<T> partition)
    {
        var values = new Maybe<TValue>[partition.Count];
        for (var p = 0; p < values.Length; p++)
        {
            var q = p + shift;
            values[p] = q >= 0 && q < values.Length ? Maybe<TValue>.Some(_value(partition.Rows[q])) : defaultValue;
        }

        return values;
    }
}
