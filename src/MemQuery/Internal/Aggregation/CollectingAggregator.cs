using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary>
/// Agregação que precisa de todos os valores antes de calcular (mediana, percentis, moda, STRING_AGG...).
/// </summary>
internal sealed class CollectingAggregator<TValue, TResult>(Func<List<TValue>, TResult> compute) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(compute);

    private sealed class Accumulator(Func<List<TValue>, TResult> compute) : IMergeableAccumulator<TValue, TResult>
    {
        private readonly List<TValue> _values = [];

        public TResult Result => compute(_values);

        public void Add(TValue value) => _values.Add(value);

        public void Merge(IMergeableAccumulator<TValue, TResult> other) => _values.AddRange(Mergeable.Same(this, other)._values);
    }
}
