using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MemQuery.Internal;

namespace MemQuery.Batch.Internal;

/// <summary>
/// O motor de lote (ADR 0029): uma tarefa lista os arquivos numa fila limitada de caminhos, N leitores tiram caminhos
/// dela, abrem o arquivo e escrevem as linhas numa fila limitada de linhas, e quem enumera lê as linhas dessa fila. As
/// duas filas cheias fazem quem escreve esperar, então a memória fica limitada. Percorrido uma vez só, contando as
/// origens derivadas por <i>pushdown</i>: elas leem os mesmos arquivos.
/// </summary>
/// <remarks>
/// Cada leitor aplica <paramref name="transform"/> ao item lido antes da fila de linhas (ADR 0033): o <c>WHERE</c> e o
/// <c>SELECT</c> da consulta rodam em paralelo, nos N leitores, e só a linha que passou ocupa a fila.
/// </remarks>
/// <typeparam name="TSource">Tipo do item que o leitor do formato devolve.</typeparam>
/// <typeparam name="T">Tipo da linha entregue.</typeparam>
internal sealed class FileBatchPipeline<TSource, T>(
    FileSet files,
    IFileReader<TSource> reader,
    RowTransform<TSource, T> transform,
    FileBatchOptions options,
    FileBatchState state,
    Checkpoint<TSource>? checkpoint = null) : IPushdownSource<T>
{
    public IPushdownSource<T> Where(Func<T, bool> predicate)
        => new FileBatchPipeline<TSource, T>(files, reader, RowTransforms.Where(transform, predicate), options, state, checkpoint);

    public IPushdownSource<TResult> Select<TResult>(Func<T, TResult> projection)
        => new FileBatchPipeline<TSource, TResult>(files, reader, RowTransforms.Select(transform, projection), options, state, checkpoint);

    public IEnumerator<T> GetEnumerator()
    {
        Begin();
        return Run().GetEnumerator();
    }

    /// <summary>
    /// Agrega no lugar de enumerar (ADR 0034): cada leitor acumula as linhas que passaram numa parte própria, sem a
    /// fila de linhas, e as partes são combinadas no fim, na thread de quem chamou.
    /// </summary>
    [SuppressMessage("Reliability", "CA2025:Do not pass IDisposable instances into unawaited tasks", Justification = "A leitura é esperada (GetResult) antes do using descartar \"stop\".")]
    public TState Aggregate<TState>(Func<TState> create, Action<TState, T> add, Action<TState, TState> merge)
    {
        Begin();
        var parts = new ConcurrentQueue<TState>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(options.CancellationToken);
        state.Start();
        Exception? error = null;
        try
        {
            ReadAllAsync(() => Part(create, add, parts), stop).GetAwaiter().GetResult();
        }
        catch (PushdownException e)
        {
            error = e.InnerException;   // o agregado chega como lançou
        }
        finally
        {
            state.Stop();
        }

        ThrowIfFailed(error);

        var total = create();
        foreach (var part in parts)
        {
            merge(total, part);
        }

        checkpoint?.CommitAll();   // as partes já foram combinadas: todas as linhas contam
        state.Complete();
        return total;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>A parte de um leitor: um acumulador próprio, sem trava, guardado para a combinação do fim.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai embrulhado até quem chamou.")]
    private static RowSink<T> Part<TState>(Func<TState> create, Action<TState, T> add, ConcurrentQueue<TState> parts)
    {
        var part = create();
        parts.Enqueue(part);
        return (row, _) =>
        {
            try
            {
                add(part, row);
            }
            catch (Exception e)
            {
                throw new PushdownException(e);
            }

            return ValueTask.CompletedTask;
        };
    }

    private static void ThrowIfFailed(Exception? error)
    {
        if (error is not null)
        {
            ExceptionDispatchInfo.Throw(error);
        }
    }

    private void Begin()
    {
        if (!state.TryBegin())
        {
            throw new InvalidOperationException(
                "Os dados de um FileBatch só podem ser percorridos uma vez: os arquivos são lidos em streaming. "
                + "Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }

        checkpoint?.Load();   // na thread de quem chamou: um manifesto ilegível chega como lançou
    }

    [SuppressMessage("Reliability", "CA2025:Do not pass IDisposable instances into unawaited tasks", Justification = "O finally espera a tarefa (work.GetAwaiter().GetResult()) antes do using descartar \"stop\".")]
    private IEnumerable<T> Run()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(options.CancellationToken);
        var rows = RowQueue();
        state.Start();
        // Um leitor que para com erro de quem consulta (filtro, projeção, falta de memória) cancela "stop", e com ele os
        // outros leitores e o enumerador; sem isso, o enumerador esperaria para sempre numa fila de caminhos sem leitor.
        var work = Task.Run(() => ProduceAsync(rows.Writer, stop), CancellationToken.None);
        long consumed = 0;
        try
        {
            while (rows.Reader.WaitToReadAsync(options.CancellationToken).AsTask().GetAwaiter().GetResult())
            {
                while (rows.Reader.TryRead(out var row))
                {
                    yield return row;
                    checkpoint?.Commit(++consumed);   // quem enumera voltou: a linha foi processada
                }
            }

            checkpoint?.CommitAll();
            state.Complete();
        }
        finally
        {
            stop.Cancel();
            work.GetAwaiter().GetResult();   // ProduceAsync não lança: o erro vai para o canal de linhas
            state.Stop();
        }
    }

    /// <summary>A fila de linhas: limitada, e quem escreve espera quando ela enche.</summary>
    private Channel<T> RowQueue()
        // Stryker disable once Initializer,Boolean : Wait já é o padrão do canal limitado e SingleReader é só uma dica de desempenho.
        => Channel.CreateBounded<T>(new BoundedChannelOptions(options.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: completa o canal de linhas, e quem enumera o relança.")]
    private async Task ProduceAsync(ChannelWriter<T> rows, CancellationTokenSource fault)
    {
        Exception? error = null;
        try
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await ReadAllAsync(() => Sink(rows), fault).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            error = e;
        }

        rows.TryComplete(error is PushdownException pushdown ? pushdown.InnerException : error);   // o filtro chega como lançou
    }

    /// <summary>O destino de um leitor na fila de linhas; com manifesto, conta cada linha posta na fila.</summary>
    private RowSink<T> Sink(ChannelWriter<T> rows)
    {
        if (checkpoint is not { } counted)
        {
            return rows.WriteAsync;
        }

        return async (row, stop) =>
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await rows.WriteAsync(row, stop).ConfigureAwait(false);
            counted.Written();
        };
    }

    /// <summary>Lista os arquivos e os lê com N leitores, cada um com o seu destino; lança o primeiro erro que não é de arquivo.</summary>
    private async Task ReadAllAsync(Func<RowSink<T>> sinks, CancellationTokenSource fault)
    {
        var stop = fault.Token;
        // Stryker disable once Initializer,Boolean : Wait já é o padrão do canal limitado e SingleWriter é só uma dica de desempenho.
        var paths = Channel.CreateBounded<string>(new BoundedChannelOptions(options.MaxDegreeOfParallelism)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
        });
        var tasks = new Task[options.MaxDegreeOfParallelism + 1];
        for (var i = 1; i < tasks.Length; i++)
        {
            tasks[i] = Task.Run(() => ReadFilesAsync(paths.Reader, sinks, fault), CancellationToken.None);
        }

        tasks[0] = Task.Run(() => EnumerateAsync(paths.Writer, stop), CancellationToken.None);
        // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private async Task EnumerateAsync(ChannelWriter<string> paths, CancellationToken stop)
    {
        try
        {
            foreach (var path in files.Enumerate(options.FileSystem))
            {
                if (checkpoint?.Skips(path) == true)
                {
                    state.Skip();
                    continue;
                }

                // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                await paths.WriteAsync(path, stop).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (IsFileError(e, stop))
        {
            state.Fail(new FileFailure(files.ToString()!, e.Message, e, 0));
        }
        finally
        {
            paths.TryComplete();
        }
    }

    private async Task ReadFilesAsync(ChannelReader<string> paths, Func<RowSink<T>> sinks, CancellationTokenSource fault)
    {
        var stop = fault.Token;
        try
        {
            var sink = sinks();
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await foreach (var path in paths.ReadAllAsync(stop).ConfigureAwait(false))
            {
                // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                await ReadFileAsync(path, sink, stop).ConfigureAwait(false);
            }
        }
        catch
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await fault.CancelAsync().ConfigureAwait(false);   // no cancelamento do lote, cancelar de novo não muda nada
            throw;
        }
    }

    private async Task ReadFileAsync(string path, RowSink<T> sink, CancellationToken stop)
    {
        long items = 0;
        var zones = checkpoint?.Visit();
        try
        {
            using var stream = options.FileSystem.OpenRead(path, options.BufferSize);
            foreach (var item in reader.Read(stream, path))
            {
                zones?.Add(item);   // antes do WHERE: o zone map é do arquivo, não da consulta
                if (Apply(item, out var row))
                {
                    // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                    await sink(row, stop).ConfigureAwait(false);
                }

                items++;
            }

            state.Succeed();
            checkpoint?.Finished(path, zones!);
        }
        catch (Exception e) when (IsFileError(e, stop))
        {
            state.Fail(new FileFailure(path, e.Message, e, items));
        }
    }

    /// <summary>Aplica o filtro e a projeção; o erro deles é de quem consulta, não do arquivo.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai embrulhado até quem enumera, que recebe o original.")]
    private bool Apply(TSource item, out T row)
    {
        try
        {
            return transform(item, out row);
        }
        catch (Exception e)
        {
            throw new PushdownException(e);
        }
    }

    /// <summary>
    /// Vira falha do arquivo tudo, menos o erro de um filtro ou projeção, o cancelamento do próprio lote (quem enumera parou ou cancelou) e a falta de
    /// memória, que não deixa seguir com segurança.
    /// </summary>
    private static bool IsFileError(Exception error, CancellationToken stop)
        => error is not (OutOfMemoryException or PushdownException) && !(error is OperationCanceledException && stop.IsCancellationRequested);
}
