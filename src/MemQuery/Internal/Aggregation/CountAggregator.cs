using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class CountAggregator<TValue> : IAggregator<TValue, int>
{
    public static CountAggregator<TValue> Instance { get; } = new();

    public IAccumulator<TValue, int> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IAccumulator<TValue, int>
    {
        public int Result { get; private set; }

        public void Add(TValue value) => Result = checked(Result + 1);
    }
}
