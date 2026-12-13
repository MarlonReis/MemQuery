using System;
using MemQuery.Batch.Internal;

namespace MemQuery.Batch;

/// <summary>
/// <see cref="IMemoryBudget"/> com um limite fixo em bytes, seguro para vários operadores e threads ao mesmo tempo.
/// O motor nunca lê a memória da máquina sozinho: o limite vem de quem configura (ADR 0030 sugere 16 GB numa máquina de
/// 32 GB).
/// </summary>
/// <example>
/// <code>
/// var orcamento = new MemoryBudget(64L * 1024 * 1024);   // 64 MB
/// var nomes = q.Select(f =&gt; f.Nome).WithSpill(RowCodec.Text, new SpillOptions { Budget = orcamento }).OrderBy(n =&gt; n).ToList();
/// // SELECT Nome FROM funcionarios ORDER BY Nome, com o que passar de 64 MB em disco temporário
/// </code>
/// </example>
public sealed class MemoryBudget : IMemoryBudget
{
    // O tipo público não guarda estado mutável (PublicApiRulesTests): o total reservado mora num contador interno, com trava.
    private readonly Reservations _reservations = new();

    /// <summary>Cria um orçamento com o limite dado.</summary>
    /// <param name="limit">Limite em bytes; zero faz todo operador gravar em disco a cada linha.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="limit"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var umGiga = new MemoryBudget(1L &lt;&lt; 30);
    /// </code>
    /// </example>
    public MemoryBudget(long limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        Limit = limit;
    }

    /// <summary>O limite, em bytes.</summary>
    /// <example>
    /// <code>
    /// var limite = new MemoryBudget(1024).Limit;   // 1024
    /// </code>
    /// </example>
    public long Limit { get; }

    /// <inheritdoc/>
    public long Reserved => _reservations.Total;

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var orcamento = new MemoryBudget(100);
    /// var primeira = orcamento.TryReserve(60);   // true
    /// var segunda = orcamento.TryReserve(60);    // false: só restam 40
    /// </code>
    /// </example>
    public bool TryReserve(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return _reservations.TryAdd(bytes, Limit);
    }

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var orcamento = new MemoryBudget(100);
    /// orcamento.TryReserve(60);
    /// orcamento.Release(60);   // Reserved volta a 0; devolver de novo lança InvalidOperationException
    /// </code>
    /// </example>
    public void Release(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        _reservations.Remove(bytes);
    }
}
