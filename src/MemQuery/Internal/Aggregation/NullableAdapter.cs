using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

/// <summary>Adapta um agregador de <c>TNumber</c> para colunas <c>TNumber?</c> (os nulos já foram descartados).</summary>
internal sealed class NullableAdapter<TNumber, TResult>(IAggregator<TNumber, TResult> inner) : IAggregator<TNumber?, TResult>
    where TNumber : struct
{
    public IAccumulator<TNumber?, TResult> CreateAccumulator()
        => inner.CreateAccumulator() switch
        {
            IMergeableAccumulator<TNumber, TResult> mergeable => new MergeableAccumulator(mergeable),
            var accumulator => new Accumulator(accumulator),
        };

    private class Accumulator(IAccumulator<TNumber, TResult> inner) : IAccumulator<TNumber?, TResult>
    {
        public TResult Result => inner.Result;

        public void Add(TNumber? value) => inner.Add(value.GetValueOrDefault());
    }

    /// <summary>Combinável quando o acumulador de dentro é (ADR 0034).</summary>
    private sealed class MergeableAccumulator(IMergeableAccumulator<TNumber, TResult> inner)
        : Accumulator(inner), IMergeableAccumulator<TNumber?, TResult>
    {
        private readonly IMergeableAccumulator<TNumber, TResult> _inner = inner;

        public void Merge(IMergeableAccumulator<TNumber?, TResult> other) => _inner.Merge(Mergeable.Same(this, other)._inner);
    }
}
