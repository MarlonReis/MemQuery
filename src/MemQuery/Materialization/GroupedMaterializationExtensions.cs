using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização de uma consulta agrupada (<see cref="GroupedQuery{TKey, T}"/>): um mapa da chave do grupo para um
/// valor calculado, um multimapa com as linhas ou um <see cref="ILookup{TKey, TElement}"/> (ADR 0019, D10). Para as
/// demais coleções, projete antes com <c>Select</c>.
/// </summary>
/// <remarks>
/// As chaves já são únicas pelo agrupamento. O mapa usa o comparador padrão da chave (ordinal para texto, como o
/// <c>GROUP BY</c>); o grupo de chave <c>NULL</c> lança <see cref="NullKeyException"/> nos mapas e é aceito no
/// <c>ToLookup</c>.
/// </remarks>
/// <example>
/// <code>
/// var mediaPorIdade = q.GroupBy(f =&gt; f.Idade).ToMap(g =&gt; g.Average(f =&gt; f.Salario));
/// </code>
/// </example>
public static class GroupedMaterializationExtensions
{
    /// <summary>Mapa da chave de cada grupo para um valor calculado sobre ele (<c>SELECT chave, agregado ... GROUP BY chave</c>).</summary>
    /// <typeparam name="TKey">Tipo da chave do grupo.</typeparam>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo do valor de cada grupo.</typeparam>
    /// <param name="grouped">Consulta agrupada.</param>
    /// <param name="valueSelector">Valor de cada grupo, como uma agregação.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo, uma entrada por grupo.</returns>
    /// <exception cref="ArgumentNullException">Quando um argumento é nulo.</exception>
    /// <exception cref="NullKeyException">Quando há um grupo de chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var totalPorLoja = vendas.AsQuery().GroupBy(v =&gt; v.Loja).ToMap(g =&gt; g.Sum(v =&gt; v.Valor));   // SELECT loja, SUM(valor) ... GROUP BY loja
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, TValue> ToMap<TKey, T, TValue>(this GroupedQuery<TKey, T> grouped, Func<IGrouping<TKey, T>, TValue> valueSelector)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(grouped);
        ArgumentNullException.ThrowIfNull(valueSelector);
        var context = new MaterializationContext(null, StringComparer.Ordinal);
        return new KeyedMaterializer<IGrouping<TKey, T>, TKey, TValue, Dictionary<TKey, TValue>>(
            static g => g.Key, valueSelector, DuplicateKeyPolicy.Throw,
            static _ => new Dictionary<TKey, TValue>(), Keyed.Same<TKey, TValue, Dictionary<TKey, TValue>>).Materialize(grouped, context);
    }

    /// <summary>Multimapa da chave de cada grupo para as suas linhas, na ordem da consulta.</summary>
    /// <typeparam name="TKey">Tipo da chave do grupo.</typeparam>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="grouped">Consulta agrupada.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> com uma lista somente leitura por grupo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="grouped"/> é nulo.</exception>
    /// <exception cref="NullKeyException">Quando há um grupo de chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var porLoja = vendas.AsQuery().GroupBy(v =&gt; v.Loja).ToMultiMap();
    /// var doCentro = porLoja["Centro"].Count;
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, IReadOnlyList<T>> ToMultiMap<TKey, T>(this GroupedQuery<TKey, T> grouped)
        where TKey : notnull
        => grouped.ToMap(static g => (IReadOnlyList<T>)g.ToList().AsReadOnly());

    /// <summary>Índice de grupos; o grupo de chave <c>NULL</c> é aceito, como no <c>GROUP BY</c>.</summary>
    /// <typeparam name="TKey">Tipo da chave do grupo.</typeparam>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="grouped">Consulta agrupada.</param>
    /// <returns>Um <see cref="ILookup{TKey, TElement}"/> com os grupos, na ordem da consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="grouped"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var porDepto = q.GroupBy(f =&gt; f.Departamento?.Nome).ToLookup();
    /// var semDepto = porDepto[null].Count();
    /// </code>
    /// </example>
    [Pure]
    public static ILookup<TKey, T> ToLookup<TKey, T>(this GroupedQuery<TKey, T> grouped)
    {
        ArgumentNullException.ThrowIfNull(grouped);
        return grouped.SelectMany(static g => g, static (g, row) => (g.Key, Row: row)).ToLookup(static p => p.Key, static p => p.Row);
    }
}
