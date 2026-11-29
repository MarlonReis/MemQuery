using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary>
/// Agregação que precisa de todos os valores antes de calcular (mediana, percentis, moda, STRING_AGG...).
/// </summary>
internal sealed class CollectingAggregator<TValue, TResult>(Func<List<TValue>, TResult> compute) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(compute);

    private sealed class Accumulator(Func<List<TValue>, TResult> compute) : IAccumulator<TValue, TResult>
    {
        private readonly List<TValue> _values = [];

        public TResult Result => compute(_values);

        public void Add(TValue value) => _values.Add(value);
    }
}
