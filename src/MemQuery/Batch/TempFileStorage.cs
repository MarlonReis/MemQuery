using System;
using System.IO;

namespace MemQuery.Batch;

/// <summary>
/// <see cref="ITempStorage"/> em arquivos de uma pasta, abertos com <see cref="FileOptions.DeleteOnClose"/>: o
/// sistema operacional apaga o arquivo ao fechar, mesmo se o processo cair. Para o volume de 1200 GB do ADR 0030, use
/// uma pasta num disco rápido e com espaço para a entrada ordenada.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new SpillOptions { TempStorage = new TempFileStorage(Path.GetTempPath()) };
/// </code>
/// </example>
public sealed class TempFileStorage : ITempStorage
{
    /// <summary>Cria o disco temporário numa pasta que já existe.</summary>
    /// <param name="directory">A pasta dos arquivos de trabalho.</param>
    /// <exception cref="ArgumentException">Quando <paramref name="directory"/> é nulo ou vazio.</exception>
    /// <example>
    /// <code>
    /// var nvme = new TempFileStorage(Path.GetTempPath());
    /// </code>
    /// </example>
    public TempFileStorage(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        Directory = directory;
    }

    /// <summary>A pasta temporária do sistema (<see cref="Path.GetTempPath"/>).</summary>
    /// <example>
    /// <code>
    /// var pasta = TempFileStorage.Default.Directory;
    /// </code>
    /// </example>
    public static TempFileStorage Default { get; } = new(Path.GetTempPath());

    /// <summary>A pasta dos arquivos de trabalho.</summary>
    /// <example>
    /// <code>
    /// var pasta = new TempFileStorage(Path.GetTempPath()).Directory;
    /// </code>
    /// </example>
    public string Directory { get; }

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// using var run = new TempFileStorage(Path.GetTempPath()).Create();   // memquery-spill-*, apagado no Dispose
    /// </code>
    /// </example>
    /// <exception cref="IOException">Quando a pasta não existe ou não aceita escrita.</exception>
    public Stream Create()
        => new FileStream(
            Path.Combine(Directory, "memquery-spill-" + Path.GetRandomFileName()),
            new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Options = FileOptions.DeleteOnClose });
}
