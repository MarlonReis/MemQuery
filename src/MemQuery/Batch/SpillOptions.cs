using System;

namespace MemQuery.Batch;

/// <summary>
/// Opções do <i>spill</i> de uma consulta (ADR 0035): o orçamento de memória, o disco temporário e quantos arquivos
/// juntar de uma vez no <i>merge</i>. Imutável e validado no <c>init</c>.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new SpillOptions
/// {
///     Budget = new MemoryBudget(16L * 1024 * 1024 * 1024),   // o mesmo orçamento para todas as consultas
///     TempStorage = new TempFileStorage(Path.GetTempPath()),
///     MergeWidth = 128,
/// };
/// var nomes = q.Select(f =&gt; f.Nome).WithSpill(RowCodec.Text, opcoes).OrderBy(n =&gt; n).ToList();
/// </code>
/// </example>
public sealed record SpillOptions
{
    private readonly IMemoryBudget _budget = new MemoryBudget(1L << 30);
    private readonly ITempStorage _tempStorage = TempFileStorage.Default;
    private readonly int _mergeWidth = 64;

    /// <summary>Opções padrão: 1 GB de orçamento só para elas, a pasta temporária do sistema e 64 vias.</summary>
    public static SpillOptions Default { get; } = new();

    /// <summary>
    /// O orçamento de memória. Padrão: um <see cref="MemoryBudget"/> de 1 GB por instância de opções. Para que várias
    /// consultas dividam um limite, passe o mesmo orçamento a todas.
    /// </summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var pequeno = new SpillOptions { Budget = new MemoryBudget(64L * 1024 * 1024) };
    /// </code>
    /// </example>
    public IMemoryBudget Budget
    {
        get => _budget;
        init => _budget = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Onde ficam os arquivos de trabalho. Padrão: <see cref="TempFileStorage.Default"/>.</summary>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var outroDisco = new SpillOptions { TempStorage = new TempFileStorage(Path.GetTempPath()) };
    /// </code>
    /// </example>
    public ITempStorage TempStorage
    {
        get => _tempStorage;
        init => _tempStorage = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Quantos arquivos ordenados o <i>merge</i> lê ao mesmo tempo. Com mais arquivos que isso, junta em rodadas. Mais
    /// vias, menos rodadas e mais buffers abertos. Padrão: 64.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor é menor que 2.</exception>
    /// <example>
    /// <code>
    /// var hd = new SpillOptions { MergeWidth = 16 };   // HD mecânico: menos arquivos abertos
    /// </code>
    /// </example>
    public int MergeWidth
    {
        get => _mergeWidth;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 2);
            _mergeWidth = value;
        }
    }
}
