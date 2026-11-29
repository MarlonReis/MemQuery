using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Materialization;

/// <summary>Montagem dos multimapas: várias linhas por chave, na ordem da consulta dentro de cada chave.</summary>
internal static class Groups
{
    public static Dictionary<TKey, IReadOnlyList<TValue>> MultiMap<T, TKey, TValue>(
        IEnumerable<T> rows, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey> comparer)
        where TKey : notnull
    {
        var groups = new Dictionary<TKey, List<TValue>>(comparer);
        long row = 0;
        foreach (var item in rows)
        {
            row++;
            var key = keySelector(item) ?? throw new NullKeyException(row);
            if (!groups.TryGetValue(key, out var values))
            {
                groups.Add(key, values = []);
            }

            values.Add(valueSelector(item));
        }

        var result = new Dictionary<TKey, IReadOnlyList<TValue>>(groups.Count, comparer);
        foreach (var (key, values) in groups)
        {
            result.Add(key, values.AsReadOnly());
        }

        return result;
    }

    /// <summary><c>ToLookup</c> do LINQ: aceita a chave nula como um grupo, como o <c>GROUP BY</c>.</summary>
    public static ILookup<TKey, TValue> Lookup<T, TKey, TValue>(
        IEnumerable<T> rows, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey> comparer)
        => rows.ToLookup(keySelector, valueSelector, comparer);
}
