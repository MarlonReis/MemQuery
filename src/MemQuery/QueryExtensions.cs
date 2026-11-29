using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;

namespace MemQuery;

/// <summary>Extensões para iniciar consultas a partir de coleções.</summary>
/// <example>
/// <code>
/// var consulta = estoque.AsQuery().Where(i =&gt; i.Quantidade).GreaterThan(0);   // FROM estoque WHERE Quantidade &gt; 0
/// </code>
/// </example>
public static class QueryExtensions
{
    /// <summary>Inicia uma consulta MemQuery sobre a coleção (equivale a <see cref="Query.From{T}(IEnumerable{T}, FluentQueryOptions?)"/>).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="source">Coleção de origem.</param>
    /// <param name="options">Opções; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>Uma nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="source"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var consulta = funcionarios.AsQuery().Where(f =&gt; f.Nome).StartsWith("A");   // equivale a Query.From(funcionarios)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> AsQuery<T>(this IEnumerable<T> source, FluentQueryOptions? options = null) => Query.From(source, options);
}
