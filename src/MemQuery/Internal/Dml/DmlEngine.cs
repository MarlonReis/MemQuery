using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Internal.Dml;

/// <summary>
/// Executa os comandos DML funcionais sobre um instantâneo da tabela. Nada é alterado no lugar:
/// cada comando produz uma nova lista e registra as linhas afetadas.
/// </summary>
internal static class DmlEngine
{
    public static DmlResult<T> Insert<T>(IReadOnlyList<T> table, IEnumerable<T> rows, MemQueryOptions options)
    {
        T[] inserted = [.. rows];
        return new DmlResult<T>([.. table, .. inserted], inserted, [], [], options);
    }

    public static DmlResult<T> Update<T>(IReadOnlyList<T> table, Func<T, T> set, Func<T, bool> where, MemQueryOptions options)
    {
        var rows = new T[table.Count];
        var updated = new List<RowChange<T>>();

        for (var i = 0; i < table.Count; i++)
        {
            var row = table[i];
            rows[i] = where(row) ? Change(row, set(row), updated) : row;
        }

        return new DmlResult<T>(rows, [], updated, [], options);
    }

    public static DmlResult<T> Delete<T>(IReadOnlyList<T> table, Func<T, bool> where, MemQueryOptions options)
    {
        var rows = new List<T>(table.Count);
        var deleted = new List<T>();

        foreach (var row in table)
        {
            (where(row) ? deleted : rows).Add(row);
        }

        return new DmlResult<T>(rows, [], [], deleted, options);
    }

    public static DmlResult<T> Truncate<T>(MemQueryOptions options) => new([], [], [], [], options);

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO UPDATE</c>. Chaves nulas nunca conflitam (como em uma restrição
    /// <c>UNIQUE</c>, em que <c>NULL</c>s são distintos); duas linhas de entrada com a mesma chave são erro.
    /// </summary>
    public static DmlResult<T> Upsert<T, TKey>(IReadOnlyList<T> table, IEnumerable<T> rows, Func<T, TKey> key, Func<T, T, T> onConflict, IEqualityComparer<TKey> comparer, MemQueryOptions options)
    {
        T[] incoming = [.. rows];
        var byKey = KeyIndex.Unique(incoming, key, comparer, "UPSERT");
        var matched = new HashSet<TKey>(comparer);
        var result = new List<T>(table.Count + incoming.Length);
        var updated = new List<RowChange<T>>();

        foreach (var row in table)
        {
            var k = key(row);

            if (k is not null && byKey.Contains(k))
            {
                matched.Add(k);
                // Stryker disable once Linq : Contains acabou de confirmar o grupo, então First e FirstOrDefault dão a mesma linha.
                result.Add(Change(row, onConflict(row, byKey[k].First()), updated));
            }
            else
            {
                result.Add(row);
            }
        }

        var inserted = incoming.Where(row => key(row) is not { } k || !matched.Contains(k)).ToArray();
        result.AddRange(inserted);
        return new DmlResult<T>(result, inserted, updated, [], options);
    }

    /// <summary>
    /// <c>INSERT ... ON CONFLICT (chave) DO NOTHING</c>: insere só as linhas cuja chave ainda não existe
    /// (nem na tabela nem entre as já inseridas pelo mesmo comando).
    /// </summary>
    public static DmlResult<T> InsertOrIgnore<T, TKey>(IReadOnlyList<T> table, IEnumerable<T> rows, Func<T, TKey> key, IEqualityComparer<TKey> comparer, MemQueryOptions options)
    {
        var seen = new HashSet<TKey>(table.Select(key).Where(k => k is not null), comparer);
        var inserted = rows.Where(row => key(row) is not { } k || seen.Add(k)).ToArray();
        return new DmlResult<T>([.. table, .. inserted], inserted, [], [], options);
    }

    internal static T Change<T>(T row, T newRow, List<RowChange<T>> updated)
    {
        updated.Add(new RowChange<T>(row, newRow));
        return newRow;
    }
}
