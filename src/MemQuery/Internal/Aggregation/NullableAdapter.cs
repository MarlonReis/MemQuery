using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

/// <summary>Adapta um agregador de <c>TNumber</c> para colunas <c>TNumber?</c> (os nulos já foram descartados).</summary>
internal sealed class NullableAdapter<TNumber, TResult>(IAggregator<TNumber, TResult> inner) : IAggregator<TNumber?, TResult>
    where TNumber : struct
{
    public IAccumulator<TNumber?, TResult> CreateAccumulator() => new Accumulator(inner.CreateAccumulator());

    private sealed class Accumulator(IAccumulator<TNumber, TResult> inner) : IAccumulator<TNumber?, TResult>
    {
        public TResult Result => inner.Result;

        public void Add(TNumber? value) => inner.Add(value.GetValueOrDefault());
    }
}
