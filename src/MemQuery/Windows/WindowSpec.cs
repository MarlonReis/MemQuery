using System;
using System.Linq.Expressions;

namespace MemQuery;

/// <summary>
/// Janela nomeada (<c>WINDOW w AS (PARTITION BY ... ORDER BY ...)</c>): defina uma vez e reutilize em várias funções.
/// Imutável e segura para compartilhar.
/// </summary>
/// <example>
/// <code>
/// var porDepto = new WindowSpec&lt;Funcionario, decimal?&gt;(f =&gt; f.Salario, partitionBy: f =&gt; f.Departamento?.Nome, descending: true);
/// var posicao = q.WithWindow(WindowFunctions.Rank&lt;Funcionario&gt;(), porDepto);
/// var faixa = q.WithWindow(WindowFunctions.Ntile&lt;Funcionario&gt;(4), porDepto);
/// </code>
/// </example>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TOrder">Tipo da chave de ordenação.</typeparam>
/// <param name="orderBy">ORDER BY da janela.</param>
/// <param name="partitionBy">PARTITION BY (opcional).</param>
/// <param name="descending">Ordem decrescente.</param>
/// <param name="nulls">Posição dos nulos.</param>
public sealed class WindowSpec<T, TOrder>(
    Expression<Func<T, TOrder>> orderBy,
    Func<T, object?>? partitionBy = null,
    bool descending = false,
    NullOrdering nulls = NullOrdering.Default)
{
    /// <summary>ORDER BY da janela.</summary>
    public Expression<Func<T, TOrder>> OrderBy { get; } = orderBy ?? throw new ArgumentNullException(nameof(orderBy));

    /// <summary>PARTITION BY (nulo = uma única partição).</summary>
    public Func<T, object?>? PartitionBy { get; } = partitionBy;

    /// <summary>Ordem decrescente.</summary>
    public bool Descending { get; } = descending;

    /// <summary>Posição dos nulos.</summary>
    public NullOrdering Nulls { get; } = nulls;
}
