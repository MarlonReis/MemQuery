using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class AverageAggregator<TNumber> : IAggregator<TNumber, TNumber?>
    where TNumber : struct, INumber<TNumber>
{
    public static AverageAggregator<TNumber> Instance { get; } = new();

    public IAccumulator<TNumber, TNumber?> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IMergeableAccumulator<TNumber, TNumber?>
    {
        private TNumber _total = TNumber.Zero;
        private long _count;

        public TNumber? Result => _count == 0 ? null : _total / TNumber.CreateChecked(_count);

        public void Add(TNumber value)
        {
            _total = checked(_total + value);
            _count++;
        }

        public void Merge(IMergeableAccumulator<TNumber, TNumber?> other)
        {
            var parte = Mergeable.Same(this, other);
            _total = checked(_total + parte._total);
            _count += parte._count;
        }
    }
}
