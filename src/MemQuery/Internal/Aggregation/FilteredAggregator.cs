using System;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>agregação FILTER (WHERE condição)</c> sobre o valor.</summary>
/// <remarks>Combinável quando o acumulador de dentro é (ADR 0034).</remarks>
internal sealed class FilteredAggregator<TValue, TResult>(IAggregator<TValue, TResult> inner, Func<TValue, bool> filter) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator()
        => inner.CreateAccumulator() switch
        {
            IMergeableAccumulator<TValue, TResult> mergeable => new MergeableAccumulator(mergeable, filter),
            var accumulator => new Accumulator(accumulator, filter),
        };

    private class Accumulator(IAccumulator<TValue, TResult> inner, Func<TValue, bool> filter) : IAccumulator<TValue, TResult>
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

    private sealed class MergeableAccumulator(IMergeableAccumulator<TValue, TResult> inner, Func<TValue, bool> filter)
        : Accumulator(inner, filter), IMergeableAccumulator<TValue, TResult>
    {
        private readonly IMergeableAccumulator<TValue, TResult> _inner = inner;

        public void Merge(IMergeableAccumulator<TValue, TResult> other) => _inner.Merge(Mergeable.Same(this, other)._inner);
    }
}
