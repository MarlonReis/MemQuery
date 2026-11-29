using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

/// <summary><c>FIRST_VALUE</c>, <c>LAST_VALUE</c> e <c>NTH_VALUE</c> sobre o frame (nulos contam como valores, como no SQL).</summary>
internal sealed class FramedValueFunction<T, TValue>(Func<T, TValue> value, int nth, bool fromLast, WindowFrame frame) : IWindowFunction<T, Maybe<TValue>>
{
    public IReadOnlyList<Maybe<TValue>> Compute(WindowPartition<T> partition)
    {
        var results = new Maybe<TValue>[partition.Count];
        for (var p = 0; p < results.Length; p++)
        {
            var rows = partition.FrameIndexes(p, frame);
            results[p] = rows.Count >= nth
                ? Maybe<TValue>.Some(value(partition.Rows[rows[fromLast ? rows.Count - nth : nth - 1]]))
                : Maybe<TValue>.None;
        }

        return results;
    }
}
