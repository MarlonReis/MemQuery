using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Operators;

namespace MemQuery;

/// <summary>
/// Operadores para colunas de coleção (<c>CARDINALITY</c> do SQL): vazia, nula ou vazia, contagem. Valem para qualquer
/// coluna cujo tipo seja uma classe que implementa <see cref="IEnumerable{T}"/>: arrays, <see cref="List{T}"/>,
/// <see cref="IReadOnlyList{T}"/>, <see cref="HashSet{T}"/>, <see cref="Dictionary{TKey, TValue}"/>...
/// </summary>
/// <remarks>
/// <para>Coleções que são <see langword="struct"/> (como <c>ImmutableArray&lt;T&gt;</c>) não entram pela covariância de
/// <see cref="ICondition{T, TProp}"/>: converta a coluna, por exemplo <c>Where(p =&gt; (IEnumerable&lt;int&gt;)p.Notas)</c>.</para>
/// <para>Uma coluna <see cref="string"/> também é <c>IEnumerable&lt;char&gt;</c>, mas os operadores de texto
/// (<see cref="TextConditionExtensions"/>) têm precedência na resolução de sobrecarga.</para>
/// <para>A contagem usa <see cref="Enumerable.Count{TSource}(IEnumerable{TSource})"/>: coleções materializadas respondem sem
/// percorrer os itens; uma sequência preguiçosa é percorrida a cada avaliação.</para>
/// </remarks>
/// <example>
/// <code>
/// var semTelefone = q.Where(f =&gt; f.Telefones).IsNullOrEmpty().Count();   // WHERE (Telefones IS NULL OR CARDINALITY(Telefones) = 0): 3
/// var doisTelefones = q.Where(f =&gt; f.Telefones).HasCount(2).ToList();    // WHERE CARDINALITY(Telefones) = 2: Ana
/// </code>
/// </example>
public static class CollectionConditionExtensions
{
    /// <summary><c>CARDINALITY(coluna) = 0</c>: coleção sem itens. Nula não passa.</summary>
    /// <remarks>Nula é <c>UNKNOWN</c>, como em toda comparação: para tratar nula como vazia, use <see cref="IsNullOrEmpty{T, TItem}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var listaVazia = q.Where(f =&gt; f.Telefones).IsEmpty().ToList();   // WHERE CARDINALITY(Telefones) = 0: só o funcionário 4 (NULL não entra)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsEmpty<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<IEnumerable<TItem>?>(static v => !v!.Any(), "CARDINALITY = 0"));
    }

    /// <summary><c>CARDINALITY(coluna) &gt; 0</c>: coleção com ao menos um item. Nula não passa.</summary>
    /// <remarks>Nula é <c>UNKNOWN</c>, como em toda comparação; o resultado é o mesmo de <see cref="IsNotNullOrEmpty{T, TItem}"/>, exceto com <c>Not()</c>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comTelefone = q.Where(f =&gt; f.Telefones).IsNotEmpty().ToList();   // WHERE CARDINALITY(Telefones) &gt; 0: Ana e Bruno
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotEmpty<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<IEnumerable<TItem>?>(static v => v!.Any(), "CARDINALITY > 0"));
    }

    /// <summary>
    /// <c>(coluna IS NULL OR CARDINALITY(coluna) = 0)</c>: coleção nula, ausente ou sem itens. Nunca é <c>UNKNOWN</c>.
    /// </summary>
    /// <remarks>Com <c>Not()</c>, vira <see cref="IsNotNullOrEmpty{T, TItem}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semTelefone = q.Where(f =&gt; f.Telefones).IsNullOrEmpty().ToList();   // Carla, o funcionário 4 e Diego
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrEmpty<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition)
        => NullOrConditions.IsNullOr(condition, static v => !v!.Any(), "CARDINALITY({0}) = 0", "CARDINALITY({0}) > 0", negate: false);

    /// <summary>
    /// <c>(coluna IS NOT NULL AND CARDINALITY(coluna) &gt; 0)</c>, o contrário de <see cref="IsNullOrEmpty{T, TItem}"/>:
    /// nunca é <c>UNKNOWN</c>.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comItens = pedidos.Where(p =&gt; p.Itens).IsNotNullOrEmpty().Count();   // WHERE (Itens IS NOT NULL AND CARDINALITY(Itens) &gt; 0)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrEmpty<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition)
        => NullOrConditions.IsNullOr(condition, static v => !v!.Any(), "CARDINALITY({0}) = 0", "CARDINALITY({0}) > 0", negate: true);

    /// <summary><c>CARDINALITY(coluna) = quantidade</c>. Nula não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <param name="count">Quantidade exata de itens.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var umTelefone = q.Where(f =&gt; f.Telefones).HasCount(1).ToList();   // WHERE CARDINALITY(Telefones) = 1: Bruno
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> HasCount<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition, int count)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return condition.Satisfies(new DelegateOperator<IEnumerable<TItem>?>(v => v!.Count() == count, $"CARDINALITY = {count}"));
    }

    /// <summary>
    /// <c>CARDINALITY(coluna) BETWEEN min AND max</c> (inclusivo; com <c>min &gt; max</c> nada é verdadeiro, como no
    /// <c>BETWEEN</c>). Nula não passa.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TItem">Tipo dos itens da coleção.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de coleção.</param>
    /// <param name="min">Quantidade mínima.</param>
    /// <param name="max">Quantidade máxima.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="min"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var ateDois = q.Where(f =&gt; f.Telefones).HasCountBetween(1, 2).Count();   // WHERE CARDINALITY(Telefones) BETWEEN 1 AND 2: 2
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> HasCountBetween<T, TItem>(this ICondition<T, IEnumerable<TItem>?> condition, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        return condition.Satisfies(new DelegateOperator<IEnumerable<TItem>?>(v => Between(v!.Count(), min, max), $"CARDINALITY BETWEEN {min} AND {max}"));
    }

    private static bool Between(int count, int min, int max) => count >= min && count <= max;
}
