using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Joins;

namespace MemQuery;

// JOIN ... USING, NATURAL JOIN e APPLY/LATERAL.
public sealed partial class Query<T>
{
    /// <summary>
    /// <c>INNER JOIN outra USING (colunas)</c>: casa as linhas cujas propriedades de mesmo nome são iguais.
    /// </summary>
    /// <remarks>
    /// As colunas são propriedades públicas que existem, com o mesmo tipo, nos dois lados. Use <c>nameof</c> para
    /// manter a checagem do compilador. Uma coluna nula em qualquer lado impede a correspondência.
    /// </remarks>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="result">Projeção de cada par.</param>
    /// <param name="columns">Nomes das colunas comuns.</param>
    /// <returns>Consulta sobre os pares que casam.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando não há colunas ou alguma não existe nos dois lados com o mesmo tipo.</exception>
    /// <example>
    /// <code>
    /// var r = q.InnerJoinUsing(lotacoes, (f, l) =&gt; (f.Nome, l.Sala), nameof(Funcionario.DepartamentoId)).ToList();   // INNER JOIN Lotacao USING (DepartamentoId)
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(ColumnSetKey.TrimmingMessage)]
    public Query<TResult> InnerJoinUsing<TOther, TResult>(IEnumerable<TOther> other, Func<T, TOther, TResult> result, params string[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ColumnSetKey.Validate<T, TOther>(columns);
        return JoinOnColumns(other, result, columns, "INNER JOIN USING (" + string.Join(", ", columns) + ")");
    }

    /// <summary><c>LEFT JOIN outra USING (colunas)</c>: como <see cref="InnerJoinUsing"/>, mantendo as linhas sem par.</summary>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="result">Projeção; o lado direito chega como <see cref="Maybe{T}.None"/> quando não há par.</param>
    /// <param name="columns">Nomes das colunas comuns.</param>
    /// <returns>Consulta com todas as linhas da esquerda.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <exception cref="ArgumentException">Quando não há colunas ou alguma não existe nos dois lados com o mesmo tipo.</exception>
    /// <example>
    /// <code>
    /// var r = q.LeftJoinUsing(lotacoes, (f, l) =&gt; (f.Nome, l.HasValue), nameof(Funcionario.DepartamentoId)).ToList();   // LEFT JOIN Lotacao USING (DepartamentoId)
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(ColumnSetKey.TrimmingMessage)]
    public Query<TResult> LeftJoinUsing<TOther, TResult>(IEnumerable<TOther> other, Func<T, Maybe<TOther>, TResult> result, params string[] columns)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(columns);
        ColumnSetKey.Validate<T, TOther>(columns);
        return Derive(
            JoinAlgorithms.Left(AsEnumerable(), other, ColumnSetKey.Selector<T>(columns), ColumnSetKey.Selector<TOther>(columns), result),
            "LEFT JOIN USING (" + string.Join(", ", columns) + ")");
    }

    /// <summary>
    /// <c>NATURAL JOIN</c>: <c>USING</c> sobre todas as propriedades públicas de mesmo nome e tipo nos dois lados.
    /// </summary>
    /// <remarks>
    /// Como no SQL, sem nenhuma coluna em comum o <c>NATURAL JOIN</c> vira um <c>CROSS JOIN</c>. Prefira
    /// <see cref="InnerJoinUsing"/> quando os tipos podem ganhar propriedades novas: a junção muda junto.
    /// </remarks>
    /// <typeparam name="TOther">Tipo das linhas da outra coleção.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="other">Outra coleção.</param>
    /// <param name="result">Projeção de cada par.</param>
    /// <returns>Consulta sobre os pares que casam.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.NaturalJoin(lotacoes, (f, l) =&gt; (f.Nome, l.Sala)).ToList();   // NATURAL JOIN: casa pelas colunas de mesmo nome (DepartamentoId)
    /// </code>
    /// </example>
    [Pure]
    [RequiresUnreferencedCode(ColumnSetKey.TrimmingMessage)]
    public Query<TResult> NaturalJoin<TOther, TResult>(IEnumerable<TOther> other, Func<T, TOther, TResult> result)
    {
        var columns = ColumnSetKey.CommonColumns<T, TOther>();
        return columns.Count == 0
            ? CrossJoin(other, result)
            : JoinOnColumns(other, result, columns, "NATURAL JOIN");
    }

    /// <summary>
    /// <c>CROSS APPLY</c> / <c>CROSS JOIN LATERAL</c>: para cada linha, a subconsulta correlacionada; linhas cuja
    /// subconsulta é vazia (ou nula) saem do resultado.
    /// </summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="subquery">Subconsulta que pode usar a linha atual.</param>
    /// <param name="result">Projeção de cada par.</param>
    /// <returns>Consulta sobre os pares.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// // Os 2 itens mais caros de cada pedido (CROSS APPLY / JOIN LATERAL); o pedido sem itens some:
    /// var top2 = pedidos.CrossApply(p =&gt; p.Itens.AsQuery().OrderByDescending(i =&gt; i.Valor).Take(2), (p, i) =&gt; (p.Id, i.Produto)).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> CrossApply<TOther, TResult>(Func<T, IEnumerable<TOther>?> subquery, Func<T, TOther, TResult> result)
    {
        ArgumentNullException.ThrowIfNull(subquery);
        ArgumentNullException.ThrowIfNull(result);
        return Derive(AsEnumerable().SelectMany(row => subquery(row) ?? [], result), "CROSS APPLY");
    }

    /// <summary>
    /// <c>OUTER APPLY</c> / <c>LEFT JOIN LATERAL ... ON TRUE</c>: como <see cref="CrossApply"/>, mas a linha com
    /// subconsulta vazia aparece uma vez, com <see cref="Maybe{T}.None"/>.
    /// </summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <typeparam name="TResult">Tipo do resultado.</typeparam>
    /// <param name="subquery">Subconsulta que pode usar a linha atual.</param>
    /// <param name="result">Projeção de cada par.</param>
    /// <returns>Consulta com todas as linhas da esquerda.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// // O item mais caro de cada pedido (OUTER APPLY / LEFT JOIN LATERAL): o pedido 3 aparece sem item
    /// var maisCaro = pedidos.OuterApply(p =&gt; p.Itens.AsQuery().OrderByDescending(i =&gt; i.Valor).Take(1), (p, i) =&gt; (p.Id, i.HasValue)).ToList();
    /// </code>
    /// </example>
    [Pure]
    public Query<TResult> OuterApply<TOther, TResult>(Func<T, IEnumerable<TOther>?> subquery, Func<T, Maybe<TOther>, TResult> result)
    {
        ArgumentNullException.ThrowIfNull(subquery);
        ArgumentNullException.ThrowIfNull(result);
        return Derive(AsEnumerable().SelectMany(row => OuterRows(row, subquery(row), result)), "OUTER APPLY");
    }

    /// <summary>
    /// Subconsulta escalar: o único valor da consulta, <see cref="Maybe{T}.None"/> (<c>NULL</c>) quando não há linhas.
    /// </summary>
    /// <returns>O valor, ou ausente.</returns>
    /// <exception cref="CardinalityViolationException">Quando a consulta devolve mais de uma linha (erro também no SQL).</exception>
    /// <example>
    /// <code>
    /// Maybe&lt;decimal?&gt; teto = q.OrderByDescending(f =&gt; f.Salario, NullOrdering.Last).Select(f =&gt; f.Salario).Take(1).AsScalar();   // (SELECT ... FETCH FIRST 1 ROW ONLY)
    /// </code>
    /// </example>
    [Pure]
    public Maybe<T> AsScalar()
    {
        using var e = AsEnumerable().GetEnumerator();
        if (!e.MoveNext())
        {
            return Maybe<T>.None;
        }

        var value = e.Current;
        return e.MoveNext()
            ? throw new CardinalityViolationException("A subconsulta escalar devolveu mais de uma linha.")
            : Maybe<T>.Some(value);
    }

    private static IEnumerable<TResult> OuterRows<TOther, TResult>(T row, IEnumerable<TOther>? rows, Func<T, Maybe<TOther>, TResult> result)
    {
        var any = false;
        foreach (var other in rows ?? [])
        {
            any = true;
            yield return result(row, Maybe<TOther>.Some(other));
        }

        if (!any)
        {
            yield return result(row, Maybe<TOther>.None);
        }
    }

    [RequiresUnreferencedCode(ColumnSetKey.TrimmingMessage)]
    private Query<TResult> JoinOnColumns<TOther, TResult>(IEnumerable<TOther> other, Func<T, TOther, TResult> result, IReadOnlyList<string> columns, string operation)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(result);
        return Derive(JoinAlgorithms.Inner(AsEnumerable(), other, ColumnSetKey.Selector<T>(columns), ColumnSetKey.Selector<TOther>(columns), result), operation);
    }
}
