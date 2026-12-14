using System;
using System.Collections.Generic;
using System.Linq;

namespace MemQuery.Batch;

/// <summary>
/// O manifesto de um lote (ADR 0037): onde guardar, que colunas ganham <i>zone map</i>, se retoma do <i>checkpoint</i>
/// e que arquivos já conhecidos pular pelo <i>zone map</i>. Imutável.
/// </summary>
/// <typeparam name="T">Tipo do item que o leitor do formato devolve.</typeparam>
/// <example>
/// <code>
/// var manifesto = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest")))
/// {
///     Columns = [new ZoneColumn&lt;string&gt;("tamanho", l =&gt; l.Length)],
///     Resume = true,
/// };
/// var lido = FileBatch.ReadWithManifest(FileSet.Glob("logs/**/*.txt"), new Linhas(), manifesto, new FileBatchOptions { FileSystem = new ArquivosEmMemoria() });
/// </code>
/// </example>
public sealed class ManifestOptions<T>
{
    private readonly IReadOnlyList<ZoneColumn<T>> _columns = [];

    /// <summary>Cria as opções com o lugar do manifesto.</summary>
    /// <param name="store">Onde o manifesto fica guardado.</param>
    /// <exception cref="ArgumentNullException">Quando <paramref name="store"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var soCheckpoint = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest"))) { Resume = true };
    /// </code>
    /// </example>
    public ManifestOptions(IManifestStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        Store = store;
    }

    /// <summary>Onde o manifesto fica guardado.</summary>
    /// <example>
    /// <code>
    /// var lidos = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest"))).Store.Load();
    /// </code>
    /// </example>
    public IManifestStore Store { get; }

    /// <summary>As colunas com <i>zone map</i>, de nomes distintos. Padrão: nenhuma (só caminho e linhas).</summary>
    /// <exception cref="ArgumentNullException">Quando o valor ou uma coluna é nulo.</exception>
    /// <exception cref="ArgumentException">Quando dois nomes se repetem.</exception>
    /// <example>
    /// <code>
    /// var comTamanho = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest")))
    /// {
    ///     Columns = [new ZoneColumn&lt;string&gt;("tamanho", l =&gt; l.Length)],
    /// };
    /// </code>
    /// </example>
    public IReadOnlyList<ZoneColumn<T>> Columns
    {
        get => _columns;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            ZoneColumn<T>[] columns = [.. value];
            if (columns.Any(c => c is null))
            {
                throw new ArgumentNullException(nameof(value), "A lista de colunas tem uma coluna nula.");
            }

            if (columns.DistinctBy(c => c.Name, StringComparer.Ordinal).Count() != columns.Length)
            {
                throw new ArgumentException("Duas colunas do manifesto têm o mesmo nome.", nameof(value));
            }

            _columns = columns;
        }
    }

    /// <summary>
    /// Retomar do <i>checkpoint</i>: pular os arquivos que o manifesto já tem, lidos por inteiro numa execução
    /// anterior. Padrão: falso (lê todos e regrava as entradas).
    /// </summary>
    /// <example>
    /// <code>
    /// var retomar = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest"))) { Resume = true };
    /// </code>
    /// </example>
    public bool Resume { get; init; }

    /// <summary>
    /// Que arquivos já conhecidos ler: um arquivo do manifesto em que o filtro dá falso é pulado sem ser aberto.
    /// Arquivos novos são sempre lidos. Padrão: nulo (lê todos).
    /// </summary>
    /// <example>
    /// <code>
    /// // SQL: SELECT ... WHERE tamanho BETWEEN 4 AND 10  →  pula os arquivos sem nenhuma linha nesse tamanho
    /// var poda = new ManifestOptions&lt;string&gt;(new FileManifestStore(Path.Combine(Path.GetTempPath(), "logs.manifest")))
    /// {
    ///     Columns = [new ZoneColumn&lt;string&gt;("tamanho", l =&gt; l.Length)],
    ///     Filter = e =&gt; e.Zones["tamanho"].Overlaps(4, 10),
    /// };
    /// </code>
    /// </example>
    public Func<ManifestEntry, bool>? Filter { get; init; }
}
