using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal;

/// <summary>Executa <c>GROUPING SETS</c>: um <c>GROUP BY</c> por conjunto, concatenados na ordem dos conjuntos.</summary>
internal static class GroupingSetsEngine
{
    public static IEnumerable<TResult> Run<T, TKey, TResult>(
        IEnumerable<T> source,
        IReadOnlyList<bool[]> sets,
        Func<T, bool[], TKey> keyFor,
        Func<TKey, int, IReadOnlyList<T>, TResult> make)
    {
        // Stryker disable once NullCoalescing : só evita copiar o que já é coleção; a cópia tem as mesmas linhas.
        var rows = source as IReadOnlyCollection<T> ?? source.ToList();
        foreach (var set in sets)
        {
            var groupingId = GroupingId(set);

            // GroupBy preserva a ordem da primeira aparição; NULL forma um único grupo (Maybe.Null == Maybe.Null).
            foreach (var group in rows.GroupBy(r => keyFor(r, set)))
            {
                yield return make(group.Key, groupingId, group.ToArray());
            }
        }
    }

    public static IReadOnlyList<bool[]> Rollup(int columns)
        => [.. Enumerable.Range(0, columns + 1).Select(kept => Enumerable.Range(0, columns).Select(i => i < columns - kept).ToArray())];

    public static IReadOnlyList<bool[]> Cube(int columns)
        => [.. Enumerable.Range(0, 1 << columns).Select(mask => Enumerable.Range(0, columns).Select(i => (mask & (1 << (columns - 1 - i))) == 0).ToArray())];

    public static IReadOnlyList<bool[]> Validate(bool[][] sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        if (sets.Length == 0)
        {
            throw new ArgumentException("Informe ao menos um conjunto de agrupamento.", nameof(sets));
        }

        return sets;
    }

    public static Maybe<TKey> Key<T, TKey>(Func<T, TKey> selector, T row, bool grouped)
        => grouped ? Maybe<TKey>.Some(selector(row)) : Maybe<TKey>.None;

    private static int GroupingId(bool[] set)
    {
        var id = 0;
        foreach (var grouped in set)
        {
            id = (id << 1) | (grouped ? 0 : 1);
        }

        return id;
    }
}
