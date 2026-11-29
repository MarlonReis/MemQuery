using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class ExtremeAggregator<TValue>(int direction, IComparer<TValue>? comparer) : IAggregator<TValue, Maybe<TValue>>
{
    private readonly IComparer<TValue> _comparer = comparer ?? Comparers<TValue>.Default;

    public IAccumulator<TValue, Maybe<TValue>> CreateAccumulator() => new Accumulator(direction, _comparer);

    private sealed class Accumulator(int direction, IComparer<TValue> comparer) : IAccumulator<TValue, Maybe<TValue>>
    {
        public Maybe<TValue> Result { get; private set; }

        public void Add(TValue value)
        {
            if (!Result.HasValue || Math.Sign(comparer.Compare(value, Result.Value)) == direction)
            {
                Result = Maybe<TValue>.Some(value);
            }
        }
    }
}
