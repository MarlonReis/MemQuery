using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Joins;

namespace MemQuery;

// JOINs por igualdade de chave. Chaves nulas, ou compostas (tupla / tipo anônimo) com alguma parte nula,
// nunca se casam, como no SQL. Os seletores de chave e de resultado são Func, então podem usar ?. normalmente.
// No lado opcional de um JOIN externo a linha chega como Maybe<T>: ausente quando não houve correspondência
// (isso distingue "sem linha" de um struct com valor zero).
public sealed partial class Query<T>
{
    /// <summary>INNER JOIN.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="leftKey">Chave desta consulta.</param>
    /// <param name="rightKey">Chave da outra coleção.</param>
    /// <param name="result">Projeção de cada par casado.</param>
    /// <returns>Consulta sobre os pares casados.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.InnerJoin(lotacoes, f =&gt; f.DepartamentoId, l =&gt; l.DepartamentoId, (f, l) =&gt; (f.Nome, l.Sala)).ToList();
    /// // SELECT f.Nome, l.Sala FROM Funcionario f INNER JOIN Lotacao l ON f.DepartamentoId = l.DepartamentoId (NULL não casa)
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> InnerJoin<TOther, [DynamicallyAccessedMembers(Internal.Joins.JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TOther> other, Func<T, TKey> leftKey, Func<TOther, TKey> rightKey, Func<T, TOther, TResult> result)
    {
        ThrowIfAnyNull(other, leftKey, rightKey, result);
        return Derive(SpillJoin(AsEnumerable(), _state.Spill, other, SpillOf(other), leftKey, rightKey, (l, r) => JoinAlgorithms.Inner(l, r, leftKey, rightKey, result)), "INNER JOIN");
    }

    /// <summary>LEFT JOIN: linhas sem correspondência chegam com o lado direito ausente.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="leftKey">Chave desta consulta.</param>
    /// <param name="rightKey">Chave da outra coleção.</param>
    /// <param name="result">Projeção; o lado direito é <see cref="Maybe{T}"/> (use <c>.Select(...)</c>, <c>.OrNull()</c> ou <c>.ToNullable()</c>).</param>
    /// <returns>Consulta sobre o resultado.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.LeftJoin(lotacoes, f =&gt; f.DepartamentoId, l =&gt; l.DepartamentoId, (f, l) =&gt; (f.Nome, Sala: l.Select(x =&gt; x.Sala).GetValueOrDefault())).ToList();
    /// // ... LEFT JOIN Lotacao: Carla aparece com Sala NULL
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> LeftJoin<TOther, [DynamicallyAccessedMembers(Internal.Joins.JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TOther> other, Func<T, TKey> leftKey, Func<TOther, TKey> rightKey, Func<T, Maybe<TOther>, TResult> result)
    {
        ThrowIfAnyNull(other, leftKey, rightKey, result);
        return Derive(SpillJoin(AsEnumerable(), _state.Spill, other, SpillOf(other), leftKey, rightKey, (l, r) => JoinAlgorithms.Left(l, r, leftKey, rightKey, result)), "LEFT JOIN");
    }

    /// <summary>RIGHT JOIN: linhas da outra coleção sem correspondência chegam com o lado esquerdo ausente.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="leftKey">Chave desta consulta.</param>
    /// <param name="rightKey">Chave da outra coleção.</param>
    /// <param name="result">Projeção; o lado esquerdo é <see cref="Maybe{T}"/>.</param>
    /// <returns>Consulta sobre o resultado, na ordem da outra coleção.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.RightJoin(lotacoes, f =&gt; f.DepartamentoId, l =&gt; l.DepartamentoId, (f, l) =&gt; (Nome: f.Select(x =&gt; x.Nome).GetValueOrDefault(), l.Sala)).ToList();
    /// // ... RIGHT JOIN Lotacao: o Depósito aparece sem funcionário
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> RightJoin<TOther, [DynamicallyAccessedMembers(Internal.Joins.JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TOther> other, Func<T, TKey> leftKey, Func<TOther, TKey> rightKey, Func<Maybe<T>, TOther, TResult> result)
    {
        ThrowIfAnyNull(other, leftKey, rightKey, result);
        return Derive(SpillJoin(other, SpillOf(other), AsEnumerable(), _state.Spill, rightKey, leftKey, (o, m) => JoinAlgorithms.Left(o, m, rightKey, leftKey, (r, l) => result(l, r))), "RIGHT JOIN");
    }

    /// <summary>FULL OUTER JOIN: linhas sem correspondência de qualquer lado chegam com o outro lado ausente.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="leftKey">Chave desta consulta.</param>
    /// <param name="rightKey">Chave da outra coleção.</param>
    /// <param name="result">Projeção; os dois lados são <see cref="Maybe{T}"/>.</param>
    /// <returns>Consulta sobre o resultado: pares e linhas da esquerda na ordem desta consulta, depois as da direita sem par.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.FullJoin(lotacoes, f =&gt; f.DepartamentoId, l =&gt; l.DepartamentoId, (f, l) =&gt; (f.HasValue, l.HasValue)).ToList();
    /// // ... FULL JOIN: Carla sem lotação e o Depósito sem funcionário
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> FullJoin<TOther, [DynamicallyAccessedMembers(Internal.Joins.JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TOther> other, Func<T, TKey> leftKey, Func<TOther, TKey> rightKey, Func<Maybe<T>, Maybe<TOther>, TResult> result)
    {
        ThrowIfAnyNull(other, leftKey, rightKey, result);
        return Derive(SpillJoin(AsEnumerable(), _state.Spill, other, SpillOf(other), leftKey, rightKey, (l, r) => JoinAlgorithms.Full(l, r, leftKey, rightKey, result)), "FULL JOIN");
    }

    /// <summary>CROSS JOIN (produto cartesiano). A outra coleção é lida uma única vez por execução.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="result">Projeção de cada par.</param>
    /// <returns>Consulta sobre todos os pares.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var combinacoes = q.CrossJoin(departamentos, (f, d) =&gt; (f.Id, d.Id)).Count();   // CROSS JOIN: 5 x 3 = 15
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> CrossJoin<TOther, TResult>(IEnumerable<TOther> other, Func<T, TOther, TResult> result)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(result);
        return Derive(JoinAlgorithms.Cross(AsEnumerable(), other, result), "CROSS JOIN");
    }

    private static void ThrowIfAnyNull(object other, object leftKey, object rightKey, object result)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(leftKey);
        ArgumentNullException.ThrowIfNull(rightKey);
        ArgumentNullException.ThrowIfNull(result);
    }
}
