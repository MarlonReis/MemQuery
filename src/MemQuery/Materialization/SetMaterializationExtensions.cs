using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.Contracts;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização em conjuntos: cada valor uma vez, como <c>SELECT DISTINCT</c>. Um <c>NULL</c> é guardado uma
/// vez, como no <c>DISTINCT</c> (ADR 0019, D4).
/// </summary>
/// <remarks>
/// <para>
/// Sem comparador informado, texto usa o COLLATE da consulta (<see cref="FluentQueryOptions.Collation"/>, ordinal
/// por padrão) e os demais tipos, o comparador padrão. Um comparador informado sempre vence.
/// </para>
/// <para>
/// <c>ToSet</c>, <c>ToImmutableSet</c> e <c>ToFrozenSet</c> não garantem ordem. <c>ToSortedSet</c> e
/// <c>ToImmutableSortedSet</c> ordenam pelo comparador; com os comparadores padrão, <c>NULL</c> vem primeiro.
/// Em <c>ToSet</c>, entre valores que o comparador considera iguais, fica o primeiro na ordem da consulta.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var departamentos = q.Select(f =&gt; f.Departamento?.Nome).ToSet();   // SELECT DISTINCT departamento.nome
/// </code>
/// </example>
public static class SetMaterializationExtensions
{
    /// <summary>Conjunto com hash (<c>SELECT DISTINCT</c>): busca, inclusão e remoção O(1); não garante ordem.</summary>
    /// <typeparam name="T">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="comparer">Igualdade dos valores; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>
    /// Um <see cref="HashSet{T}"/> novo. A capacidade cresce com os valores distintos, não com as linhas: um
    /// <c>DISTINCT</c> de 10 mil linhas com 50 valores não reserva espaço para 10 mil.
    /// </returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomes = q.Select(f =&gt; f.Nome).ToSet(StringComparer.OrdinalIgnoreCase);   // SELECT DISTINCT nome COLLATE ...
    /// var temAna = nomes.Contains("ANA");
    /// </code>
    /// </example>
    [Pure]
    public static HashSet<T> ToSet<T>(this Query<T> query, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, HashSet<T>>((rows, context) =>
        {
            var set = new HashSet<T>(context.EqualityFor(comparer));
            set.UnionWith(rows);
            return set;
        }));
    }

    /// <summary>Conjunto ordenado (árvore rubro-negra): valores distintos em ordem; busca O(log n), montagem O(n log n).</summary>
    /// <typeparam name="T">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="comparer">Ordem dos valores; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="SortedSet{T}"/> novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var idades = q.Select(f =&gt; f.Idade).ToSortedSet();   // SELECT DISTINCT idade ORDER BY idade
    /// var menor = idades.Min;
    /// </code>
    /// </example>
    [Pure]
    public static SortedSet<T> ToSortedSet<T>(this Query<T> query, IComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, SortedSet<T>>((rows, context) => new SortedSet<T>(rows, context.OrderFor(comparer))));
    }

    /// <summary>Conjunto imutável com hash: cada alteração devolve um conjunto novo; não garante ordem.</summary>
    /// <typeparam name="T">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="comparer">Igualdade dos valores; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="ImmutableHashSet{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.Collections.Immutable;
    ///
    /// ImmutableHashSet&lt;int&gt; idades = q.Select(f =&gt; f.Idade).ToImmutableSet();
    /// var comNova = idades.Add(99);   // idades não muda
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableHashSet<T> ToImmutableSet<T>(this Query<T> query, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableHashSet<T>>((rows, context) => ImmutableHashSet.CreateRange(context.EqualityFor(comparer), rows)));
    }

    /// <summary>Conjunto imutável ordenado: valores distintos em ordem; cada alteração devolve um conjunto novo.</summary>
    /// <typeparam name="T">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="comparer">Ordem dos valores; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="ImmutableSortedSet{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomes = q.Where(f =&gt; f.Nome).IsNotNull().Select(f =&gt; f.Nome!).ToImmutableSortedSet();   // SELECT DISTINCT nome ... ORDER BY nome
    /// var primeiro = nomes[0];
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableSortedSet<T> ToImmutableSortedSet<T>(this Query<T> query, IComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableSortedSet<T>>((rows, context) => ImmutableSortedSet.CreateRange(context.OrderFor(comparer), rows)));
    }

    /// <summary>
    /// Conjunto congelado: montagem mais cara, leitura mais rápida que <see cref="HashSet{T}"/>. Para conjuntos
    /// montados uma vez e consultados muitas (tabelas de referência, listas de permissões).
    /// </summary>
    /// <typeparam name="T">Tipo dos valores.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="comparer">Igualdade dos valores; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <returns>Um <see cref="FrozenSet{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.Collections.Frozen;
    ///
    /// FrozenSet&lt;string?&gt; departamentos = q.Select(f =&gt; f.Departamento?.Nome).ToFrozenSet();
    /// var existeTi = departamentos.Contains("TI");
    /// </code>
    /// </example>
    [Pure]
    public static FrozenSet<T> ToFrozenSet<T>(this Query<T> query, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, FrozenSet<T>>((rows, context) => FrozenSet.ToFrozenSet(rows, context.EqualityFor(comparer))));
    }
}
