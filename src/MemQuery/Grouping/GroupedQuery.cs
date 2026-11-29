using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;

namespace MemQuery;

/// <summary>
/// Resultado de <c>GROUP BY</c>: continue com <c>Having</c>, <c>OrderBy</c>/<c>ThenBy</c>, <c>Skip</c>/<c>Take</c> e <c>Select</c>.
/// </summary>
/// <remarks>Imutável e adiada, como <see cref="Query{T}"/>. Chaves nulas formam um único grupo, como no SQL.</remarks>
/// <typeparam name="TKey">Tipo da chave de agrupamento.</typeparam>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <example>
/// <code>
/// var porDepto = q.GroupBy(f =&gt; f.Departamento?.Nome)
///     .Having(g =&gt; g.Count() &gt; 1)
///     .OrderByDescending(g =&gt; g.Count())
///     .Select(g =&gt; new { Departamento = g.Key, Pessoas = g.Count() })
///     .ToList();   // SELECT Departamento, COUNT(*) ... GROUP BY Departamento HAVING COUNT(*) &gt; 1 ORDER BY 2 DESC
/// </code>
/// </example>
[DebuggerDisplay("GROUP BY ({_orderings.Count} critérios de ordenação, skip {_skip}, take {_take})")]
public sealed class GroupedQuery<TKey, T> : IEnumerable<IGrouping<TKey, T>>
{
    private readonly IEnumerable<IGrouping<TKey, T>> _groups;
    private readonly IReadOnlyList<Comparison<IGrouping<TKey, T>>> _orderings;
    private readonly int _skip;
    private readonly int? _take;
    private readonly MemQueryOptions _options;

    internal GroupedQuery(IEnumerable<IGrouping<TKey, T>> groups, MemQueryOptions options)
        : this(groups, [], 0, null, options)
    {
    }

    private GroupedQuery(
        IEnumerable<IGrouping<TKey, T>> groups,
        IReadOnlyList<Comparison<IGrouping<TKey, T>>> orderings,
        int skip,
        int? take,
        MemQueryOptions options)
    {
        _options = options;
        _groups = groups;
        _orderings = orderings;
        _skip = skip;
        _take = take;
    }

    private bool HasPaging => _skip > 0 || _take is not null;

    /// <summary>HAVING: filtra os grupos. Ex.: .Having(g => g.Count() > 1).</summary>
    /// <param name="predicate">Condição sobre o grupo.</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="predicate"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var grandes = q.GroupBy(f =&gt; f.Cargo).Having(g =&gt; g.Count() &gt;= 2).ToList();   // ... HAVING COUNT(*) &gt;= 2: só "Analista"
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> Having(Func<IGrouping<TKey, T>, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var source = HasPaging ? Subquery() : this;
        return new(source._groups.Where(predicate), source._orderings, 0, null, _options);
    }

    /// <summary>ORDER BY sobre o grupo, ASC. Substitui a ordenação anterior; use <c>ThenBy</c> para acumular.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="selector">Chave (por exemplo, <c>g =&gt; g.Count()</c>).</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="selector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var grupos = q.GroupBy(f =&gt; f.Idade).OrderBy(g =&gt; g.Key).ToList();   // GROUP BY Idade ORDER BY Idade
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> OrderBy<TOrder>(Func<IGrouping<TKey, T>, TOrder> selector)
        => AddOrdering(selector, descending: false, reset: true);

    /// <summary>ORDER BY sobre o grupo, DESC. Substitui a ordenação anterior.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="selector">Chave.</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="selector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var maiores = q.GroupBy(f =&gt; f.Cargo).OrderByDescending(g =&gt; g.Count()).ToList();   // ORDER BY COUNT(*) DESC
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> OrderByDescending<TOrder>(Func<IGrouping<TKey, T>, TOrder> selector)
        => AddOrdering(selector, descending: true, reset: true);

    /// <summary>Critério adicional de ORDER BY, ASC.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="selector">Chave.</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="selector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var grupos = q.GroupBy(f =&gt; f.Cargo).OrderByDescending(g =&gt; g.Count()).ThenBy(g =&gt; g.Key).ToList();   // ORDER BY COUNT(*) DESC, Cargo
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> ThenBy<TOrder>(Func<IGrouping<TKey, T>, TOrder> selector)
        => AddOrdering(selector, descending: false, reset: false);

    /// <summary>Critério adicional de ORDER BY, DESC.</summary>
    /// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
    /// <param name="selector">Chave.</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="selector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var grupos = q.GroupBy(f =&gt; f.Idade).OrderBy(g =&gt; g.Count()).ThenByDescending(g =&gt; g.Key).ToList();   // ORDER BY COUNT(*), Idade DESC
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> ThenByDescending<TOrder>(Func<IGrouping<TKey, T>, TOrder> selector)
        => AddOrdering(selector, descending: true, reset: false);

    /// <summary>OFFSET n sobre os grupos (na ordem em que as chamadas são feitas, como no LINQ).</summary>
    /// <param name="count">Quantidade (≥ 0).</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var segundaPagina = q.GroupBy(f =&gt; f.Idade).OrderBy(g =&gt; g.Key).Skip(2).Take(2).ToList();   // ... OFFSET 2 ROWS FETCH NEXT 2 ROWS ONLY
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> Skip(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var source = _take is null ? this : Subquery();
        return new(source._groups, source._orderings, source._skip + count, null, _options);
    }

    /// <summary>FETCH FIRST n sobre os grupos.</summary>
    /// <param name="count">Quantidade máxima (≥ 0).</param>
    /// <returns>Nova consulta agrupada.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var top2 = q.GroupBy(f =&gt; f.Cargo).OrderByDescending(g =&gt; g.Count()).Take(2).ToList();   // ... FETCH FIRST 2 ROWS ONLY
    /// </code>
    /// </example>
    [Pure]
    public GroupedQuery<TKey, T> Take(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return new(_groups, _orderings, _skip, _take is { } current ? Math.Min(current, count) : count, _options);
    }

    /// <summary>
    /// SELECT sobre os grupos. Use as funções do LINQ para agregar:
    /// .Select(g => new { g.Key, Total = g.Sum(x => x.Valor), Qtde = g.Count() }).
    /// Devolve uma Query&lt;TResult&gt;, que pode continuar com Where, OrderBy, Take etc.
    /// </summary>
    /// <typeparam name="TResult">Tipo projetado.</typeparam>
    /// <param name="projection">Projeção do grupo.</param>
    /// <returns>Consulta sobre os valores projetados.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="projection"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var folha = q.GroupBy(f =&gt; f.Departamento?.Nome)
    ///     .Select(g =&gt; (Departamento: g.Key, Total: g.AggregateWith(f =&gt; f.Salario, Aggregators.SumOrZero&lt;decimal&gt;())))
    ///     .ToList();   // SELECT Departamento, COALESCE(SUM(Salario), 0) ... GROUP BY Departamento
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> Select<TResult>(Func<IGrouping<TKey, T>, TResult> projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        return new Query<TResult>(Execute().Select(projection), _options, "(SELECT ... GROUP BY)");
    }

    /// <summary>Executa e materializa os grupos.</summary>
    /// <returns>Lista somente leitura com os grupos.</returns>
    /// <example>
    /// <code>
    /// IReadOnlyList&lt;IGrouping&lt;string?, Funcionario&gt;&gt; grupos = q.GroupBy(f =&gt; f.Cargo).ToList();   // inclui o grupo de Cargo NULL
    /// </code>
    /// </example>
    [Pure]
    public IReadOnlyList<IGrouping<TKey, T>> ToList() => Execute().ToList();

    /// <summary>Quantidade de grupos.</summary>
    /// <returns>Número de grupos depois de HAVING e paginação.</returns>
    /// <example>
    /// <code>
    /// int cargos = q.GroupBy(f =&gt; f.Cargo).Count();   // SELECT COUNT(*) FROM (SELECT Cargo ... GROUP BY Cargo) = 4
    /// </code>
    /// </example>
    [Pure]
    public int Count() => Execute().Count();

    /// <inheritdoc/>
    [Pure]
    public IEnumerator<IGrouping<TKey, T>> GetEnumerator() => Execute().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private GroupedQuery<TKey, T> Subquery() => new(Execute(), [], 0, null, _options);

    private GroupedQuery<TKey, T> AddOrdering<TOrder>(Func<IGrouping<TKey, T>, TOrder> selector, bool descending, bool reset)
    {
        ArgumentNullException.ThrowIfNull(selector);

        Comparison<IGrouping<TKey, T>> comparison = descending
            ? (a, b) => Comparers<TOrder>.Default.Compare(selector(b), selector(a))
            : (a, b) => Comparers<TOrder>.Default.Compare(selector(a), selector(b));

        var source = HasPaging ? Subquery() : this;
        IReadOnlyList<Comparison<IGrouping<TKey, T>>> orderings = reset ? [comparison] : [.. source._orderings, comparison];
        return new(source._groups, orderings, 0, null, _options);
    }

    private IEnumerable<IGrouping<TKey, T>> Execute()
    {
        var result = _groups;

        if (_orderings.Count != 0)
        {
            result = result.OrderBy(g => g, Comparer<IGrouping<TKey, T>>.Create(CompareAll));
        }

        if (_skip != 0)   // nunca negativo (Skip valida)
        {
            result = result.Skip(_skip);
        }

        if (_take is { } take)
        {
            result = result.Take(take);
        }

        return result;
    }

    private int CompareAll(IGrouping<TKey, T> a, IGrouping<TKey, T> b)
    {
        foreach (var comparison in _orderings)
        {
            var r = comparison(a, b);
            if (r != 0)
            {
                return r;
            }
        }

        return 0;
    }
}
