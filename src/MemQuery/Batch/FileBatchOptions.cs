using System;
using System.Threading;

namespace MemQuery.Batch;

/// <summary>
/// Opções do motor de lote: quantos arquivos ler ao mesmo tempo, o tamanho das filas e dos buffers, onde ficam os
/// arquivos, o relógio e o cancelamento. Imutável e validado no <c>init</c>.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new FileBatchOptions
/// {
///     MaxDegreeOfParallelism = 8,       // 8 arquivos ao mesmo tempo (1 ou 2 em HD mecânico)
///     QueueCapacity = 4096,             // linhas lidas e ainda não consumidas
///     CancellationToken = cancelamento,
/// };
/// </code>
/// </example>
public sealed record FileBatchOptions
{
    private readonly int _maxDegreeOfParallelism = Environment.ProcessorCount;
    private readonly int _bufferSize = 128 * 1024;
    private readonly int _queueCapacity = 1024;
    private readonly int _maxRecordedFailures = 10_000;
    private readonly IFileSystem _fileSystem = PhysicalFileSystem.Instance;
    private readonly TimeProvider _timeProvider = TimeProvider.System;
    private readonly MemQueryOptions _queryOptions = MemQueryOptions.Default;

    /// <summary>Opções padrão.</summary>
    public static FileBatchOptions Default { get; } = new();

    /// <summary>Arquivos lidos ao mesmo tempo, cada um numa tarefa. Padrão: o número de processadores.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    /// <example>
    /// <code>
    /// var hd = new FileBatchOptions { MaxDegreeOfParallelism = 1 };   // um arquivo por vez, na ordem
    /// </code>
    /// </example>
    public int MaxDegreeOfParallelism
    {
        get => _maxDegreeOfParallelism;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxDegreeOfParallelism = value;
        }
    }

    /// <summary>Buffer de leitura de cada arquivo, em bytes, passado a <see cref="IFileSystem.OpenRead"/>. Padrão: 128 KB.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    /// <example>
    /// <code>
    /// var grande = new FileBatchOptions { BufferSize = 1024 * 1024 };
    /// </code>
    /// </example>
    public int BufferSize
    {
        get => _bufferSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _bufferSize = value;
        }
    }

    /// <summary>
    /// Linhas lidas e ainda não consumidas. Com a fila cheia, os leitores esperam (<em>backpressure</em>): a memória
    /// fica limitada, seja o lote de 1 GB ou de 1 TB. Padrão: 1024.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    /// <example>
    /// <code>
    /// var pequena = new FileBatchOptions { QueueCapacity = 64 };   // linhas grandes: fila curta
    /// </code>
    /// </example>
    public int QueueCapacity
    {
        get => _queueCapacity;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _queueCapacity = value;
        }
    }

    /// <summary>
    /// Falhas guardadas com detalhe em <see cref="FileBatch{T}.Fails"/>. A contagem
    /// (<see cref="FileBatch{T}.FailedCount"/>) é sempre exata; o limite só evita guardar milhões de exceções quando
    /// tudo falha. Padrão: 10.000. Zero guarda só a contagem.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor é negativo.</exception>
    /// <example>
    /// <code>
    /// var soContagem = new FileBatchOptions { MaxRecordedFailures = 0 };
    /// </code>
    /// </example>
    public int MaxRecordedFailures
    {
        get => _maxRecordedFailures;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maxRecordedFailures = value;
        }
    }

    /// <summary>Onde ficam os arquivos. Padrão: <see cref="PhysicalFileSystem.Instance"/>.</summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var emMemoria = new FileBatchOptions { FileSystem = new ArquivosEmMemoria() };   // nos testes
    /// </code>
    /// </example>
    public IFileSystem FileSystem
    {
        get => _fileSystem;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _fileSystem = value;
        }
    }

    /// <summary>Relógio que mede <see cref="FileBatch{T}.Elapsed"/>. Padrão: <see cref="TimeProvider.System"/>.</summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var comRelogio = new FileBatchOptions { TimeProvider = new RelogioFixo() };
    /// </code>
    /// </example>
    public TimeProvider TimeProvider
    {
        get => _timeProvider;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _timeProvider = value;
        }
    }

    /// <summary>Opções da consulta <see cref="FileBatch{T}.Data"/>. Padrão: <see cref="MemQueryOptions.Default"/>.</summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var opcoes = new FileBatchOptions { QueryOptions = new MemQueryOptions { Collation = StringComparer.OrdinalIgnoreCase } };
    /// </code>
    /// </example>
    public MemQueryOptions QueryOptions
    {
        get => _queryOptions;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _queryOptions = value;
        }
    }

    /// <summary>
    /// Cancela a leitura: a enumeração de <see cref="FileBatch{T}.Data"/> lança <see cref="OperationCanceledException"/>
    /// e os arquivos abertos são fechados. Padrão: <see cref="CancellationToken.None"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// using var prazo = new CancellationTokenSource(TimeSpan.FromHours(1));
    /// var opcoes = new FileBatchOptions { CancellationToken = prazo.Token };
    /// </code>
    /// </example>
    public CancellationToken CancellationToken { get; init; }
}
