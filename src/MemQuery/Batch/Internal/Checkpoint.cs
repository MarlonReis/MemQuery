using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace MemQuery.Batch.Internal;

/// <summary>
/// O manifesto durante uma leitura (ADR 0037). Na largada, carrega as entradas e decide que arquivos pular. Cada
/// arquivo lido por inteiro vira uma entrada pendente, com o número de linhas já postas na fila naquele momento; a
/// entrada só é gravada quando quem enumera já consumiu essas linhas e pediu a próxima. Assim, uma queda nunca marca
/// como feito um arquivo cujas linhas não foram processadas (no pior caso, o arquivo é lido de novo: pelo menos uma vez).
/// </summary>
internal sealed class Checkpoint<TSource>(ManifestOptions<TSource> options)
{
    private readonly ConcurrentQueue<(long Written, ManifestEntry Entry)> _pending = new();
    private Dictionary<string, ManifestEntry> _known = new(StringComparer.Ordinal);
    private long _written;

    /// <summary>Carrega o manifesto, na thread de quem enumera; com o mesmo caminho repetido, vale a última entrada.</summary>
    public void Load()
    {
        var known = new Dictionary<string, ManifestEntry>(StringComparer.Ordinal);
        foreach (var entry in options.Store.Load())
        {
            known[entry.Path] = entry;
        }

        _known = known;
    }

    /// <summary>Se o arquivo fica de fora: já feito, ao retomar, ou com um <i>zone map</i> que o filtro recusa.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "O erro não é engolido: vai embrulhado até quem enumera, que recebe o original.")]
    public bool Skips(string path)
    {
        try
        {
            return _known.TryGetValue(path, out var entry) && (options.Resume || options.Filter is { } filter && !filter(entry));
        }
        catch (Exception e)
        {
            throw new PushdownException(e);
        }
    }

    public ZoneTracker<TSource> Visit() => new(options.Columns);

    /// <summary>Uma linha a mais na fila de quem enumera.</summary>
    public void Written() => Interlocked.Increment(ref _written);

    /// <summary>O arquivo foi lido por inteiro: a entrada espera quem enumera consumir as linhas já na fila.</summary>
    public void Finished(string path, ZoneTracker<TSource> zones)
        => _pending.Enqueue((Interlocked.Read(ref _written), zones.ToEntry(path)));

    /// <summary>Grava as entradas cujas linhas já foram consumidas, na thread de quem enumera.</summary>
    public void Commit(long consumed)
    {
        while (_pending.TryPeek(out var next) && next.Written <= consumed)
        {
            _pending.TryDequeue(out _);
            options.Store.Append(next.Entry);
        }
    }

    /// <summary>Tudo foi consumido (fim da leitura ou da agregação): grava as entradas que faltam.</summary>
    public void CommitAll() => Commit(long.MaxValue);
}
