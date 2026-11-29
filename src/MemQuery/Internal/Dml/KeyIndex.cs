using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MemQuery.Internal.Dml;

/// <summary>Índices de chave usados por <c>UPSERT</c> e <c>MERGE</c>. Linhas com chave nula ficam de fora: nunca casam.</summary>
internal static class KeyIndex
{
    /// <summary>Indexa as linhas por chave (as de chave nula ficam de fora).</summary>
    public static ILookup<TKey, T> Build<T, TKey>(IEnumerable<T> rows, Func<T, TKey> key, IEqualityComparer<TKey> comparer)
        => rows.Where(row => key(row) is not null).ToLookup(key, comparer);

    /// <summary>Indexa exigindo unicidade: o comando não pode afetar a mesma linha duas vezes.</summary>
    /// <exception cref="CardinalityViolationException">Quando duas linhas têm a mesma chave.</exception>
    public static ILookup<TKey, T> Unique<T, TKey>(IEnumerable<T> rows, Func<T, TKey> key, IEqualityComparer<TKey> comparer, string command)
    {
        var index = Build(rows, key, comparer);

        if (index.FirstOrDefault(group => group.Skip(1).Any()) is { } duplicate)
        {
            throw new CardinalityViolationException(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: duas linhas de entrada têm a mesma chave '{1}'; o comando não pode afetar a mesma linha duas vezes.",
                command,
                duplicate.Key));
        }

        return index;
    }
}
