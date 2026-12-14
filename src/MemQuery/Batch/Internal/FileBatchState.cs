using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace MemQuery.Batch.Internal;

/// <summary>Contagens, falhas e tempo de um lote, atualizados pelos leitores em paralelo e lidos por quem consome.</summary>
internal sealed class FileBatchState(int maxRecordedFailures, TimeProvider clock)
{
    private readonly ConcurrentQueue<FileFailure> _fails = new();
    private readonly object _gate = new();
    private long _succeeded;
    private long _failed;
    private long _skipped;
    private long? _start;
    private long? _end;
    private volatile bool _completed;
    private int _begun;

    public long Succeeded => Interlocked.Read(ref _succeeded);

    public long Failed => Interlocked.Read(ref _failed);

    public IReadOnlyList<FileFailure> Fails => [.. _fails];

    public bool IsCompleted => _completed;

    public TimeSpan Elapsed
    {
        get
        {
            lock (_gate)
            {
                return _start is { } start ? clock.GetElapsedTime(start, _end ?? clock.GetTimestamp()) : TimeSpan.Zero;
            }
        }
    }

    /// <summary>Marca o início da única enumeração dos dados.</summary>
    /// <returns><see langword="false"/> quando os dados já foram percorridos (por esta ou por outra origem derivada).</returns>
    /// <summary>Arquivos que o manifesto deixou de fora.</summary>
    public long Skipped => Interlocked.Read(ref _skipped);

    public void Skip() => Interlocked.Increment(ref _skipped);

    public bool TryBegin() => Interlocked.Exchange(ref _begun, 1) == 0;

    public void Succeed() => Interlocked.Increment(ref _succeeded);

    public void Fail(FileFailure failure)
    {
        if (Interlocked.Increment(ref _failed) <= maxRecordedFailures)
        {
            _fails.Enqueue(failure);
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            _start = clock.GetTimestamp();
        }
    }

    public void Complete() => _completed = true;

    public void Stop()
    {
        lock (_gate)
        {
            _end = clock.GetTimestamp();
        }
    }
}
