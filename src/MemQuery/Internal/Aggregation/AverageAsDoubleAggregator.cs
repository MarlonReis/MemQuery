using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

internal sealed class AverageAsDoubleAggregator<TNumber> : IAggregator<TNumber, double?>
    where TNumber : INumber<TNumber>
{
    public static AverageAsDoubleAggregator<TNumber> Instance { get; } = new();

    public IAccumulator<TNumber, double?> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IAccumulator<TNumber, double?>
    {
        private double _total;
        private long _count;

        public double? Result => _count == 0 ? null : _total / _count;

        public void Add(TNumber value)
        {
            _total += double.CreateChecked(value);
            _count++;
        }
    }
}
