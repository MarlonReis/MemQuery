using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// Manifesto num arquivo de texto (ADR 0037): uma linha por entrada, só acrescentada e gravada direto no disco. Uma
/// linha cortada por uma queda no meio da gravação é ignorada na leitura, e o arquivo dela é lido de novo.
/// Thread-safe.
/// </summary>
/// <example>
/// <code>
/// var manifesto = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest"));
/// manifesto.Append(new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;()));
/// var lidos = manifesto.Load();
/// </code>
/// </example>
public sealed class FileManifestStore : IManifestStore
{
    private readonly object _gate = new();

    /// <summary>Cria o manifesto no arquivo; o arquivo é criado na primeira entrada.</summary>
    /// <param name="path">O caminho do arquivo do manifesto.</param>
    /// <exception cref="ArgumentException">Quando o caminho é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// var manifesto = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest"));
    /// </code>
    /// </example>
    public FileManifestStore(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Path = path;
    }

    /// <summary>O caminho do arquivo do manifesto.</summary>
    /// <example>
    /// <code>
    /// var onde = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest")).Path;
    /// </code>
    /// </example>
    public string Path { get; }

    /// <inheritdoc/>
    /// <exception cref="InvalidDataException">Quando uma linha completa não é uma entrada válida desta versão.</exception>
    /// <example>
    /// <code>
    /// var lidos = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest")).Load();
    /// </code>
    /// </example>
    public IReadOnlyList<ManifestEntry> Load()
    {
        lock (_gate)
        {
            return File.Exists(Path) ? ManifestLine.ParseAll(File.ReadAllText(Path, Encoding.UTF8)) : [];
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException">Quando <paramref name="entry"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest"))
    ///     .Append(new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;()));
    /// </code>
    /// </example>
    public void Append(ManifestEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var bytes = Encoding.UTF8.GetBytes(ManifestLine.Format(entry));
        lock (_gate)
        {
            using var file = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.Read, 1, FileOptions.WriteThrough);
            file.Write(bytes);
        }
    }
}
