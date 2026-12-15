using System;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Operators;

namespace MemQuery;

/// <summary>
/// Operadores para colunas <see cref="Guid"/>: o "vazio" é <see cref="Guid.Empty"/>
/// (<c>00000000-0000-0000-0000-000000000000</c>), o valor que fica num identificador nunca atribuído.
/// </summary>
/// <example>
/// <code>
/// var ids = new[] { Guid.Empty, Guid.NewGuid() }.AsQuery();
/// var semId = ids.Where(g =&gt; g).IsEmpty().Count();   // WHERE g = '00000000-0000-0000-0000-000000000000': 1
/// </code>
/// </example>
public static class GuidConditionExtensions
{
    private const string EmptySql = "'00000000-0000-0000-0000-000000000000'";

    /// <summary><c>coluna = '00000000-0000-0000-0000-000000000000'</c> (<see cref="Guid.Empty"/>). Caminho ausente não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new[] { Guid.Empty, Guid.NewGuid() }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsEmpty().Count();   // WHERE g = '00000000-...': 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsEmpty<T>(this ICondition<T, Guid> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<Guid>(static v => v == Guid.Empty, "= " + EmptySql));
    }

    /// <summary><c>coluna &lt;&gt; '00000000-0000-0000-0000-000000000000'</c>. Caminho ausente não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new[] { Guid.Empty, Guid.NewGuid() }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNotEmpty().Count();   // WHERE g &lt;&gt; '00000000-...': 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotEmpty<T>(this ICondition<T, Guid> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<Guid>(static v => v != Guid.Empty, "<> " + EmptySql));
    }

    /// <summary><c>(coluna IS NULL OR coluna = '00000000-0000-0000-0000-000000000000')</c>: nunca é <c>UNKNOWN</c>; caminho ausente conta como nulo.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new[] { Guid.Empty, Guid.NewGuid() }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNullOrEmpty().Count();   // WHERE (g IS NULL OR g = '00000000-...'): 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrEmpty<T>(this ICondition<T, Guid> condition)
        => NullOrConditions.IsNullOr(condition, static v => v == Guid.Empty, "{0} = " + EmptySql, "{0} <> " + EmptySql, negate: false);

    /// <summary><c>(coluna IS NOT NULL AND coluna &lt;&gt; '00000000-0000-0000-0000-000000000000')</c>: nunca é <c>UNKNOWN</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new[] { Guid.Empty, Guid.NewGuid() }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNotNullOrEmpty().Count();   // WHERE (g IS NOT NULL AND g &lt;&gt; '00000000-...'): 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrEmpty<T>(this ICondition<T, Guid> condition)
        => NullOrConditions.IsNullOr(condition, static v => v == Guid.Empty, "{0} = " + EmptySql, "{0} <> " + EmptySql, negate: true);

    /// <summary><c>coluna = '00000000-0000-0000-0000-000000000000'</c> (<see cref="Guid.Empty"/>). Nulo não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new Guid?[] { Guid.Empty, Guid.NewGuid(), null }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsEmpty().Count();   // WHERE g = '00000000-...': 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsEmpty<T>(this ICondition<T, Guid?> condition)
    {
        // O operador nunca recebe NULL (a lógica de três valores resolve o nulo antes): comparar o Value evita o teste de
        // HasValue do "==" anulável, um ramo que nenhuma entrada alcança.
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<Guid?>(static v => v!.Value == Guid.Empty, "= " + EmptySql));
    }

    /// <summary><c>coluna &lt;&gt; '00000000-0000-0000-0000-000000000000'</c>. Nulo não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new Guid?[] { Guid.Empty, Guid.NewGuid(), null }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNotEmpty().Count();   // WHERE g &lt;&gt; '00000000-...': 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotEmpty<T>(this ICondition<T, Guid?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<Guid?>(static v => v!.Value != Guid.Empty, "<> " + EmptySql));
    }

    /// <summary><c>(coluna IS NULL OR coluna = '00000000-0000-0000-0000-000000000000')</c>: nunca é <c>UNKNOWN</c>; caminho ausente conta como nulo.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new Guid?[] { Guid.Empty, Guid.NewGuid(), null }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNullOrEmpty().Count();   // WHERE (g IS NULL OR g = '00000000-...'): 2
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrEmpty<T>(this ICondition<T, Guid?> condition)
        => NullOrConditions.IsNullOr(condition, static v => v!.Value == Guid.Empty, "{0} = " + EmptySql, "{0} <> " + EmptySql, negate: false);

    /// <summary><c>(coluna IS NOT NULL AND coluna &lt;&gt; '00000000-0000-0000-0000-000000000000')</c>: nunca é <c>UNKNOWN</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="Guid"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ids = new Guid?[] { Guid.Empty, Guid.NewGuid(), null }.AsQuery();
    /// var r = ids.Where(g =&gt; g).IsNotNullOrEmpty().Count();   // WHERE (g IS NOT NULL AND g &lt;&gt; '00000000-...'): 1
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrEmpty<T>(this ICondition<T, Guid?> condition)
        => NullOrConditions.IsNullOr(condition, static v => v!.Value == Guid.Empty, "{0} = " + EmptySql, "{0} <> " + EmptySql, negate: true);
}
