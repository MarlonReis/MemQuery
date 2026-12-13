using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace MemQuery.Batch.Internal;

/// <summary>
/// O motor de lote (ADR 0029): uma tarefa lista os arquivos numa fila limitada de caminhos, N leitores tiram caminhos
/// dela, abrem o arquivo e escrevem as linhas numa fila limitada de linhas, e quem enumera lê as linhas dessa fila. As
/// duas filas cheias fazem quem escreve esperar, então a memória fica limitada. Percorrido uma vez só.
/// </summary>
internal sealed class FileBatchPipeline<T>(FileSet files, IFileReader<T> reader, FileBatchOptions options, FileBatchState state) : IEnumerable<T>
{
    private int _started;

    public IEnumerator<T> GetEnumerator()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException(
                "Os dados de um FileBatch só podem ser percorridos uma vez: os arquivos são lidos em streaming. "
                + "Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().");
        }

        return Run().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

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
        var work = Task.Run(() => ReadAllAsync(rows.Writer, stop.Token), CancellationToken.None);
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
    private async Task ReadAllAsync(ChannelWriter<T> rows, CancellationToken stop)
    {
        // Stryker disable once Initializer,Boolean : Wait já é o padrão do canal limitado e SingleWriter é só uma dica de desempenho.
        var paths = Channel.CreateBounded<string>(new BoundedChannelOptions(options.MaxDegreeOfParallelism)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
        });
        var tasks = new Task[options.MaxDegreeOfParallelism + 1];
        for (var i = 1; i < tasks.Length; i++)
        {
            tasks[i] = Task.Run(() => ReadFilesAsync(paths.Reader, rows, stop), CancellationToken.None);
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

        rows.TryComplete(error);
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

    private async Task ReadFilesAsync(ChannelReader<string> paths, ChannelWriter<T> rows, CancellationToken stop)
    {
        // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
        await foreach (var path in paths.ReadAllAsync(stop).ConfigureAwait(false))
        {
            // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
            await ReadFileAsync(path, rows, stop).ConfigureAwait(false);
        }
    }

    private async Task ReadFileAsync(string path, ChannelWriter<T> rows, CancellationToken stop)
    {
        long items = 0;
        try
        {
            using var stream = options.FileSystem.OpenRead(path, options.BufferSize);
            foreach (var row in reader.Read(stream, path))
            {
                // Stryker disable once Boolean : roda em Task.Run, sem SynchronizationContext; ConfigureAwait(true) ou (false) continuam no pool.
                await rows.WriteAsync(row, stop).ConfigureAwait(false);
                items++;
            }

            state.Succeed();
        }
        catch (Exception e) when (IsFileError(e, stop))
        {
            state.Fail(new FileFailure(path, e.Message, e, items));
        }
    }

    /// <summary>
    /// Vira falha do arquivo tudo, menos o cancelamento do próprio lote (quem enumera parou ou cancelou) e a falta de
    /// memória, que não deixa seguir com segurança.
    /// </summary>
    private static bool IsFileError(Exception error, CancellationToken stop)
        => error is not OutOfMemoryException && !(error is OperationCanceledException && stop.IsCancellationRequested);
}
