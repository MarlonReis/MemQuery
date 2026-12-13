using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary>Agregação em fluxo: um estado inicial, um passo por valor, a junção de duas partes (ADR 0034) e uma projeção final.</summary>
internal sealed class FoldAggregator<TValue, TState, TResult>(
    Func<TState> seed,
    Func<TState, TValue, TState> step,
    Func<TState, TState, TState> merge,
    Func<TState, TResult> result) : IAggregator<TValue, TResult>
{
    public IAccumulator<TValue, TResult> CreateAccumulator() => new Accumulator(seed(), step, merge, result);

    private sealed class Accumulator(TState state, Func<TState, TValue, TState> step, Func<TState, TState, TState> merge, Func<TState, TResult> result)
        : IMergeableAccumulator<TValue, TResult>
    {
        private TState _state = state;

        public TResult Result => result(_state);

        public void Add(TValue value) => _state = step(_state, value);

        public void Merge(IMergeableAccumulator<TValue, TResult> other) => _state = merge(_state, Mergeable.Same(this, other)._state);
    }
}
