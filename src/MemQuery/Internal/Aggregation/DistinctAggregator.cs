using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>agregação(DISTINCT valor)</c>: cada valor chega ao agregador uma única vez.</summary>
internal sealed class DistinctAggregator<TValue, TResult>(IAggregator<TValue, TResult> inner, IEqualityComparer<TValue> comparer) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(inner.CreateAccumulator(), comparer);

    private sealed class Accumulator(IAccumulator<TValue, TResult> inner, IEqualityComparer<TValue> comparer) : IAccumulator<TValue, TResult>
    {
        private readonly HashSet<TValue> _seen = new(comparer);

        public TResult Result => inner.Result;

        public void Add(TValue value)
        {
            if (_seen.Add(value))
            {
                inner.Add(value);
            }
        }
    }
}
