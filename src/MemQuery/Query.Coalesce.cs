using System;
using System.Diagnostics.Contracts;
using System.Linq.Expressions;
using MemQuery.Internal;

namespace MemQuery;

public static partial class Query
{
    /// <summary>COALESCE(col1, col2, ...): primeiro valor não nulo entre as colunas.</summary>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <typeparam name="TProp">Tipo das colunas.</typeparam>
    /// <param name="item">Linha avaliada.</param>
    /// <param name="columns">Colunas, na ordem de preferência. Compiladas com cache (<see cref="FluentQueryOptions.Default"/>).</param>
    /// <returns>O primeiro valor presente, ou o último nulo/ausente.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="columns"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// Maybe&lt;string?&gt; contato = Query.Coalesce(funcionarios[1], f =&gt; f.Email, f =&gt; f.Nome);   // COALESCE(Email, Nome) = 'Bruno'
    /// </code>
    /// </example>
    [Pure]
    public static Maybe<TProp> Coalesce<T, TProp>(T item, params Expression<Func<T, TProp>>[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var result = Maybe<TProp>.None;

        foreach (var column in columns)
        {
            result = result.Or(ColumnAccessor<T, TProp>.Create(column, FluentQueryOptions.Default).Get(item));
            if (result.HasValue)
            {
                break;
            }
        }

        return result;
    }
}
