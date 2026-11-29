using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização em mapas: uma entrada por chave, como uma tabela com <c>UNIQUE(chave)</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Chave <c>NULL</c> lança <see cref="NullKeyException"/> (SQLSTATE 23502). Para descartar essas linhas, filtre
/// antes com <c>.Where(chave).IsNotNull()</c>; para agrupá-las, use <c>ToLookup</c> (ADR 0019, D4).</item>
/// <item>Chave repetida segue <see cref="DuplicateKeyPolicy"/>: por padrão lança <see cref="DuplicateKeyException"/>
/// (SQLSTATE 23505), com a chave em texto seguro e a posição da linha (D3).</item>
/// <item>Sem comparador informado, chaves de texto usam o COLLATE da consulta (<see cref="FluentQueryOptions.Collation"/>).</item>
/// <item>Só <c>ToSortedMap</c>, <c>ToSortedList</c> (pela chave) e <c>ToOrderedMap</c> (pela consulta, net9+) têm ordem garantida.</item>
/// </list>
/// </remarks>
/// <example>
/// <code>
/// var porId = q.ToMap(f =&gt; f.Id);
/// var primeiraPorIdade = q.OrderBy(f =&gt; f.Id).ToMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);
/// </code>
/// </example>
public static partial class MapMaterializationExtensions
{
    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToMap(f =&gt; f.Id);   // SELECT * FROM funcionarios, com UNIQUE(id)
    /// var ana = porId[1];
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, T> ToMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, T> ToMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToMap(f =&gt; f.Id);   // SELECT * FROM funcionarios, com UNIQUE(id)
    /// var ana = porId[1];
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, T> ToMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new Dictionary<TKey, T>(c.CountHint ?? 0, c.EqualityFor(comparer)), Keyed.Same<TKey, T, Dictionary<TKey, T>>);

    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var salarioPorId = q.ToMap(f =&gt; f.Id, f =&gt; f.Salario);   // SELECT id, salario ... UNIQUE(id)
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, TValue> ToMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, TValue> ToMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário (hash): busca O(1); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="Dictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var salarioPorId = q.ToMap(f =&gt; f.Id, f =&gt; f.Salario);   // SELECT id, salario ... UNIQUE(id)
    /// </code>
    /// </example>
    [Pure]
    public static Dictionary<TKey, TValue> ToMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new Dictionary<TKey, TValue>(c.CountHint ?? 0, c.EqualityFor(comparer)), Keyed.Same<TKey, TValue, Dictionary<TKey, TValue>>);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToSortedMap(f =&gt; f.Id);   // as chaves saem em ordem
    /// var primeiro = porId.First().Value;
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, T> ToSortedMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToSortedMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToSortedMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, T> ToSortedMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToSortedMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Ordem das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToSortedMap(f =&gt; f.Id);   // as chaves saem em ordem
    /// var primeiro = porId.First().Value;
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, T> ToSortedMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new SortedDictionary<TKey, T>(c.OrderFor(comparer)), Keyed.Same<TKey, T, SortedDictionary<TKey, T>>);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToSortedMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, TValue> ToSortedMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToSortedMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToSortedMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, TValue> ToSortedMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToSortedMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário ordenado pela chave (árvore): busca e inclusão O(log n). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Ordem das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToSortedMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static SortedDictionary<TKey, TValue> ToSortedMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new SortedDictionary<TKey, TValue>(c.OrderFor(comparer)), Keyed.Same<TKey, TValue, SortedDictionary<TKey, TValue>>);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var porId = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Id);   // já ordenada: montagem O(n)
    /// var segundo = porId.Values[1];
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, T> ToSortedList<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToSortedList(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, T> ToSortedList<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToSortedList(query, keySelector, null, duplicates);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Ordem das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var porId = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Id);   // já ordenada: montagem O(n)
    /// var segundo = porId.Values[1];
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, T> ToSortedList<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new SortedList<TKey, T>(c.CountHint ?? 0, c.OrderFor(comparer)), Keyed.Same<TKey, T, SortedList<TKey, T>>);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, TValue> ToSortedList<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToSortedList(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, TValue> ToSortedList<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToSortedList(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Lista ordenada pela chave (arrays): pouca memória e busca O(log n); inclusão fora de ordem é O(n), então a montagem vai de O(n) (consulta já ordenada pela chave) a O(n²). Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Ordem das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="SortedList{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.OrderBy(f =&gt; f.Id).ToSortedList(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static SortedList<TKey, TValue> ToSortedList<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new SortedList<TKey, TValue>(c.CountHint ?? 0, c.OrderFor(comparer)), Keyed.Same<TKey, TValue, SortedList<TKey, TValue>>);

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToImmutableMap(f =&gt; f.Id);
    /// var semAna = porId.Remove(1);   // porId não muda
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, T> ToImmutableMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToImmutableMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToImmutableMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, T> ToImmutableMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToImmutableMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var porId = q.ToImmutableMap(f =&gt; f.Id);
    /// var semAna = porId.Remove(1);   // porId não muda
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, T> ToImmutableMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => ImmutableDictionary.CreateBuilder<TKey, T>(c.EqualityFor(comparer)), (d, _) => ((ImmutableDictionary<TKey, T>.Builder)d).ToImmutable());

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToImmutableMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, TValue> ToImmutableMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToImmutableMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToImmutableMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, TValue> ToImmutableMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToImmutableMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário imutável (hash): cada alteração devolve um dicionário novo; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ImmutableDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToImmutableMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableDictionary<TKey, TValue> ToImmutableMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => ImmutableDictionary.CreateBuilder<TKey, TValue>(c.EqualityFor(comparer)), (d, _) => ((ImmutableDictionary<TKey, TValue>.Builder)d).ToImmutable());

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// using System.Collections.Frozen;
    ///
    /// FrozenDictionary&lt;int, Funcionario&gt; porId = q.ToFrozenMap(f =&gt; f.Id);
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, T> ToFrozenMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToFrozenMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToFrozenMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, T> ToFrozenMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToFrozenMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// using System.Collections.Frozen;
    ///
    /// FrozenDictionary&lt;int, Funcionario&gt; porId = q.ToFrozenMap(f =&gt; f.Id);
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, T> ToFrozenMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new Dictionary<TKey, T>(c.CountHint ?? 0, c.EqualityFor(comparer)), (d, c) => FrozenDictionary.ToFrozenDictionary((Dictionary<TKey, T>)d, c.EqualityFor(comparer)));

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToFrozenMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, TValue> ToFrozenMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToFrozenMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToFrozenMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, TValue> ToFrozenMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToFrozenMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário congelado: montagem mais cara, leitura mais rápida que <see cref="Dictionary{TKey, TValue}"/>; para tabelas montadas uma vez e lidas muitas. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="FrozenDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToFrozenMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static FrozenDictionary<TKey, TValue> ToFrozenMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new Dictionary<TKey, TValue>(c.CountHint ?? 0, c.EqualityFor(comparer)), (d, c) => FrozenDictionary.ToFrozenDictionary((Dictionary<TKey, TValue>)d, c.EqualityFor(comparer)));

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// IReadOnlyDictionary&lt;int, Funcionario&gt; porId = q.ToReadOnlyMap(f =&gt; f.Id);
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, T> ToReadOnlyMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToReadOnlyMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToReadOnlyMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, T> ToReadOnlyMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToReadOnlyMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// IReadOnlyDictionary&lt;int, Funcionario&gt; porId = q.ToReadOnlyMap(f =&gt; f.Id);
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, T> ToReadOnlyMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new Dictionary<TKey, T>(c.CountHint ?? 0, c.EqualityFor(comparer)), (d, _) => new ReadOnlyDictionary<TKey, T>(d));

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToReadOnlyMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, TValue> ToReadOnlyMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToReadOnlyMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToReadOnlyMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, TValue> ToReadOnlyMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToReadOnlyMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário somente leitura (uma cópia que ninguém pode alterar); não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ReadOnlyDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToReadOnlyMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyDictionary<TKey, TValue> ToReadOnlyMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new Dictionary<TKey, TValue>(c.CountHint ?? 0, c.EqualityFor(comparer)), (d, _) => new ReadOnlyDictionary<TKey, TValue>(d));

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var cache = q.ToConcurrentMap(f =&gt; f.Id);
    /// var mesmo = cache.GetOrAdd(1, _ =&gt; throw new InvalidOperationException());
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, T> ToConcurrentMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector)
        where TKey : notnull
        => ToConcurrentMap(query, keySelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToConcurrentMap(f =&gt; f.Idade, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, T> ToConcurrentMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToConcurrentMap(query, keySelector, null, duplicates);

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com a própria linha como valor.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var cache = q.ToConcurrentMap(f =&gt; f.Id);
    /// var mesmo = cache.GetOrAdd(1, _ =&gt; throw new InvalidOperationException());
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, T> ToConcurrentMap<T, TKey>(this Query<T> query, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, static row => row, duplicates, c => new ConcurrentDictionary<TKey, T>(Environment.ProcessorCount, Math.Max(c.CountHint ?? 0, 31), c.EqualityFor(comparer)), Keyed.Same<TKey, T, ConcurrentDictionary<TKey, T>>);

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e a chave repete.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToConcurrentMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, TValue> ToConcurrentMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector)
        where TKey : notnull
        => ToConcurrentMap(query, keySelector, valueSelector, null, DuplicateKeyPolicy.Throw);

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var unica = q.OrderBy(f =&gt; f.Id).ToConcurrentMap(f =&gt; f.Idade, f =&gt; f.Nome, DuplicateKeyPolicy.KeepFirst);   // a primeira linha de cada idade
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, TValue> ToConcurrentMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => ToConcurrentMap(query, keySelector, valueSelector, null, duplicates);

    /// <summary>Dicionário concorrente: leituras e escritas seguras de várias threads; não garante ordem. Uma entrada por linha, com o valor de <paramref name="valueSelector"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TKey">Tipo da chave.</typeparam>
    /// <typeparam name="TValue">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="keySelector">Chave de cada linha; <c>NULL</c> é erro.</param>
    /// <param name="valueSelector">Valor guardado para cada linha.</param>
    /// <param name="comparer">Igualdade das chaves; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="duplicates">O que fazer com chave repetida. Padrão: <see cref="DuplicateKeyPolicy.Throw"/>.</param>
    /// <returns>Um <see cref="ConcurrentDictionary{TKey, TValue}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou um seletor é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="duplicates"/> não é um valor definido.</exception>
    /// <exception cref="NullKeyException">Quando uma linha tem chave <c>NULL</c>.</exception>
    /// <exception cref="DuplicateKeyException">Quando duas linhas têm a mesma chave e <paramref name="duplicates"/> é <see cref="DuplicateKeyPolicy.Throw"/>.</exception>
    /// <example>
    /// <code>
    /// var nomePorId = q.ToConcurrentMap(f =&gt; f.Id, f =&gt; f.Nome);
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentDictionary<TKey, TValue> ToConcurrentMap<T, TKey, TValue>(this Query<T> query, Func<T, TKey> keySelector, Func<T, TValue> valueSelector, IEqualityComparer<TKey>? comparer, DuplicateKeyPolicy duplicates)
        where TKey : notnull
        => Keyed.Map(query, keySelector, valueSelector, duplicates, c => new ConcurrentDictionary<TKey, TValue>(Environment.ProcessorCount, Math.Max(c.CountHint ?? 0, 31), c.EqualityFor(comparer)), Keyed.Same<TKey, TValue, ConcurrentDictionary<TKey, TValue>>);
}
