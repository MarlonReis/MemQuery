using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

/// <summary><c>agregação(valor) OVER (... frame)</c>: agrega os valores não nulos do frame de cada linha.</summary>
internal sealed class FramedAggregateFunction<T, TValue, TResult>(Func<T, Maybe<TValue>> value, IAggregator<TValue, TResult> aggregator, WindowFrame frame)
    : IWindowFunction<T, TResult>
{
    public IReadOnlyList<TResult> Compute(WindowPartition<T> partition)
    {
        var values = new Maybe<TValue>[partition.Count];
        for (var p = 0; p < values.Length; p++)
        {
            values[p] = value(partition.Rows[p]);
        }

        var results = new TResult[partition.Count];
        for (var p = 0; p < results.Length; p++)
        {
            var accumulator = aggregator.CreateAccumulator();
            foreach (var q in partition.FrameIndexes(p, frame))
            {
                if (values[q].HasValue)
                {
                    accumulator.Add(values[q].Value);
                }
            }

            results[p] = accumulator.Result;
        }

        return results;
    }
}
