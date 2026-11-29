using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>Extensões de achatamento (UNNEST).</summary>
/// <example>
/// <code>
/// var itens = pedidos.Select(p =&gt; p.Itens).Flatten().Where(i =&gt; i.Valor).GreaterThan(10m).ToList();   // UNNEST(Itens) WHERE Valor &gt; 10
/// </code>
/// </example>
public static class QueryFlattenExtensions
{
    /// <summary>UNNEST: achata uma consulta (ou sequência) de coleções em uma consulta de itens. Coleções nulas são ignoradas.</summary>
    /// <typeparam name="T">Tipo dos itens.</typeparam>
    /// <param name="source">Consulta ou sequência de coleções.</param>
    /// <returns>Consulta com todos os itens, na ordem; herda as opções quando <paramref name="source"/> é uma <see cref="Query{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="source"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var telefones = funcionarios.Select(f =&gt; f.Telefones).Flatten().ToList();   // UNNEST dos telefones; listas nulas contam como vazias
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> Flatten<T>(this IEnumerable<IEnumerable<T>?> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Query.From(FlattenCore(source), (source as Internal.IHasOptions)?.Options);
    }

    private static IEnumerable<T> FlattenCore<T>(IEnumerable<IEnumerable<T>?> source)
    {
        foreach (var inner in source)
        {
            if (inner is null)
            {
                continue;
            }

            foreach (var item in inner)
            {
                yield return item;
            }
        }
    }
}
