using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MemQuery.Internal.Ordering;
using MemQuery.Internal.Predicates;
using MemQuery.Internal.Spill;

namespace MemQuery.Internal;

/// <summary>
/// Estado imutável de uma <see cref="Query{T}"/>: fonte, predicado (WHERE), ordenação, paginação e opções.
/// </summary>
/// <remarks>
/// A execução segue a ordem lógica do SQL: <c>FROM → WHERE → ORDER BY → OFFSET → FETCH</c>.
/// Uma operação que viria antes no SQL, aplicada depois de outra posterior (por exemplo, um
/// <c>Where</c> depois de <c>Take</c>), transforma a consulta atual em subconsulta (tabela derivada),
/// como faria o LINQ.
/// </remarks>
/// <typeparam name="T">Tipo das linhas.</typeparam>
internal sealed record QueryState<T>(
    IEnumerable<T> Source,
    string SourceDescription,
    IPredicate<T>? Predicate,
    IReadOnlyList<IOrderingSpecification<T>> Orderings,
    int Skip,
    int? Take,
    MemQueryOptions Options,
    SpillPlan<T>? Spill = null)
{
    public static QueryState<T> From(IEnumerable<T> source, string description, MemQueryOptions options)
        => new(source, description, null, [], 0, null, options);

    public bool HasPaging => Skip > 0 || Take is not null;

    public QueryState<T> AsSubquery() => From(Execute(), "(" + Describe() + ")", Options) with { Spill = Spill };

    public IEnumerable<T> Execute()
    {
        // Com pushdown (ADR 0033), o WHERE roda dentro da origem, antes da fila de linhas do motor de lote.
        var rows = Source is IPushdownSource<T> pushdown ? Filtered(pushdown) : Filtered(Source);
        // ORDER BY com FETCH FIRST: só as Skip + Take primeiras linhas ficam na memória (Top-N com heap, ADR 0034).
        // Stryker disable once Equality : sem o heap, a ordenação completa dá o mesmo resultado; a diferença é só de memória.
        var ordered = Orderings.Count > 0;
        if (ordered && Take is { } first && (long)Skip + first <= Array.MaxLength)
        {
            return TopN.Page(rows, Skip, first, new OrderingComparer<T>(Orderings));
        }

        // ORDER BY com WithSpill: o que passa do orçamento vai para o disco temporário (ordenação externa, ADR 0035).
        rows = ordered && Spill is { } spill ? ExternalSort.Sort(rows, new OrderingComparer<T>(Orderings), spill) : ApplyOrdering(rows);

        if (Skip != 0)   // nunca negativo (Skip valida)
        {
            rows = rows.Skip(Skip);
        }

        if (Take is { } take)
        {
            rows = rows.Take(take);
        }

        return rows;
    }

    /// <summary>
    /// SELECT empurrado para a origem (ADR 0033): só quando a origem aceita <i>pushdown</i> e a consulta não tem
    /// <c>ORDER BY</c> nem paginação, que precisam das linhas antes da projeção.
    /// </summary>
    /// <returns>A origem filtrada e projetada, ou <see langword="null"/> quando a projeção fica depois.</returns>
    public IEnumerable<TResult>? PushSelect<TResult>(Func<T, TResult> projection)
        => Orderings.Count == 0 && !HasPaging && Source is IPushdownSource<T> pushdown ? Filtered(pushdown).Select(projection) : null;

    /// <summary>
    /// Agregação empurrada para a origem (ADR 0034): cada leitor agrega a sua parte e as partes são combinadas. Só quando a
    /// origem aceita <i>pushdown</i> e a consulta não tem <c>ORDER BY</c> (que muda o resultado de <c>STRING_AGG</c> e
    /// afins) nem paginação.
    /// </summary>
    /// <returns>Se agregou; quando não, quem chamou agrega as linhas de <see cref="Execute"/>.</returns>
    public bool TryPushAggregate<TState>(Func<TState> create, Action<TState, T> add, Action<TState, TState> merge, out TState result)
    {
        if (Orderings.Count == 0 && !HasPaging && Source is IPushdownSource<T> pushdown)
        {
            result = Filtered(pushdown).Aggregate(create, add, merge);
            return true;
        }

        result = default!;
        return false;
    }

    private IEnumerable<T> Filtered(IEnumerable<T> rows)
        => Predicate is { } predicate ? rows.Where(row => predicate.Evaluate(row).IsTrue) : rows;

    private IPushdownSource<T> Filtered(IPushdownSource<T> rows)
        => Predicate is { } predicate ? rows.Where(row => predicate.Evaluate(row).IsTrue) : rows;

    private IEnumerable<T> ApplyOrdering(IEnumerable<T> rows)
    {
        if (Orderings.Count == 0)
        {
            return rows;
        }

        var ordered = Orderings[0].OrderFirst(rows);
        for (var i = 1; i < Orderings.Count; i++)
        {
            ordered = Orderings[i].OrderNext(ordered);
        }

        return ordered;
    }

    public string Describe()
    {
        var text = new StringBuilder("SELECT * FROM ").Append(SourceDescription);

        if (Predicate is { } predicate)
        {
            text.Append(" WHERE ").Append(predicate.Describe());
        }

        if (Orderings.Count > 0)
        {
            text.Append(" ORDER BY ").AppendJoin(", ", Orderings.Select(o => o.Describe()));
        }

        if (Skip > 0)
        {
            text.Append(" OFFSET ").Append(Skip).Append(" ROWS");
        }

        if (Take is { } take)
        {
            text.Append(" FETCH FIRST ").Append(take).Append(" ROWS ONLY");
        }

        return text.ToString();
    }
}
