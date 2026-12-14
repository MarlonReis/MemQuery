using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Aggregation;

/// <summary>
/// O estado de <c>AggregateBy</c> (ADR 0034): um acumulador por chave, na ordem em que cada chave apareceu, sem guardar
/// as linhas. A chave nula forma um grupo, como no <c>GROUP BY</c>. Combinável quando os acumuladores são.
/// </summary>
/// <typeparam name="TKey">Tipo da chave.</typeparam>
/// <typeparam name="TValue">Tipo dos valores agregados.</typeparam>
/// <typeparam name="TResult">Tipo do resultado de cada grupo.</typeparam>
/// <param name="aggregator">Cria o acumulador de cada grupo novo.</param>
internal sealed class AggregateGroups<TKey, TValue, TResult>(IAggregator<TValue, TResult> aggregator)
{
    // A chave vai num ValueTuple de um campo: a igualdade dele trata a chave nula como qualquer outra.
    private readonly Dictionary<ValueTuple<TKey>, IAccumulator<TValue, TResult>> _byKey = [];
    private readonly List<KeyValuePair<TKey, IAccumulator<TValue, TResult>>> _order = [];

    /// <summary>Cada grupo com o seu resultado, na ordem em que a chave apareceu.</summary>
    public IEnumerable<KeyValuePair<TKey, TResult>> Rows
    {
        get
        {
            foreach (var (key, accumulator) in _order)
            {
                yield return new(key, accumulator.Result);
            }
        }
    }

    /// <summary>Acrescenta o valor ao grupo da chave; um valor ausente (NULL) só garante que o grupo exista.</summary>
    public void Add(TKey key, Maybe<TValue> value)
    {
        var accumulator = Group(key);
        if (value.HasValue)
        {
            accumulator.Add(value.Value);
        }
    }

    /// <summary>Junta os grupos de outra parte: combina os acumuladores de chaves iguais e adota os de chaves novas.</summary>
    public void Merge(AggregateGroups<TKey, TValue, TResult> other)
    {
        foreach (var (key, theirs) in other._order)
        {
            if (Find(key) is { } mine)
            {
                ((IMergeableAccumulator<TValue, TResult>)mine).Merge((IMergeableAccumulator<TValue, TResult>)theirs);
            }
            else
            {
                Keep(key, theirs);
            }
        }
    }

    private IAccumulator<TValue, TResult> Group(TKey key)
    {
        if (Find(key) is { } existing)
        {
            return existing;
        }

        var created = aggregator.CreateAccumulator();
        Keep(key, created);
        return created;
    }

    private IAccumulator<TValue, TResult>? Find(TKey key) => _byKey.GetValueOrDefault(new ValueTuple<TKey>(key));

    private void Keep(TKey key, IAccumulator<TValue, TResult> accumulator)
    {
        _byKey.Add(new ValueTuple<TKey>(key), accumulator);
        _order.Add(new(key, accumulator));
    }
}
