namespace MemQuery.Batch;

/// <summary>
/// Orçamento de memória dividido pelos operadores que guardam linhas (ADR 0035): antes de guardar, o operador
/// reserva; sem espaço, grava o que tem em disco temporário (<i>spill</i>) e libera. Um orçamento só para vários
/// operadores e consultas mantém o total abaixo do limite.
/// </summary>
/// <remarks>
/// As implementações precisam ser seguras para chamadas em paralelo. Os valores são estimativas em bytes (veja
/// <see cref="IRowCodec{T}.SizeOf"/>), não a medida exata do heap.
/// </remarks>
/// <example>
/// <code>
/// IMemoryBudget orcamento = new MemoryBudget(16L * 1024 * 1024 * 1024);   // 16 GB para os operadores
/// if (orcamento.TryReserve(4096))
/// {
///     orcamento.Release(4096);
/// }
/// </code>
/// </example>
public interface IMemoryBudget
{
    /// <summary>Bytes reservados agora, por todos os operadores.</summary>
    /// <example>
    /// <code>
    /// var usados = new MemoryBudget(1024).Reserved;   // 0
    /// </code>
    /// </example>
    long Reserved { get; }

    /// <summary>Reserva <paramref name="bytes"/> se couberem no orçamento; senão, não reserva nada.</summary>
    /// <param name="bytes">Quantos bytes reservar; zero sempre cabe.</param>
    /// <returns><see langword="true"/> quando reservou.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">Quando <paramref name="bytes"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var cabe = new MemoryBudget(1024).TryReserve(2048);   // false: maior que o orçamento
    /// </code>
    /// </example>
    bool TryReserve(long bytes);

    /// <summary>Devolve ao orçamento bytes reservados antes.</summary>
    /// <param name="bytes">Quantos bytes devolver.</param>
    /// <exception cref="System.ArgumentOutOfRangeException">Quando <paramref name="bytes"/> é negativo.</exception>
    /// <exception cref="System.InvalidOperationException">Quando devolve mais do que está reservado.</exception>
    /// <example>
    /// <code>
    /// var orcamento = new MemoryBudget(1024);
    /// orcamento.TryReserve(100);
    /// orcamento.Release(100);   // Reserved volta a 0
    /// </code>
    /// </example>
    void Release(long bytes);
}
