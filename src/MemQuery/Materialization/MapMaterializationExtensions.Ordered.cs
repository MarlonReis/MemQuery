#if NET9_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Materialization;

namespace MemQuery;

public static partial class MapMaterializationExtensions
{
    /// <summary>
    /// Dicionário que guarda a ordem da consulta (.NET 9 ou superior): busca O(1) e enumeração na ordem do
    /// <c>ORDER BY</c>. Uma entrada por linha, com a própria linha como valor.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="OrderedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave.</exception>
    /// <example>
    /// <code>
    /// #if NET9_0_OR_GREATER
    /// var ranking = q.OrderByDescending(f =&gt; f.Salario).ToOrderedMap(f =&gt; f.Id);
    /// var maiorSalario = ranking.GetAt(0).Value;
    /// #endif
    /// </code>
    /// </example>
    [Pure]
    public static OrderedDictionary<TKey, T> ToOrderedMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToOrderedMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>
    /// Dicionário que guarda a ordem da consulta (.NET 9 ou superior). Com <see cref="DuplicateKeyPolicy.KeepLast"/>,
    /// a entrada fica na posição da primeira ocorrência, com o valor da última (como um <c>UPSERT</c>).
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida.</param>
    /// <returns>Um <see cref="OrderedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// #if NET9_0_OR_GREATER
    /// var primeiraPorIdade = q.OrderBy(f =&gt; f.Nome).ToOrderedMap(f =&gt; f.Idade, null, DuplicateKeyPolicy.KeepFirst);
    /// #endif
    /// </code>
    /// </example>
    [Pure]
    public static OrderedDictionary<TKey, T> ToOrderedMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new OrderedDictionary<TKey, T>(c.CountHint ?? 0, c.EqualityFor(comparer)), Keyed.Same<TKey, T, OrderedDictionary<TKey, T>>);

    /// <summary>Dicionário que guarda a ordem da consulta (.NET 9 ou superior), com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="OrderedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave.</exception>
    /// <example>
    /// <code>
    /// #if NET9_0_OR_GREATER
    /// var salarios = q.OrderBy(f =&gt; f.Nome).ToOrderedMap(f =&gt; f.Id, f =&gt; f.Salario);
    /// #endif
    /// </code>
    /// </example>
    [Pure]
    public static OrderedDictionary<TKey, TValue> ToOrderedMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToOrderedMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário que guarda a ordem da consulta (.NET 9 ou superior), com o valor de <paramref name="valueSelector"/>, comparador e política de duplicatas.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida.</param>
    /// <returns>Um <see cref="OrderedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// #if NET9_0_OR_GREATER
    /// var ultimoNomePorIdade = q.OrderBy(f =&gt; f.Id).ToOrderedMap(f =&gt; f.Idade, f =&gt; f.Nome, null, DuplicateKeyPolicy.KeepLast);
    /// #endif
    /// </code>
    /// </example>
    [Pure]
    public static OrderedDictionary<TKey, TValue> ToOrderedMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new OrderedDictionary<TKey, TValue>(c.CountHint ?? 0, c.EqualityFor(comparer)), Keyed.Same<TKey, TValue, OrderedDictionary<TKey, TValue>>);
}
#endif
