using System;
using System.Diagnostics.Contracts;
using MemQuery.Batch;
using MemQuery.Internal.Spill;

namespace MemQuery;

// Spill em disco temporário (ADR 0035): os operadores que guardam linhas respeitam um orçamento de memória.
public sealed partial class Query<T>
{
    /// <summary>
    /// Deixa a consulta gravar linhas em disco temporário quando passam do orçamento de memória, com as opções padrão
    /// (<see cref="SpillOptions.Default"/>). Hoje vale para o <c>ORDER BY</c> sem <c>Take</c>: ordenação externa com
    /// <i>merge</i> k-vias, com o mesmo resultado da ordenação na memória.
    /// </summary>
    /// <param name="codec">Grava, lê e estima as linhas (veja <see cref="RowCodec"/>).</param>
    /// <returns>A mesma consulta, com <i>spill</i>.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="codec"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var nomes = q.Select(f =&gt; f.Nome).WithSpill(RowCodec.Text).OrderBy(n =&gt; n).ToList();
    /// // SELECT Nome FROM funcionarios ORDER BY Nome, sem guardar mais de 1 GB na memória
    /// </code>
    /// </example>
    [Pure]
    public Query<T> WithSpill(IRowCodec<T> codec) => WithSpill(codec, SpillOptions.Default);

    /// <summary>
    /// Deixa a consulta gravar linhas em disco temporário quando passam do orçamento de memória das
    /// <paramref name="options"/>. Hoje vale para o <c>ORDER BY</c> sem <c>Take</c> (com <c>Take</c>, o Top-N com heap
    /// já guarda só as linhas pedidas).
    /// </summary>
    /// <remarks>
    /// O resultado é o mesmo da ordenação na memória, estável (empates na ordem de chegada). A consulta continua
    /// adiada: nada é lido nem gravado até enumerar, e parar a enumeração fecha e apaga os arquivos de trabalho.
    /// </remarks>
    /// <param name="codec">Grava, lê e estima as linhas (veja <see cref="RowCodec"/>).</param>
    /// <param name="options">Orçamento, disco temporário e vias do <i>merge</i>.</param>
    /// <returns>A mesma consulta, com <i>spill</i>.</returns>
    /// <exception cref="ArgumentNullException">Quando algum argumento é nulo.</exception>
    /// <example>
    /// <code>
    /// var orcamento = new MemoryBudget(256L * 1024 * 1024);
    /// var ids = q.Select(f =&gt; f.Id).WithSpill(RowCodec.Int4, new SpillOptions { Budget = orcamento }).OrderByDescending(i =&gt; i).ToList();
    /// // SELECT Id FROM funcionarios ORDER BY Id DESC
    /// </code>
    /// </example>
    [Pure]
    public Query<T> WithSpill(IRowCodec<T> codec, SpillOptions options)
    {
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(options);
        return new(_state with { Spill = new SpillPlan<T>(codec, options) });
    }
}
