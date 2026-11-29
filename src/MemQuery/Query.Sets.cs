using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;

namespace MemQuery;

// Operações de conjunto. Aceitam qualquer IEnumerable<T>, inclusive outra Query<T>.
// Por padrão, textos são comparados de forma ordinal e os demais tipos por EqualityComparer<T>.Default
// (classes comuns comparam por referência; use records ou informe um comparador).
public sealed partial class Query<T>
{
    /// <summary>UNION (sem duplicados).</summary>
    /// <param name="other">Outra sequência.</param>
    /// <param name="comparer">Comparador de igualdade opcional.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var idades = q.Select(f =&gt; f.Idade).Union([18, 19, 40]).ToList();   // UNION: sem repetidos
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Union(IEnumerable<T> other, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Derive(AsEnumerable().Union(other, comparer ?? Comparers<T>.Equality), "UNION");
    }

    /// <summary>UNION ALL (mantém duplicados).</summary>
    /// <param name="other">Outra sequência.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var idades = q.Select(f =&gt; f.Idade).UnionAll([18, 19]).ToList();   // UNION ALL: mantém repetidos
    /// </code>
    /// </example>
    [Pure]
    public Query<T> UnionAll(IEnumerable<T> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Derive(AsEnumerable().Concat(other), "UNION ALL");
    }

    /// <summary>INTERSECT (sem duplicados).</summary>
    /// <param name="other">Outra sequência.</param>
    /// <param name="comparer">Comparador de igualdade opcional.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comuns = q.Select(f =&gt; f.Idade).Intersect([19, 31, 50]).ToList();   // INTERSECT: 31, 19
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Intersect(IEnumerable<T> other, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Derive(AsEnumerable().Intersect(other, comparer ?? Comparers<T>.Equality), "INTERSECT");
    }

    /// <summary>EXCEPT (sem duplicados).</summary>
    /// <param name="other">Outra sequência.</param>
    /// <param name="comparer">Comparador de igualdade opcional.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var outras = q.Select(f =&gt; f.Idade).Except([31]).ToList();   // EXCEPT: 40, 25, 19
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Except(IEnumerable<T> other, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Derive(AsEnumerable().Except(other, comparer ?? Comparers<T>.Equality), "EXCEPT");
    }

    /// <summary>
    /// <c>INTERSECT ALL</c>: mantém duplicados. Uma linha que aparece <c>m</c> vezes aqui e <c>n</c> vezes na outra
    /// sequência aparece <c>min(m, n)</c> vezes, na ordem desta consulta. <c>NULL</c> é igual a <c>NULL</c>.
    /// </summary>
    /// <param name="other">Outra sequência.</param>
    /// <param name="comparer">Comparador de igualdade opcional.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comuns = q.Select(f =&gt; f.Idade).IntersectAll([31, 31, 31]).ToList();   // INTERSECT ALL: 31, 31 (mínimo das ocorrências)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> IntersectAll(IEnumerable<T> other, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        var equality = comparer ?? Comparers<T>.Equality;
        return Derive(MultisetRows(other, equality, keepWhenTaken: true), "INTERSECT ALL");
    }

    /// <summary>
    /// <c>EXCEPT ALL</c>: mantém duplicados. Uma linha que aparece <c>m</c> vezes aqui e <c>n</c> vezes na outra
    /// sequência aparece <c>max(m − n, 0)</c> vezes, na ordem desta consulta.
    /// </summary>
    /// <param name="other">Outra sequência.</param>
    /// <param name="comparer">Comparador de igualdade opcional.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="other"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var sobra = q.Select(f =&gt; f.Idade).ExceptAll([31]).ToList();   // EXCEPT ALL: tira uma ocorrência de 31; a outra fica
    /// </code>
    /// </example>
    [Pure]
    public Query<T> ExceptAll(IEnumerable<T> other, IEqualityComparer<T>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        var equality = comparer ?? Comparers<T>.Equality;
        return Derive(MultisetRows(other, equality, keepWhenTaken: false), "EXCEPT ALL");
    }

    private IEnumerable<T> MultisetRows(IEnumerable<T> other, IEqualityComparer<T> comparer, bool keepWhenTaken)
    {
        var counts = new Multiset<T>(other, comparer);
        foreach (var row in AsEnumerable())
        {
            if (counts.TryTake(row) == keepWhenTaken)
            {
                yield return row;
            }
        }
    }

    /// <summary>INSERT funcional: nova consulta com <paramref name="item"/> no fim (a fonte não muda).</summary>
    /// <param name="item">Linha acrescentada.</param>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var comNovo = estoque.AsQuery().Append(new Item("Z9", 1)).ToList();   // ... UNION ALL SELECT 'Z9', 1 (consulta, não DML)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Append(T item) => Derive(AsEnumerable().Append(item), "INSERT");

    /// <summary>INSERT funcional: nova consulta com <paramref name="item"/> no início (a fonte não muda).</summary>
    /// <param name="item">Linha acrescentada.</param>
    /// <returns>Nova consulta.</returns>
    /// <example>
    /// <code>
    /// var comNovo = estoque.AsQuery().Prepend(new Item("A0", 1)).ToList();   // a linha vem primeiro
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Prepend(T item) => Derive(AsEnumerable().Prepend(item), "INSERT");
}
