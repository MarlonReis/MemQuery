using System;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Spill;

namespace MemQuery;

public sealed partial class Query<T>
{
    /// <summary>
    /// GROUP BY. Continue com Having(...), OrderBy(...) e Select(g => new { g.Key, Total = g.Sum(...) }).
    /// </summary>
    /// <typeparam name="TKey">Tipo da chave (use tipo anônimo ou tupla para chave composta).</typeparam>
    /// <param name="keySelector">Chave de agrupamento; chaves nulas formam um único grupo.</param>
    /// <returns>Consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="keySelector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var porCargo = q.GroupBy(f =&gt; f.Cargo).Select(g =&gt; (Cargo: g.Key, Total: g.Count())).ToList();   // SELECT Cargo, COUNT(*) ... GROUP BY Cargo
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> GroupBy<TKey>(Func<T, TKey> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);
        var groups = _state.Spill is { } plan
            ? GraceHash.Batches(AsEnumerable(), row => GraceHash.Hash(keySelector(row)), plan).SelectMany(batch => batch.GroupBy(keySelector))
            : AsEnumerable().GroupBy(keySelector);
        return new GroupedQuery<TKey, T>(groups, Options);
    }
}
