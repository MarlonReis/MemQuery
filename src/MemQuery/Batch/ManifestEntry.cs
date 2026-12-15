using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace MemQuery.Batch;

/// <summary>
/// Um arquivo lido por inteiro, como o manifesto o guarda (ADR 0037): o caminho, quantas linhas o leitor devolveu e o
/// <i>zone map</i> de cada coluna. Imutável.
/// </summary>
/// <example>
/// <code>
/// var entrada = new ManifestEntry("logs/a.txt", 3, new Dictionary&lt;string, ZoneMap&gt; { ["ano"] = new(2024, 2024, 0) });
/// var de2024 = entrada.Zones["ano"].Overlaps(2024, 2024);
/// </code>
/// </example>
public sealed class ManifestEntry
{
    /// <summary>Cria a entrada de um arquivo.</summary>
    /// <param name="path">O caminho, como o <see cref="FileSet"/> o enumera.</param>
    /// <param name="rows">Quantas linhas o leitor devolveu (antes do <c>WHERE</c>).</param>
    /// <param name="zones">O <i>zone map</i> de cada coluna, pelo nome; a entrada guarda uma cópia.</param>
    /// <exception cref="ArgumentException">Quando o caminho é nulo ou vazio.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="rows"/> é negativo.</exception>
    /// <exception cref="ArgumentNullException">Quando <paramref name="zones"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semColunas = new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;());
    /// </code>
    /// </example>
    public ManifestEntry(string path, long rows, IReadOnlyDictionary<string, ZoneMap> zones)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentOutOfRangeException.ThrowIfNegative(rows);
        ArgumentNullException.ThrowIfNull(zones);
        Path = path;
        Rows = rows;
        Zones = zones.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>O caminho, como o <see cref="FileSet"/> o enumera.</summary>
    /// <example>
    /// <code>
    /// var caminho = new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;()).Path;
    /// </code>
    /// </example>
    public string Path { get; }

    /// <summary>Quantas linhas o leitor devolveu (antes do <c>WHERE</c>): o <c>COUNT(*)</c> do arquivo.</summary>
    /// <example>
    /// <code>
    /// var linhas = new ManifestEntry("logs/b.txt", 1, new Dictionary&lt;string, ZoneMap&gt;()).Rows;   // 1
    /// </code>
    /// </example>
    public long Rows { get; }

    /// <summary>O <i>zone map</i> de cada coluna, pelo nome (comparação ordinal).</summary>
    /// <example>
    /// <code>
    /// var entrada = new ManifestEntry("logs/a.txt", 3, new Dictionary&lt;string, ZoneMap&gt; { ["ano"] = new(2023, 2024, 0) });
    /// var anos = entrada.Zones["ano"];
    /// </code>
    /// </example>
    public IReadOnlyDictionary<string, ZoneMap> Zones { get; }
}
