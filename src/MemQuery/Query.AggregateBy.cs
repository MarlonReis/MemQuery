using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq.Expressions;
using MemQuery.Internal.Aggregation;

namespace MemQuery;

// AGGREGATE BY (ADR 0034): GROUP BY com uma agregação, sem guardar as linhas dos grupos.
public sealed partial class Query<T>
{
    /// <summary>
    /// <c>SELECT chave, agregação(coluna) ... GROUP BY chave</c> guardando só um acumulador por grupo, e não as linhas:
    /// a memória cresce com o número de grupos, não com o de linhas. Num lote de arquivos com um agregado combinável,
    /// cada leitor agrega a sua parte e as partes são combinadas no fim.
    /// </summary>
    /// <remarks>
    /// Valores nulos da coluna são ignorados, como no SQL, mas o grupo aparece (com o resultado de um conjunto vazio,
    /// como <c>SUM</c> nulo). Chaves nulas formam um grupo. A ordem é a da primeira aparição de cada chave; num lote com
    /// mais de um leitor, ela não é garantida. A consulta é adiada: nada é lido até enumerar.
    /// </remarks>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TProp">Tipo da coluna agregada.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado de cada grupo.</typeparam>
    /// <param name="keySelector">Chave de agrupamento.</param>
    /// <param name="column">Coluna agregada.</param>
    /// <param name="aggregator">Agregação (por exemplo, <see cref="Aggregators.Sum{TNumber}"/> ou uma sua).</param>
    /// <returns>Consulta com um par chave e resultado por grupo.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomesPorCargo = q.AggregateBy(f =&gt; f.Cargo, f =&gt; f.Nome, Aggregators.Count&lt;string?&gt;()).ToList();
    /// // SELECT Cargo, COUNT(Nome) FROM funcionarios GROUP BY Cargo
    /// </code>
    /// </example>
    [Pure]
    public Query<KeyValuePair<TKey, TResult>> AggregateBy<TKey, TProp, TResult>(Func<T, TKey> keySelector, Expression<Func<T, TProp>> column, IAggregator<TProp, TResult> aggregator)
    {
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(aggregator);
        var accessor = Column(column);
        return Derive(Groups(keySelector, accessor, aggregator), "AGGREGATE BY");
    }

    /// <summary>
    /// <c>SELECT chave, agregação(coluna) ... GROUP BY chave</c> sobre uma coluna anulável, com um agregado do tipo
    /// não anulável (por exemplo, <c>Aggregators.Sum&lt;decimal&gt;()</c> sobre <c>decimal?</c>).
    /// </summary>
    /// <remarks>Como <see cref="AggregateBy{TKey, TProp, TResult}(Func{T, TKey}, Expression{Func{T, TProp}}, IAggregator{TProp, TResult})"/>.</remarks>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TProp">Tipo da coluna, sem o <c>?</c>.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado de cada grupo.</typeparam>
    /// <param name="keySelector">Chave de agrupamento.</param>
    /// <param name="column">Coluna agregada.</param>
    /// <param name="aggregator">Agregação.</param>
    /// <returns>Consulta com um par chave e resultado por grupo.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var folhaPorCargo = q.AggregateBy(f =&gt; f.Cargo, f =&gt; f.Salario, Aggregators.Sum&lt;decimal&gt;()).ToList();
    /// // SELECT Cargo, SUM(Salario) FROM funcionarios GROUP BY Cargo
    /// </code>
    /// </example>
    [Pure]
    public Query<KeyValuePair<TKey, TResult>> AggregateBy<TKey, TProp, TResult>(Func<T, TKey> keySelector, Expression<Func<T, TProp?>> column, IAggregator<TProp, TResult> aggregator)
        where TProp : struct
        => AggregateBy(keySelector, column, new NullableAdapter<TProp, TResult>(aggregator ?? throw new ArgumentNullException(nameof(aggregator))));

    private IEnumerable<KeyValuePair<TKey, TResult>> Groups<TKey, TProp, TResult>(Func<T, TKey> keySelector, IColumnAccessor<T, TProp> accessor, IAggregator<TProp, TResult> aggregator)
    {
        if (aggregator.CreateAccumulator() is not IMergeableAccumulator<TProp, TResult>
            || !_state.TryPushAggregate(
                () => new AggregateGroups<TKey, TProp, TResult>(aggregator),
                (groups, row) => groups.Add(keySelector(row), accessor.Get(row)),
                static (total, part) => total.Merge(part),
                out var groups))
        {
            groups = new AggregateGroups<TKey, TProp, TResult>(aggregator);
            foreach (var row in AsEnumerable())
            {
                groups.Add(keySelector(row), accessor.Get(row));
            }
        }

        foreach (var group in groups.Rows)
        {
            yield return group;
        }
    }
}
