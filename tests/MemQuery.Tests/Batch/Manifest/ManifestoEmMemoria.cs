using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using MemQuery.Batch;

namespace MemQuery.Tests.Batch.Manifest;

/// <summary>Manifesto em memória dos testes: guarda as entradas e pode falhar na leitura.</summary>
internal sealed class ManifestoEmMemoria(params ManifestEntry[] iniciais) : IManifestStore
{
    private readonly ConcurrentQueue<ManifestEntry> _entradas = new(iniciais);

    public Exception? FalhaAoCarregar { get; init; }

    public IReadOnlyList<ManifestEntry> Load() => FalhaAoCarregar is { } falha ? throw falha : [.. _entradas];

    public void Append(ManifestEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entradas.Enqueue(entry);
    }
}
