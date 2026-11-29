using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Operators;
using MemQuery.Internal.Predicates;

namespace MemQuery;

/// <summary>Operadores para colunas booleanas (<c>IS TRUE</c> / <c>IS FALSE</c>).</summary>
/// <example>
/// <code>
/// var ativos = q.Where(f =&gt; f.Ativo).IsTrue();             // WHERE Ativo IS TRUE (Ativo é bool?: NULL não entra)
/// var adultos = q.Where(f =&gt; f.Idade &gt;= 18).IsTrue();      // predicado C# como coluna booleana
/// </code>
/// </example>
public static class BoolConditionExtensions
{
    /// <summary><c>coluna IS TRUE</c>; aceita uma expressão booleana: <c>Where(e =&gt; e.Idade &gt; 18).IsTrue()</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna booleana.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var adultos = q.Where(f =&gt; f.Idade &gt;= 18).IsTrue();   // WHERE (Idade &gt;= 18) IS TRUE
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsTrue<T>(this ICondition<T, bool> condition)
    {
        return Test(condition, expected: true);
    }

    /// <summary><c>coluna IS FALSE</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna booleana.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var jovens = q.Where(f =&gt; f.Idade &gt;= 30).IsFalse();   // WHERE (Idade &gt;= 30) IS FALSE: Bruno e Diego
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsFalse<T>(this ICondition<T, bool> condition)
    {
        return Test(condition, expected: false);
    }

    /// <summary><c>coluna IS TRUE</c> para coluna anulável: <c>NULL IS TRUE</c> é <c>FALSE</c> (e <c>.Not().IsTrue()</c>, o <c>IS NOT TRUE</c>, inclui os nulos).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="bool"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ativos = q.Where(f =&gt; f.Ativo).IsTrue();   // WHERE Ativo IS TRUE: Ana, Bruno, Diego
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsTrue<T>(this ICondition<T, bool?> condition)
    {
        return Test(condition, expected: true);
    }

    /// <summary><c>coluna IS FALSE</c> para coluna anulável: <c>NULL</c> não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna <see cref="bool"/>?.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var inativos = q.Where(f =&gt; f.Ativo).IsFalse();   // WHERE Ativo IS FALSE: só o funcionário 4 (Carla tem NULL)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsFalse<T>(this ICondition<T, bool?> condition)
    {
        return Test(condition, expected: false);
    }

    /// <summary>
    /// Usa o teste de três valores da própria condição (nulo nunca é <c>UNKNOWN</c>, como no SQL). Implementações
    /// externas de <see cref="ICondition{T, TProp}"/> caem no <c>Satisfies</c>, em que nulo é <c>UNKNOWN</c>.
    /// </summary>
    private static Query<T> Test<T, TProp>(ICondition<T, TProp> condition, bool expected)
    {
        ArgumentNullException.ThrowIfNull(condition);
        if (condition is IBooleanTest<T> test)
        {
            return test.IsBoolean(expected);
        }

        var target = (TProp)(object)expected;
        return condition.Satisfies(new DelegateOperator<TProp>(v => EqualityComparer<TProp>.Default.Equals(v, target), expected ? "IS TRUE" : "IS FALSE"));
    }
}
