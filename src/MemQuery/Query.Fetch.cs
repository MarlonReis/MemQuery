using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Linq;

namespace MemQuery;

// FETCH FIRST n ROWS WITH TIES e TABLESAMPLE.
public sealed partial class Query<T>
{
    /// <summary>
    /// <c>FETCH FIRST n ROWS WITH TIES</c>: as primeiras <paramref name="count"/> linhas e mais as que empatam com a
    /// última delas em todo o <c>ORDER BY</c>.
    /// </summary>
    /// <param name="count">Quantidade mínima de linhas (≥ 0).</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="count"/> é negativo.</exception>
    /// <exception cref="InvalidOperationException">Quando a consulta não tem <c>ORDER BY</c> (o SQL também exige).</exception>
    /// <example>
    /// <code>
    /// var podio = q.OrderByDescending(f =&gt; f.Salario, NullOrdering.Last).TakeWithTies(3).ToList();   // FETCH FIRST 3 ROWS WITH TIES: os dois de 5000 entram
    /// </code>
    /// </example>
    [Pure]
    public Query<T> TakeWithTies(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var state = _state.Take is null ? _state : _state.AsSubquery();
        if (state.Orderings.Count == 0)
        {
            throw new InvalidOperationException("WITH TIES exige ORDER BY: chame OrderBy antes de TakeWithTies.");
        }

        var orderings = state.Orderings;
        return Derive(WithTies(state.Execute(), count, orderings), $"FETCH FIRST {count} ROWS WITH TIES");
    }

    /// <summary>
    /// <c>TABLESAMPLE BERNOULLI (percentual) [REPEATABLE (semente)]</c>: mantém cada linha com probabilidade
    /// <paramref name="percent"/>/100, de forma independente.
    /// </summary>
    /// <remarks>Com <paramref name="seed"/>, a amostra é a mesma a cada execução (para a mesma fonte); sem semente, muda a cada execução.</remarks>
    /// <param name="percent">Percentual entre 0 e 100.</param>
    /// <param name="seed">Semente (<c>REPEATABLE</c>); <see langword="null"/> para uma amostra nova a cada execução.</param>
    /// <returns>Nova consulta.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Quando o percentual está fora de [0, 100].</exception>
    /// <example>
    /// <code>
    /// var amostra = q.Sample(50, seed: 42).ToList();   // TABLESAMPLE BERNOULLI (50) REPEATABLE (42)
    /// </code>
    /// </example>
    [Pure]
    public Query<T> Sample(double percent, int? seed = null)
    {
        if (percent is < 0 or > 100 || double.IsNaN(percent))
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "O percentual da amostra deve estar entre 0 e 100.");
        }

        var description = $"TABLESAMPLE BERNOULLI ({percent.ToString(System.Globalization.CultureInfo.InvariantCulture)})" + (seed is { } s ? $" REPEATABLE ({s})" : string.Empty);
        return Derive(Bernoulli(AsEnumerable(), percent / 100, seed), description);
    }

    private static IEnumerable<T> WithTies(IEnumerable<T> ordered, int count, IReadOnlyList<Internal.Ordering.IOrderingSpecification<T>> orderings)
    {
        if (count == 0)
        {
            yield break;
        }

        var taken = 0;
        T last = default!;
        foreach (var row in ordered)
        {
            if (taken >= count && !orderings.All(o => o.Compare(last, row) == 0))
            {
                yield break;
            }

            last = row;
            taken++;
            yield return row;
        }
    }

    [SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "Amostragem estatística, não segurança.")]
    private static IEnumerable<T> Bernoulli(IEnumerable<T> rows, double probability, int? seed)
    {
        var random = seed is { } s ? new Random(s) : new Random();
        foreach (var row in rows)
        {
            if (random.NextDouble() < probability)   // [0, 1) contra a fração: 100% sempre entra, 0% nunca
            {
                yield return row;
            }
        }
    }
}
