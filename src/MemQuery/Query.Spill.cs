using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics.Contracts;
using MemQuery.Batch;
using MemQuery.Internal.Spill;

namespace MemQuery;

// Spill em disco temporário (ADR 0035): os operadores que guardam linhas respeitam um orçamento de memória.
public sealed partial class Query<T>
{
    /// <summary>
    /// Deixa a consulta gravar linhas em disco temporário quando passam do orçamento de memória, com as opções padrão
    /// (<see cref="SpillOptions.Default"/>): o <c>ORDER BY</c> sem <c>Take</c> vira uma ordenação externa (ADR 0035), e
    /// <c>GroupBy</c>, <c>Distinct</c>, junções e janelas com <c>partitionBy</c> usam Grace hash (ADR 0036).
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
    /// <paramref name="options"/>: <c>ORDER BY</c> sem <c>Take</c> (ordenação externa, ADR 0035; com <c>Take</c>, o
    /// Top-N com heap já guarda só as linhas pedidas), <c>GroupBy</c>, <c>Distinct</c>, junções (quando o outro lado
    /// também é uma consulta com <c>WithSpill</c>) e janelas com <c>partitionBy</c> (Grace hash, ADR 0036).
    /// </summary>
    /// <remarks>
    /// A ordenação dá o mesmo resultado da ordenação na memória, estável. Os operadores de hash dão as mesmas linhas;
    /// quando gravam partições em disco, a ordem passa a ser a das partições (use <c>OrderBy</c> para fixá-la). A
    /// consulta continua adiada: nada é lido nem gravado até enumerar, e parar a enumeração fecha e apaga os arquivos
    /// de trabalho.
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

    /// <summary><c>SELECT DISTINCT</c>; com <i>spill</i>, lote a lote pelo Grace hash (ADR 0036), e o resultado continua com <i>spill</i>.</summary>
    private Query<T> DistinctRows(IEqualityComparer<T> comparer)
    {
        if (_state.Spill is not { } plan)
        {
            return Derive(AsEnumerable().Distinct(comparer), "SELECT DISTINCT");
        }

        var rows = GraceHash.Batches(AsEnumerable(), row => row is null ? 0 : comparer.GetHashCode(row), plan).SelectMany(batch => batch.Distinct(comparer));
        var distinct = Derive(rows, "SELECT DISTINCT");
        return new(distinct._state with { Spill = plan });
    }

    /// <summary>O <i>spill</i> de uma consulta do MemQuery usada como o outro lado de uma junção.</summary>
    private static SpillPlan<TOther>? SpillOf<TOther>(IEnumerable<TOther> other) => other is Query<TOther> query ? query._state.Spill : null;

    /// <summary>Junção por Grace hash quando os dois lados têm <i>spill</i> (ADR 0036); senão, na memória.</summary>
    private static IEnumerable<TResult> SpillJoin<TLeft, TRight, TKey, TResult>(
        IEnumerable<TLeft> left, SpillPlan<TLeft>? leftPlan, IEnumerable<TRight> right, SpillPlan<TRight>? rightPlan,
        Func<TLeft, TKey> leftKey, Func<TRight, TKey> rightKey, Func<IEnumerable<TLeft>, IEnumerable<TRight>, IEnumerable<TResult>> inMemory)
        => leftPlan is not null && rightPlan is not null
            ? GraceJoin.Join(left, right, new(leftPlan, row => GraceHash.Hash(leftKey(row)), rightPlan, row => GraceHash.Hash(rightKey(row))), inMemory)
            : inMemory(left, right);
}
