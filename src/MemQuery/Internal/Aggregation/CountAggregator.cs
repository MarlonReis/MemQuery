using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class CountAggregator<TValue> : IAggregator<TValue, int>
{
    public static CountAggregator<TValue> Instance { get; } = new();

    public IAccumulator<TValue, int> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IMergeableAccumulator<TValue, int>
    {
        public int Result { get; private set; }

        // Stryker disable once Checked : estourar o int exigiria 2³¹ valores numa só agregação, inviável num teste.
        public void Add(TValue value) => Result = checked(Result + 1);

        // Stryker disable once Checked : estourar o int exigiria 2³¹ valores numa só agregação, inviável num teste.
        public void Merge(IMergeableAccumulator<TValue, int> other) => Result = checked(Result + Mergeable.Same(this, other).Result);
    }
}
