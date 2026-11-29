using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização em multimapas: várias linhas por chave, como <c>GROUP BY</c>. Chave repetida é o caso de uso, então
/// não há <see cref="DuplicateKeyPolicy"/>. Dentro de cada chave, as linhas ficam na ordem da consulta.
/// </summary>
/// <remarks>
/// <c>ToLookup</c> aceita a chave <c>NULL</c> como um grupo (como o <c>GROUP BY</c>); <c>ToMultiMap</c>, que é um
/// <see cref="Dictionary{TKey, TValue}"/>, lança <see cref="NullKeyException"/> (ADR 0019, D4).
/// </remarks>
/// <example>
/// <code>
/// var porIdade = q.ToMultiMap(f =&gt; f.Idade, f =&gt; f.Nome);
/// </code>
/// </example>
public static class MultiMapMaterializationExtensions
{
    /// <summary>Índice de grupos (<c>GROUP BY</c>), somente leitura; uma chave ausente devolve um grupo vazio. Cada chave guarda as próprias linhas, na ordem da consulta. A chave <c>NULL</c> forma um grupo, como no <c>GROUP BY</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <returns>Um <see cref="ILookup{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <example>
    /// <code>
    /// var porDepto = q.ToLookup(f =&gt; f.Departamento?.Nome);   // GROUP BY departamento.nome
    /// var semDepto = porDepto[null].Count();
    /// </code>
    /// </example>
    [Pure]
    public static ILookup<TKey, T> ToLookup<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        return query.To(new DelegateMaterializer<T, ILookup<TKey, T>>((rows, context) => Groups.Lookup(rows, keySelector, static row => row, context.EqualityFor<TKey>(null))));
    }

    /// <summary>Índice de grupos (<c>GROUP BY</c>), somente leitura; uma chave ausente devolve um grupo vazio. Cada chave guarda as próprias linhas, na ordem da consulta. A chave <c>NULL</c> forma um grupo, como no <c>GROUP BY</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="ILookup{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <example>
    /// <code>
    /// var porDepto = q.ToLookup(f =&gt; f.Departamento?.Nome);   // GROUP BY departamento.nome
    /// var semDepto = porDepto[null].Count();
    /// </code>
    /// </example>
    [Pure]
    public static ILookup<TKey, T> ToLookup<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        return query.To(new DelegateMaterializer<T, ILookup<TKey, T>>((rows, context) => Groups.Lookup(rows, keySelector, static row => row, context.EqualityFor(comparer))));
    }

    /// <summary>Índice de grupos (<c>GROUP BY</c>), somente leitura; uma chave ausente devolve um grupo vazio. Cada chave guarda o valor de <paramref name="valueSelector"/>, na ordem da consulta. A chave <c>NULL</c> forma um grupo, como no <c>GROUP BY</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="ILookup{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomesPorIdade = q.ToLookup(f =&gt; f.Idade, f =&gt; f.Nome);
    /// var de30 = nomesPorIdade[30].ToList();
    /// </code>
    /// </example>
    [Pure]
    public static ILookup<TKey, TValue> ToLookup<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return query.To(new DelegateMaterializer<T, ILookup<TKey, TValue>>((rows, context) => Groups.Lookup(rows, keySelector, valueSelector, context.EqualityFor<TKey>(null))));
    }

    /// <summary>Índice de grupos (<c>GROUP BY</c>), somente leitura; uma chave ausente devolve um grupo vazio. Cada chave guarda o valor de <paramref name="valueSelector"/>, na ordem da consulta. A chave <c>NULL</c> forma um grupo, como no <c>GROUP BY</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="ILookup{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomesPorIdade = q.ToLookup(f =&gt; f.Idade, f =&gt; f.Nome);
    /// var de30 = nomesPorIdade[30].ToList();
    /// </code>
    /// </example>
    [Pure]
    public static ILookup<TKey, TValue> ToLookup<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return query.To(new DelegateMaterializer<T, ILookup<TKey, TValue>>((rows, context) => Groups.Lookup(rows, keySelector, valueSelector, context.EqualityFor(comparer))));
    }

    /// <summary>Dicionário de listas (<c>GROUP BY</c> com <c>ARRAY_AGG</c>): só as chaves presentes, cada uma com a sua lista. Cada chave guarda as próprias linhas, na ordem da consulta. A chave <c>NULL</c> lança <see cref="NullKeyException"/>; use <c>ToLookup</c> para agrupá-la.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var porIdade = q.ToMultiMap(f =&gt; f.Idade);   // SELECT idade, ARRAY_AGG(f) ... GROUP BY idade
    /// var quantos = porIdade.Count;
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, IReadOnlyList<T>> ToMultiMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        return query.To(new DelegateMaterializer<T, Dictionary<TKey, IReadOnlyList<T>>>((rows, context) => Groups.MultiMap(rows, keySelector, static row => row, context.EqualityFor<TKey>(null))));
    }

    /// <summary>Dicionário de listas (<c>GROUP BY</c> com <c>ARRAY_AGG</c>): só as chaves presentes, cada uma com a sua lista. Cada chave guarda as próprias linhas, na ordem da consulta. A chave <c>NULL</c> lança <see cref="NullKeyException"/>; use <c>ToLookup</c> para agrupá-la.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var porIdade = q.ToMultiMap(f =&gt; f.Idade);   // SELECT idade, ARRAY_AGG(f) ... GROUP BY idade
    /// var quantos = porIdade.Count;
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, IReadOnlyList<T>> ToMultiMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        return query.To(new DelegateMaterializer<T, Dictionary<TKey, IReadOnlyList<T>>>((rows, context) => Groups.MultiMap(rows, keySelector, static row => row, context.EqualityFor(comparer))));
    }

    /// <summary>Dicionário de listas (<c>GROUP BY</c> com <c>ARRAY_AGG</c>): só as chaves presentes, cada uma com a sua lista. Cada chave guarda o valor de <paramref name="valueSelector"/>, na ordem da consulta. A chave <c>NULL</c> lança <see cref="NullKeyException"/>; use <c>ToLookup</c> para agrupá-la.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var nomesPorIdade = q.OrderBy(f =&gt; f.Nome).ToMultiMap(f =&gt; f.Idade, f =&gt; f.Nome);   // ARRAY_AGG(nome ORDER BY nome)
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, IReadOnlyList<TValue>> ToMultiMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return query.To(new DelegateMaterializer<T, Dictionary<TKey, IReadOnlyList<TValue>>>((rows, context) => Groups.MultiMap(rows, keySelector, valueSelector, context.EqualityFor<TKey>(null))));
    }

    /// <summary>Dicionário de listas (<c>GROUP BY</c> com <c>ARRAY_AGG</c>): só as chaves presentes, cada uma com a sua lista. Cada chave guarda o valor de <paramref name="valueSelector"/>, na ordem da consulta. A chave <c>NULL</c> lança <see cref="NullKeyException"/>; use <c>ToLookup</c> para agrupá-la.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TElement}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <example>
    /// <code>
    /// var nomesPorIdade = q.OrderBy(f =&gt; f.Nome).ToMultiMap(f =&gt; f.Idade, f =&gt; f.Nome);   // ARRAY_AGG(nome ORDER BY nome)
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, IReadOnlyList<TValue>> ToMultiMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return query.To(new DelegateMaterializer<T, Dictionary<TKey, IReadOnlyList<TValue>>>((rows, context) => Groups.MultiMap(rows, keySelector, valueSelector, context.EqualityFor(comparer))));
    }
}
