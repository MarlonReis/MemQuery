using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal.Materialization;
using MemQuery.Internal.Ordering;

namespace MemQuery;

/// <summary>
/// Materialização em filas, pilhas e coleções concorrentes. Filas preservam a ordem da consulta (a primeira linha sai
/// primeiro); pilhas a invertem (o topo é a última linha); <see cref="ConcurrentBag{T}"/> não garante ordem.
/// </summary>
/// <example>
/// <code>
/// var atendimento = q.OrderBy(f =&gt; f.Admissao).ToQueue();
/// var maisAntigo = atendimento.Dequeue();
/// </code>
/// </example>
public static class QueueMaterializationExtensions
{
    /// <summary>Fila (FIFO) com as linhas na ordem da consulta: <c>Dequeue</c> devolve a primeira.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="Queue{T}"/> nova, com a capacidade pré-alocada quando a contagem é conhecida.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var fila = q.OrderBy(f =&gt; f.Id).ToQueue();   // SELECT * ... ORDER BY id
    /// var primeiro = fila.Dequeue();
    /// </code>
    /// </example>
    [Pure]
    public static Queue<T> ToQueue<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, Queue<T>>(static (rows, context) =>
        {
            var queue = new Queue<T>(context.Capacity);
            foreach (var row in rows)
            {
                queue.Enqueue(row);
            }

            return queue;
        }));
    }

    /// <summary>Pilha (LIFO): a ordem da consulta é invertida, e <c>Pop</c> devolve a última linha.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="Stack{T}"/> nova, com a última linha da consulta no topo.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var pilha = q.OrderBy(f =&gt; f.Id).ToStack();
    /// var maiorId = pilha.Pop();   // a última linha da consulta
    /// </code>
    /// </example>
    [Pure]
    public static Stack<T> ToStack<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, Stack<T>>(static (rows, context) =>
        {
            var stack = new Stack<T>(context.Capacity);
            foreach (var row in rows)
            {
                stack.Push(row);
            }

            return stack;
        }));
    }

    /// <summary>
    /// Fila de prioridade (heap mínimo): <c>Dequeue</c> devolve a linha de menor prioridade. Os nulos saem por último
    /// (<see cref="NullOrdering.Default"/>, como <c>ORDER BY ... NULLS LAST</c>).
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TPriority">Tipo da prioridade.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="prioritySelector">Prioridade de cada linha.</param>
    /// <returns>Uma <see cref="PriorityQueue{TElement, TPriority}"/> montada em O(n).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou <paramref name="prioritySelector"/> é nulo.</exception>
    /// <remarks>Linhas com a mesma prioridade saem em qualquer ordem: a fila de prioridade não é estável.</remarks>
    /// <example>
    /// <code>
    /// var porSalario = q.ToPriorityQueue(f =&gt; f.Salario);
    /// var menorSalario = porSalario.Dequeue();   // os sem salário (NULL) saem por último
    /// </code>
    /// </example>
    [Pure]
    public static PriorityQueue<T, TPriority> ToPriorityQueue<T, TPriority>(this Query<T> query, Func<T, TPriority> prioritySelector)
        => query.ToPriorityQueue(prioritySelector, null, NullOrdering.Default);

    /// <summary>Fila de prioridade com a posição dos nulos escolhida (<c>NULLS FIRST</c> ou <c>NULLS LAST</c>).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TPriority">Tipo da prioridade.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="prioritySelector">Prioridade de cada linha.</param>
    /// <param name="nulls">Onde ficam as prioridades nulas; a fila é crescente.</param>
    /// <returns>Uma <see cref="PriorityQueue{TElement, TPriority}"/> montada em O(n).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou <paramref name="prioritySelector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semSalarioPrimeiro = q.ToPriorityQueue(f =&gt; f.Salario, NullOrdering.First);
    /// </code>
    /// </example>
    [Pure]
    public static PriorityQueue<T, TPriority> ToPriorityQueue<T, TPriority>(this Query<T> query, Func<T, TPriority> prioritySelector, NullOrdering nulls)
        => query.ToPriorityQueue(prioritySelector, null, nulls);

    /// <summary>Fila de prioridade com comparador próprio e a posição dos nulos escolhida.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <typeparam name="TPriority">Tipo da prioridade.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <param name="prioritySelector">Prioridade de cada linha.</param>
    /// <param name="comparer">Ordem das prioridades não nulas; <see langword="null"/> usa o COLLATE para texto e o padrão para os demais.</param>
    /// <param name="nulls">Onde ficam as prioridades nulas; a fila é crescente.</param>
    /// <returns>Uma <see cref="PriorityQueue{TElement, TPriority}"/> montada em O(n).</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> ou <paramref name="prioritySelector"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var maioresPrimeiro = q.ToPriorityQueue(f =&gt; f.Idade, Comparer&lt;int&gt;.Create((a, b) =&gt; b.CompareTo(a)), NullOrdering.Last);
    /// var maisVelho = maioresPrimeiro.Dequeue();
    /// </code>
    /// </example>
    [Pure]
    public static PriorityQueue<T, TPriority> ToPriorityQueue<T, TPriority>(this Query<T> query, Func<T, TPriority> prioritySelector, IComparer<TPriority>? comparer, NullOrdering nulls)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(prioritySelector);
        return query.To(new DelegateMaterializer<T, PriorityQueue<T, TPriority>>((rows, context) =>
        {
            var order = new NullAwareComparer<TPriority>(context.OrderFor(comparer), KeyComparer.NullsFirst(nulls, descending: false));
            var items = new List<(T, TPriority)>();
            foreach (var row in rows)
            {
                items.Add((row, prioritySelector(row)));
            }

            return new PriorityQueue<T, TPriority>(items, order);
        }));
    }

    /// <summary>Fila imutável com as linhas na ordem da consulta; cada <c>Dequeue</c> devolve uma fila nova.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ImmutableQueue{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var fila = q.OrderBy(f =&gt; f.Id).ToImmutableQueue();
    /// var resto = fila.Dequeue(out var primeiro);   // fila não muda
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableQueue<T> ToImmutableQueue<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableQueue<T>>(static (rows, _) => ImmutableQueue.CreateRange(rows)));
    }

    /// <summary>Pilha imutável: a ordem da consulta é invertida, com a última linha no topo.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ImmutableStack{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var pilha = q.OrderBy(f =&gt; f.Id).ToImmutableStack();
    /// var topo = pilha.Peek();   // a última linha da consulta
    /// </code>
    /// </example>
    [Pure]
    public static ImmutableStack<T> ToImmutableStack<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ImmutableStack<T>>(static (rows, _) => ImmutableStack.CreateRange(rows)));
    }

    /// <summary>Fila concorrente (várias threads produzem e consomem) com as linhas na ordem da consulta.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ConcurrentQueue{T}"/> nova.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var trabalho = q.OrderBy(f =&gt; f.Id).ToConcurrentQueue();
    /// var pegou = trabalho.TryDequeue(out var proximo);
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentQueue<T> ToConcurrentQueue<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ConcurrentQueue<T>>(static (rows, _) => new ConcurrentQueue<T>(rows)));
    }

    /// <summary>Pilha concorrente: a ordem da consulta é invertida, com a última linha no topo.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Uma <see cref="ConcurrentStack{T}"/> nova.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var desfazer = q.OrderBy(f =&gt; f.Id).ToConcurrentStack();
    /// var pegou = desfazer.TryPop(out var ultimo);
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentStack<T> ToConcurrentStack<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ConcurrentStack<T>>(static (rows, _) => new ConcurrentStack<T>(rows)));
    }

    /// <summary>Saco concorrente: coleção sem ordem, otimizada para a mesma thread produzir e consumir.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta materializada.</param>
    /// <returns>Um <see cref="ConcurrentBag{T}"/> novo; a ordem não é garantida.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var saco = q.ToConcurrentBag();
    /// var pegou = saco.TryTake(out var algum);
    /// </code>
    /// </example>
    [Pure]
    public static ConcurrentBag<T> ToConcurrentBag<T>(this Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.To(new DelegateMaterializer<T, ConcurrentBag<T>>(static (rows, _) => new ConcurrentBag<T>(rows)));
    }
}
