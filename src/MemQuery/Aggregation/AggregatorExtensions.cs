using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using MemQuery.Internal;
using MemQuery.Internal.Aggregation;

namespace MemQuery;

/// <summary>Modificadores de agregação: <c>FILTER (WHERE ...)</c> e <c>DISTINCT</c>.</summary>
/// <example>
/// <code>
/// var altos = q.Aggregate(f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;().Filter(s =&gt; s &gt; 6000m));   // SUM(Salario) FILTER (WHERE Salario &gt; 6000)
/// var tipos = q.Aggregate(f =&gt; f.Idade, Aggregators.Sum&lt;int&gt;().Distinct());                     // SUM(DISTINCT Idade)
/// </code>
/// </example>
public static class AggregatorExtensions
{
    /// <summary><c>agregação FILTER (WHERE teste(valor))</c>: só os valores aprovados chegam à agregação.</summary>
    /// <remarks>Para filtrar por outras colunas da linha, use <c>Query&lt;T&gt;.Aggregate(coluna, agregador, filter)</c>.</remarks>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="filter">Teste sobre o valor (nunca recebe nulo).</param>
    /// <returns>A agregação filtrada.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var altos = q.Aggregate(f =&gt; f.Salario, Aggregators.Count&lt;decimal&gt;().Filter(s =&gt; s &gt; 6000m));   // COUNT(Salario) FILTER (WHERE Salario &gt; 6000) = 2
    /// </code>
    /// </example>
    [Pure]
    public static IAggregator<TValue, TResult> Filter<TValue, TResult>(this IAggregator<TValue, TResult> aggregator, Func<TValue, bool> filter)
    {
        ArgumentNullException.ThrowIfNull(aggregator);
        ArgumentNullException.ThrowIfNull(filter);
        return new FilteredAggregator<TValue, TResult>(aggregator, filter);
    }

    /// <summary><c>agregação(DISTINCT valor)</c>: valores repetidos contam uma vez.</summary>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="aggregator">Agregação.</param>
    /// <param name="comparer">Igualdade; padrão: ordinal para texto.</param>
    /// <returns>A agregação sobre valores distintos.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="aggregator"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var distintos = q.Aggregate(f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;().Distinct());   // SUM(DISTINCT Salario) = 22000
    /// </code>
    /// </example>
    [Pure]
    public static IAggregator<TValue, TResult> Distinct<TValue, TResult>(this IAggregator<TValue, TResult> aggregator, IEqualityComparer<TValue>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(aggregator);
        return new DistinctAggregator<TValue, TResult>(aggregator, comparer ?? Comparers<TValue>.Equality);
    }

    /// <summary>
    /// Aplica uma agregação a uma sequência qualquer (por exemplo, um grupo de <c>GroupBy</c>), ignorando os valores nulos.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="rows">Linhas.</param>
    /// <param name="value">Valor agregado de cada linha.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <returns>O resultado.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var porDepto = q.GroupBy(f =&gt; f.Departamento?.Nome)
    ///     .Select(g =&gt; new { g.Key, Nomes = g.AggregateWith(f =&gt; f.Nome, Aggregators.StringAgg(", ")) })
    ///     .ToList();   // SELECT Departamento, STRING_AGG(Nome, ', ') ... GROUP BY Departamento
    /// </code>
    /// </example>
    [Pure]
    public static TResult AggregateWith<T, TValue, TResult>(this IEnumerable<T> rows, Func<T, TValue> value, IAggregator<TValue, TResult> aggregator)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(aggregator);
        var accumulator = aggregator.CreateAccumulator();
        foreach (var row in rows)
        {
            if (value(row) is { } v)
            {
                accumulator.Add(v);
            }
        }

        return accumulator.Result;
    }

    /// <summary>Como <see cref="AggregateWith{T, TValue, TResult}(IEnumerable{T}, Func{T, TValue}, IAggregator{TValue, TResult})"/>, para valores anuláveis.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="rows">Linhas.</param>
    /// <param name="value">Valor agregado de cada linha.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <returns>O resultado.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var medianas = q.GroupBy(f =&gt; f.Departamento?.Nome)
    ///     .Select(g =&gt; new { g.Key, Mediana = g.AggregateWith(f =&gt; f.Salario, Aggregators.Median&lt;decimal&gt;()) })
    ///     .ToList();   // SELECT Departamento, MEDIAN(Salario) ... GROUP BY Departamento
    /// </code>
    /// </example>
    [Pure]
    public static TResult AggregateWith<T, TValue, TResult>(this IEnumerable<T> rows, Func<T, TValue?> value, IAggregator<TValue, TResult> aggregator)
        where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(aggregator);
        var accumulator = aggregator.CreateAccumulator();
        foreach (var row in rows)
        {
            if (value(row) is { } v)
            {
                accumulator.Add(v);
            }
        }

        return accumulator.Result;
    }
}
