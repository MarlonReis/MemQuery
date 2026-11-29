using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary>Agregação em fluxo: um estado inicial, um passo por valor e uma projeção final.</summary>
internal sealed class FoldAggregator<TValue, TState, TResult>(
    Func<TState> seed,
    Func<TState, TValue, TState> step,
    Func<TState, TResult> result) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(seed(), step, result);

    private sealed class Accumulator(TState state, Func<TState, TValue, TState> step, Func<TState, TResult> result) : IAccumulator<TValue, TResult>
    {
        private TState _state = state;

        public TResult Result => result(_state);

        public void Add(TValue value) => _state = step(_state, value);
    }
}
