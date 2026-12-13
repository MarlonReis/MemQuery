using System;
using System.Collections.Generic;
using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// O disco da máquina: <see cref="Directory.EnumerateFiles(string, string, SearchOption)"/> e um
/// <see cref="FileStream"/> com <see cref="FileOptions.SequentialScan"/>. É o padrão de
/// <see cref="FileBatchOptions.FileSystem"/>.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new FileBatchOptions { FileSystem = PhysicalFileSystem.Instance };   // o mesmo que o padrão
/// </code>
/// </example>
public sealed class PhysicalFileSystem : IFileSystem
{
    private PhysicalFileSystem()
    {
    }

    /// <summary>A única instância (o tipo não guarda estado).</summary>
    public static PhysicalFileSystem Instance { get; } = new();

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var temporarios = PhysicalFileSystem.Instance.EnumerateFiles(Path.GetTempPath(), recursive: false).Count();   // SELECT COUNT(*) FROM pasta
    /// </code>
    /// </example>
    public IEnumerable<string> EnumerateFiles(string directory, bool recursive)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        // Stryker disable once String : no .NET, o padrão de busca vazio lista os mesmos arquivos que "*".
        return Directory.EnumerateFiles(directory, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
    }

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var caminho = Path.GetTempFileName();                              // um arquivo vazio
    /// using (var arquivo = PhysicalFileSystem.Instance.OpenRead(caminho, 128 * 1024))
    /// {
    ///     var vazio = arquivo.ReadByte() == -1;
    /// }
    ///
    /// File.Delete(caminho);
    /// </code>
    /// </example>
    public Stream OpenRead(string path, int bufferSize)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize, FileOptions.SequentialScan);
    }
}
