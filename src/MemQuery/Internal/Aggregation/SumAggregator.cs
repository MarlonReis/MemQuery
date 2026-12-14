using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>SUM</c> do SQL: <see langword="null"/> quando nenhum valor foi somado.</summary>
internal sealed class SumAggregator<TNumber> : IAggregator<TNumber, TNumber?>
    where TNumber : struct, INumber<TNumber>
{
    public static SumAggregator<TNumber> Instance { get; } = new();

    public IAccumulator<TNumber, TNumber?> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IMergeableAccumulator<TNumber, TNumber?>
    {
        public TNumber? Result { get; private set; }

        // checked: estouro lança OverflowException (como o SQL), em vez de dar a volta em silêncio.
        public void Add(TNumber value) => Result = checked(Result.GetValueOrDefault() + value);

        public void Merge(IMergeableAccumulator<TNumber, TNumber?> other)
        {
            if (Mergeable.Same(this, other).Result is { } parte)
            {
                Add(parte);
            }
        }
    }
}
