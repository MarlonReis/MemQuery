using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class CountDistinctAggregator<TValue>(IEqualityComparer<TValue>? comparer) : IAggregator<TValue, int>
{
    private readonly IEqualityComparer<TValue> _comparer = comparer ?? Comparers<TValue>.Equality;

    public IAccumulator<TValue, int> CreateAccumulator() => new Accumulator(_comparer);

    private sealed class Accumulator(IEqualityComparer<TValue> comparer) : IMergeableAccumulator<TValue, int>
    {
        private readonly HashSet<TValue> _seen = new(comparer);

        public int Result => _seen.Count;

        public void Add(TValue value) => _seen.Add(value);

        public void Merge(IMergeableAccumulator<TValue, int> other) => _seen.UnionWith(Mergeable.Same(this, other)._seen);
    }
}
