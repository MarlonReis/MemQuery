using System.Collections.Generic;

namespace MemQuery.Batch;

/// <summary>
/// Onde o manifesto de um lote fica guardado (ADR 0037): uma entrada por arquivo lido por inteiro, só acrescentada.
/// Implementações devem ser thread-safe e passar na suíte de contrato do manifesto.
/// </summary>
/// <example>
/// <code>
/// IManifestStore manifesto = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest"));
/// var jaLidos = manifesto.Load().Count;
/// </code>
/// </example>
public interface IManifestStore
{
    /// <summary>As entradas gravadas, na ordem em que foram acrescentadas; vazio se nada foi gravado.</summary>
    /// <returns>As entradas; com o mesmo caminho repetido, vale a última.</returns>
    /// <example>
    /// <code>
    /// var lidos = new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest")).Load();
    /// </code>
    /// </example>
    IReadOnlyList<ManifestEntry> Load();

    /// <summary>Acrescenta uma entrada, de forma durável: depois do retorno, um <see cref="Load"/> a devolve.</summary>
    /// <param name="entry">A entrada.</param>
    /// <example>
    /// <code>
    /// new FileManifestStore(Path.Combine(Path.GetTempPath(), "lote.manifest"))
    ///     .Append(new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;()));
    /// </code>
    /// </example>
    void Append(ManifestEntry entry);
}
