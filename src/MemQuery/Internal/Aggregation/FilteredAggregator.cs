using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>agregação FILTER (WHERE condição)</c> sobre o valor.</summary>
internal sealed class FilteredAggregator<TValue, TResult>(IAggregator<TValue, TResult> inner, Func<TValue, bool> filter) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(inner.CreateAccumulator(), filter);

    private sealed class Accumulator(IAccumulator<TValue, TResult> inner, Func<TValue, bool> filter) : IAccumulator<TValue, TResult>
    {
        public TResult Result => inner.Result;

        public void Add(TValue value)
        {
            if (filter(value))
            {
                inner.Add(value);
            }
        }
    }
}
