using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;
using MemQuery.Internal.Predicates;

namespace MemQuery;

// EXISTS / NOT EXISTS: subconsulta correlacionada que recebe a linha atual e devolve uma sequência.
//   .WhereExists(f => vendas.AsQuery().Where(v => v.FuncionarioId).EqualTo(f.Id))
public sealed partial class Query<T>
{
    /// <summary>AND EXISTS (subconsulta correlacionada).</summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <param name="subquery">Subconsulta que recebe a linha atual.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="subquery"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var gestores = q.WhereExists(g =&gt; funcionarios.Where(f =&gt; f.GerenteId == g.Id)).ToList();   // WHERE EXISTS (SELECT 1 FROM Funcionario f WHERE f.GerenteId = g.Id)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> WhereExists<TOther>(Func<T, IEnumerable<TOther>> subquery) => Exists(LogicalOperator.And, subquery, negate: false);

    /// <summary>AND NOT EXISTS (subconsulta correlacionada).</summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <param name="subquery">Subconsulta que recebe a linha atual.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="subquery"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semEquipe = q.WhereNotExists(g =&gt; funcionarios.Where(f =&gt; f.GerenteId == g.Id)).ToList();   // WHERE NOT EXISTS (...)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> WhereNotExists<TOther>(Func<T, IEnumerable<TOther>> subquery) => Exists(LogicalOperator.And, subquery, negate: true);

    /// <summary>OR EXISTS (subconsulta correlacionada).</summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <param name="subquery">Subconsulta que recebe a linha atual.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="subquery"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.Idade).LessThan(20).OrExists(g =&gt; funcionarios.Where(f =&gt; f.GerenteId == g.Id)).ToList();   // WHERE Idade &lt; 20 OR EXISTS (...)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> OrExists<TOther>(Func<T, IEnumerable<TOther>> subquery) => Exists(LogicalOperator.Or, subquery, negate: false);

    /// <summary>OR NOT EXISTS (subconsulta correlacionada).</summary>
    /// <typeparam name="TOther">Tipo das linhas da subconsulta.</typeparam>
    /// <param name="subquery">Subconsulta que recebe a linha atual.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="subquery"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var r = q.Where(f =&gt; f.Cargo).EqualTo("Gerente").OrNotExists(f =&gt; lotacoes.Where(l =&gt; l.DepartamentoId == f.DepartamentoId)).ToList();   // ... OR NOT EXISTS (...)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> OrNotExists<TOther>(Func<T, IEnumerable<TOther>> subquery) => Exists(LogicalOperator.Or, subquery, negate: true);

    private Query<T> Exists<TOther>(LogicalOperator op, Func<T, IEnumerable<TOther>> subquery, bool negate)
    {
        ArgumentNullException.ThrowIfNull(subquery);
        return negate
            ? Combine(op, new DelegatePredicate<T>(x => !subquery(x).Any(), "NOT EXISTS (subconsulta)"))
            : Combine(op, new DelegatePredicate<T>(x => subquery(x).Any(), "EXISTS (subconsulta)"));
    }
}
