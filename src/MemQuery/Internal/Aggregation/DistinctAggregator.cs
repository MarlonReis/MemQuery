using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>agregação(DISTINCT valor)</c>: cada valor chega ao agregador uma única vez.</summary>
/// <remarks>
/// Combinável sempre, mesmo quando o agregador de dentro não é (ADR 0034): a junção só passa ao de dentro os valores
/// da outra parte que esta ainda não viu, na ordem em que a outra parte os viu.
/// </remarks>
internal sealed class DistinctAggregator<TValue, TResult>(IAggregator<TValue, TResult> inner, IEqualityComparer<TValue> comparer) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(inner.CreateAccumulator(), comparer);

    private sealed class Accumulator(IAccumulator<TValue, TResult> inner, IEqualityComparer<TValue> comparer) : IMergeableAccumulator<TValue, TResult>
    {
        private readonly HashSet<TValue> _seen = new(comparer);
        private readonly List<TValue> _order = [];

        public TResult Result => inner.Result;

        public void Add(TValue value)
        {
            if (_seen.Add(value))
            {
                _order.Add(value);
                inner.Add(value);
            }
        }

        public void Merge(IMergeableAccumulator<TValue, TResult> other)
        {
            foreach (var value in Mergeable.Same(this, other)._order)
            {
                Add(value);
            }
        }
    }
}
