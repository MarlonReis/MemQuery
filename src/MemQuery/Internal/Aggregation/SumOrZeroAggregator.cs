using System;
using System.Collections.Generic;
using System.Numerics;

namespace MemQuery.Internal.Aggregation;

/// <summary><c>COALESCE(SUM(x), 0)</c>: zero quando nenhum valor foi somado.</summary>
internal sealed class SumOrZeroAggregator<TNumber> : IAggregator<TNumber, TNumber>
    where TNumber : INumber<TNumber>
{
    public static SumOrZeroAggregator<TNumber> Instance { get; } = new();

    public IAccumulator<TNumber, TNumber> CreateAccumulator() => new Accumulator();

    private sealed class Accumulator : IMergeableAccumulator<TNumber, TNumber>
    {
        public TNumber Result { get; private set; } = TNumber.Zero;

        // checked: estouro lança OverflowException (como o SQL), em vez de dar a volta em silêncio.
        public void Add(TNumber value) => Result = checked(Result + value);

        public void Merge(IMergeableAccumulator<TNumber, TNumber> other) => Add(Mergeable.Same(this, other).Result);
    }
}
