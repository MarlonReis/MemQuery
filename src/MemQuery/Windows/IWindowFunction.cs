using System.Collections.Generic;

namespace MemQuery;

/// <summary>
/// Função de janela (<c>ROW_NUMBER</c>, <c>RANK</c>, <c>LAG</c>...): calcula um valor por linha de uma partição.
/// Ponto de extensão para novas funções sem alterar o MemQuery (princípio aberto/fechado).
/// </summary>
/// <remarks>Contrato: devolve exatamente <see cref="WindowPartition{T}.Count"/> valores, na ordem da partição; deve ser pura.</remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TResult">Tipo do valor calculado.</typeparam>
/// <example>
/// <code>
/// var diferenca = vendas.WithWindow(new DiferencaDaMedia(), v =&gt; v.Dia, partitionBy: v =&gt; v.Loja).ToList();   // função de janela própria
///
/// public sealed class DiferencaDaMedia : IWindowFunction&lt;Venda, decimal&gt;
/// {
///     public IReadOnlyList&lt;decimal&gt; Compute(WindowPartition&lt;Venda&gt; partition)
///     {
///         var media = partition.Rows.Average(v =&gt; v.Valor);
///         return [.. partition.Rows.Select(v =&gt; v.Valor - media)];
///     }
/// }
/// </code>
/// </example>
public interface IWindowFunction<T, out TResult>
{
    /// <summary>Calcula os valores de uma partição.</summary>
    /// <param name="partition">Partição já ordenada.</param>
    /// <returns>Um valor por linha, na ordem de <see cref="WindowPartition{T}.Rows"/>.</returns>
    /// <example>
    /// <code>
    /// var posicoes = vendas.WithWindow(new Posicao(), v =&gt; v.Dia, partitionBy: v =&gt; v.Loja).ToList();   // 1, 2, 3 em cada loja
    ///
    /// public sealed class Posicao : IWindowFunction&lt;Venda, int&gt;
    /// {
    ///     public IReadOnlyList&lt;int&gt; Compute(WindowPartition&lt;Venda&gt; partition) =&gt; [.. Enumerable.Range(1, partition.Count)];
    /// }
    /// </code>
    /// </example>
    IReadOnlyList<TResult> Compute(WindowPartition<T> partition);
}
