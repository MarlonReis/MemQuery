using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using MemQuery.Internal.Materialization;

namespace MemQuery;

/// <summary>
/// Entrega as linhas de forma assíncrona: como <see cref="IAsyncEnumerable{T}"/>, para <c>await foreach</c>, ou num
/// <see cref="Channel{T}"/> limitado, para um consumidor em outra tarefa (ADR 0019, D8 e D9).
/// </summary>
/// <example>
/// <code>
/// using System.Threading.Channels;
///
/// ChannelReader&lt;Funcionario&gt; leitor = q.ToChannel();
/// var lidas = 0;
/// while (leitor.WaitToReadAsync().AsTask().GetAwaiter().GetResult())   // em código assíncrono: await foreach (... in leitor.ReadAllAsync())
/// {
///     while (leitor.TryRead(out _)) { lidas++; }
/// }
/// </code>
/// </example>
public static class AsyncMaterializationExtensions
{
    /// <summary>Capacidade padrão do canal de <see cref="ToChannel{T}"/>.</summary>
    public const int DefaultChannelCapacity = 1024;

    /// <summary>
    /// A consulta como <see cref="IAsyncEnumerable{T}"/>. Nada roda na chamada: cada <c>await foreach</c> executa a
    /// consulta uma vez, linha a linha, sem bufferizar.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="cancellationToken">
    /// Cancelamento verificado antes de cada linha; um token passado a <c>GetAsyncEnumerator</c> (ou a
    /// <c>WithCancellation</c>) tem precedência.
    /// </param>
    /// <returns>Uma sequência assíncrona que executa a consulta a cada enumeração.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <remarks>
    /// No net10 a BCL também tem <c>ToAsyncEnumerable</c> sobre <see cref="IEnumerable{T}"/>; sobre
    /// <see cref="Query{T}"/> o compilador escolhe este, que é mais específico.
    /// </remarks>
    /// <example>
    /// <code>
    /// var linhas = q.Where(f =&gt; f.Idade).GreaterThan(30).ToAsyncEnumerable();
    /// var e = linhas.GetAsyncEnumerator();
    /// var temLinha = e.MoveNextAsync().AsTask().GetAwaiter().GetResult();   // em código assíncrono: await foreach
    /// e.DisposeAsync().AsTask().GetAwaiter().GetResult();
    /// </code>
    /// </example>
    public static IAsyncEnumerable<T> ToAsyncEnumerable<T>(this Query<T> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return new AsyncRows<T>(query, cancellationToken);
    }

    /// <summary>
    /// Executa a consulta numa tarefa de fundo, iniciada já na chamada, que escreve as linhas num canal limitado. Com o
    /// canal cheio, o produtor espera o consumidor (<see cref="BoundedChannelFullMode.Wait"/>): a memória fica limitada a
    /// <paramref name="capacity"/> linhas.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="query">Consulta.</param>
    /// <param name="capacity">Linhas no canal antes de o produtor esperar. Padrão: 1024.</param>
    /// <param name="cancellationToken">Interrompe o produtor; o leitor termina com <see cref="OperationCanceledException"/>.</param>
    /// <returns>O leitor do canal, completado ao fim da consulta.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="query"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="capacity"/> não é positiva.</exception>
    /// <remarks>
    /// Um erro da consulta (por exemplo, uma exceção lançada por um seletor) não se perde: completa o canal depois das linhas
    /// já escritas. <c>ReadAllAsync</c>, <c>WaitToReadAsync</c> e <see cref="ChannelReader{T}.Completion"/> o relançam
    /// como veio; <c>ReadAsync</c> lança <see cref="ChannelClosedException"/> com ele em <c>InnerException</c>.
    /// </remarks>
    /// <example>
    /// <code>
    /// using System.Threading.Channels;
    ///
    /// var leitor = q.OrderBy(f =&gt; f.Id).ToChannel(capacity: 2);
    /// var primeiro = leitor.ReadAsync().AsTask().GetAwaiter().GetResult();   // em código assíncrono: await leitor.ReadAllAsync()
    /// </code>
    /// </example>
    public static ChannelReader<T> ToChannel<T>(this Query<T> query, int capacity = DefaultChannelCapacity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        // Stryker disable once Statement : no net8 (onde o Stryker roda) o BoundedChannelOptions também rejeita 0; em versões mais novas do .NET ele aceita, e os testes nessas versões pegam a falta desta guarda.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        return ChannelProducer.Start<T>(query, capacity, cancellationToken);
    }
}
