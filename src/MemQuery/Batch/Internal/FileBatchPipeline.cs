using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
    FileBatchState state) : IPushdownSource<T>
{
    public IPushdownSource<T> Where(Func<T, bool> predicate)
        => new FileBatchPipeline<TSource, T>(files, reader, RowTransforms.Where(transform, predicate), options, state);

    public IPushdownSource<TResult> Select<TResult>(Func<T, TResult> projection)
        => new FileBatchPipeline<TSource, TResult>(files, reader, RowTransforms.Select(transform, projection), options, state);

    public IEnumerator<T> GetEnumerator()
    {
        if (!state.TryBegin())
        {
            throw new InvalidOperationException(
                "Os dados de um FileBatch só podem ser percorridos uma vez: os arquivos são lidos em streaming. "
                + "Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }

        return Run().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    [SuppressMessage("Reliability", "CA2025:Do not pass IDisposable instances into unawaited tasks", Justification = "O finally espera a tarefa (work.GetAwaiter().GetResult()) antes do using descartar \"stop\".")]
    private IEnumerable<T> Run()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(options.CancellationToken);
        // Stryker disable once Initializer,Boolean : Wait já é o padrão do canal limitado e SingleReader é só uma dica de desempenho.
        var rows = Channel.CreateBounded<T>(new BoundedChannelOptions(options.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });
        state.Start();
        // Um leitor que para com erro de quem consulta (filtro, projeção, falta de memória) cancela "stop", e com ele os
        // outros leitores e o enumerador; sem isso, o enumerador esperaria para sempre numa fila de caminhos sem leitor.
        var work = Task.Run(() => ReadAllAsync(rows.Writer, stop), CancellationToken.None);
        try
        {
            while (rows.Reader.WaitToReadAsync(options.CancellationToken).AsTask().GetAwaiter().GetResult())
            {
                while (rows.Reader.TryRead(out var row))
                {
                    yield return row;
                }
            }

            state.Complete();
        }
        finally
        {
            stop.Cancel();
            work.GetAwaiter().GetResult();   // ReadAllAsync não lança: o erro vai para o canal de linhas
            state.Stop();
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: completa o canal de linhas, e quem enumera o relança.")]
    private async Task ReadAllAsync(ChannelWriter<T> rows, CancellationTokenSource fault)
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
            tasks[i] = Task.Run(() => ReadFilesAsync(paths.Reader, rows, fault), CancellationToken.None);
        }

        tasks[0] = Task.Run(() => EnumerateAsync(paths.Writer, stop), CancellationToken.None);
        Exception? error = null;
        try
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            error = e;
        }

        rows.TryComplete(error is PushdownException pushdown ? pushdown.InnerException : error);   // o filtro chega como lançou
    }

    private async Task EnumerateAsync(ChannelWriter<string> paths, CancellationToken stop)
    {
        try
        {
            foreach (var path in files.Enumerate(options.FileSystem))
            {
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

    private async Task ReadFilesAsync(ChannelReader<string> paths, ChannelWriter<T> rows, CancellationTokenSource fault)
    {
        var stop = fault.Token;
        try
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await foreach (var path in paths.ReadAllAsync(stop).ConfigureAwait(false))
            {
                // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                await ReadFileAsync(path, rows, stop).ConfigureAwait(false);
            }
        }
        catch
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await fault.CancelAsync().ConfigureAwait(false);   // no cancelamento do lote, cancelar de novo não muda nada
            throw;
        }
    }

    private async Task ReadFileAsync(string path, ChannelWriter<T> rows, CancellationToken stop)
    {
        long items = 0;
        try
        {
            using var stream = options.FileSystem.OpenRead(path, options.BufferSize);
            foreach (var item in reader.Read(stream, path))
            {
                if (Apply(item, out var row))
                {
                    // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                    await rows.WriteAsync(row, stop).ConfigureAwait(false);
                }

                items++;
            }

            state.Succeed();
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
