using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Materialização em listas e arrays: todas preservam a ordem da consulta (<c>ORDER BY</c>) e executam a consulta
/// uma única vez. Custo O(n), com a capacidade pré-alocada quando a contagem é conhecida.
/// </summary>
/// <remarks>
/// <c>ToList</c> e <c>ToArray</c> sobre <see cref="Query{T}"/> são mais específicos que os do LINQ e por isso são
/// escolhidos pelo compilador; devolvem os mesmos tipos (ADR 0019, D2).
/// </remarks>
/// <example>
/// <code>
/// var nomes = q.OrderBy(f =&gt; f.Nome).Select(f =&gt; f.Nome).ToImmutableArray();
/// </code>
/// </example>
public static class ListMaterializationExtensions
{
    /// <summary>Array com as linhas, na ordem da consulta.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Um array novo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// Funcionario[] jovens = q.Where(f =&gt; f.Idade).LessThan(30).ToArray();   // SELECT * FROM funcionarios WHERE idade &lt; 30
    /// </code>
    /// </example>
    [Pure]
    public static T[] ToArray<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, T[]>(static (rows, _) => Enumerable.ToArray(rows)));
    }

    /// <summary>Lista com as linhas, na ordem da consulta.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma lista nova, com a capacidade pré-alocada quando a contagem é conhecida.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// List&lt;Funcionario&gt; porIdade = q.OrderBy(f =&gt; f.Idade).ToList();
    /// </code>
    /// </example>
    [Pure]
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mesmo contrato do Enumerable.ToList: quem chama q.ToList() hoje recebe List<T> e continua recebendo (ADR 0019, D2).")]
    public static List<T> ToList<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, List<T>>(Buffers.List));
    }

    /// <summary>Lista duplamente ligada com as linhas, na ordem da consulta (inserção e remoção O(1) nas pontas).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="LinkedList{T}"/> nova.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var fila = q.OrderBy(f =&gt; f.Admissao).ToLinkedList();
    /// var maisAntigo = fila.First!.Value;
    /// </code>
    /// </example>
    [Pure]
    public static LinkedList<T> ToLinkedList<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, LinkedList<T>>(static (rows, _) => new LinkedList<T>(rows)));
    }

    /// <summary>Array imutável com as linhas, na ordem da consulta; sem cópia extra quando a contagem é conhecida.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Um <see cref="ImmutableArray{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// using System.Collections.Immutable;
    ///
    /// ImmutableArray&lt;string?&gt; nomes = q.OrderBy(f =&gt; f.Nome).Select(f =&gt; f.Nome).ToImmutableArray();
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableArray<T> ToImmutableArray<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableArray<T>>(static (rows, context) =>
        {
            var builder = ImmutableArray.CreateBuilder<T>(context.CountHint ?? 8);
            builder.AddRange(rows);
            return builder.Count == builder.Capacity ? builder.MoveToImmutable() : builder.ToImmutable();
        }));
    }

    /// <summary>Lista imutável (árvore balanceada) com as linhas, na ordem da consulta.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ImmutableList{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var versao1 = q.OrderBy(f =&gt; f.Id).ToImmutableList();
    /// var versao2 = versao1.RemoveAt(0);   // versao1 não muda
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableList<T> ToImmutableList<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableList<T>>(static (rows, _) => ImmutableList.CreateRange(rows)));
    }

    /// <summary>Lista somente leitura com as linhas, na ordem da consulta (uma cópia que ninguém pode alterar).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ReadOnlyCollection{T}"/> sobre uma lista nova.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// IReadOnlyList&lt;Funcionario&gt; publicados = q.OrderBy(f =&gt; f.Nome).ToReadOnlyList();
    /// </code>
    /// </example>
    [Pure]
    public static ReadOnlyCollection<T> ToReadOnlyList<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ReadOnlyCollection<T>>(static (rows, context) => new ReadOnlyCollection<T>(Buffers.List(rows, context))));
    }

    /// <summary>Coleção observável (para vinculação de dados em interfaces) com as linhas, na ordem da consulta.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ObservableCollection{T}"/> nova.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var tela = q.OrderBy(f =&gt; f.Nome).ToObservableCollection();
    /// tela.CollectionChanged += (_, e) =&gt; Console.WriteLine(e.Action);
    /// </code>
    /// </example>
    [Pure]
    public static ObservableCollection<T> ToObservableCollection<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ObservableCollection<T>>(static (rows, context) => new ObservableCollection<T>(Buffers.List(rows, context))));
    }
}
