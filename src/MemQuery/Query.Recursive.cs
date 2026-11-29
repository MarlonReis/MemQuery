using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using MemQuery.Internal;

namespace MemQuery;

// WITH RECURSIVE. Uma CTE comum é só uma variável C#: var ti = q.Where(...); e depois use ti quantas vezes quiser.
public static partial class Query
{
    /// <summary>Limite padrão de iterações de <see cref="WithRecursive{T}"/>.</summary>
    public const int DefaultMaxRecursion = 1000;

    /// <summary>
    /// <c>WITH RECURSIVE cte AS (âncora UNION ALL passo)</c>: começa com <paramref name="anchor"/> e aplica
    /// <paramref name="step"/> às linhas produzidas na iteração anterior, até o passo não produzir nada.
    /// </summary>
    /// <remarks>
    /// As linhas saem em ordem de nível (a âncora primeiro). A execução é adiada e em fluxo. Para evitar laço infinito
    /// em dados com ciclos, use <see cref="WithRecursiveDistinct{T}"/> ou ajuste <paramref name="maxRecursion"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Todos os subordinados (diretos e indiretos) do gerente 1:
    /// var equipe = Query.WithRecursive(
    ///     funcionarios.Where(f =&gt; f.GerenteId == 1),
    ///     nivel =&gt; nivel.InnerJoin(funcionarios, n =&gt; n.Id, f =&gt; f.GerenteId, (n, f) =&gt; f));
    /// </code>
    /// </example>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="anchor">Parte não recursiva.</param>
    /// <param name="step">Parte recursiva: recebe as linhas da iteração anterior (a "tabela de trabalho").</param>
    /// <param name="maxRecursion">Máximo de iterações do passo; padrão <see cref="DefaultMaxRecursion"/>.</param>
    /// <param name="options">Opções das consultas criadas; padrão: <see cref="FluentQueryOptions.Default"/>.</param>
    /// <returns>A consulta recursiva.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="anchor"/> ou <paramref name="step"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="maxRecursion"/> é negativo.</exception>
    /// <exception cref="RecursionLimitExceededException">Na execução, quando o limite de iterações é ultrapassado.</exception>
    [Pure]
    public static Query<T> WithRecursive<T>(
        IEnumerable<T> anchor, Func<Query<T>, IEnumerable<T>> step, int maxRecursion = DefaultMaxRecursion, FluentQueryOptions? options = null)
        => Recursive(anchor, step, maxRecursion, options, comparer: null, distinct: false);

    /// <summary>
    /// <c>WITH RECURSIVE cte AS (âncora UNION passo)</c>: como <see cref="WithRecursive{T}"/>, descartando linhas já
    /// produzidas. Termina em dados com ciclos (um grafo, por exemplo).
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="anchor">Parte não recursiva.</param>
    /// <param name="step">Parte recursiva: recebe só as linhas novas da iteração anterior.</param>
    /// <param name="comparer">Igualdade das linhas; padrão: ordinal para texto.</param>
    /// <param name="maxRecursion">Máximo de iterações do passo.</param>
    /// <param name="options">Opções das consultas criadas.</param>
    /// <returns>A consulta recursiva, sem duplicados.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="anchor"/> ou <paramref name="step"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="maxRecursion"/> é negativo.</exception>
    /// <exception cref="RecursionLimitExceededException">Na execução, quando o limite de iterações é ultrapassado.</exception>
    /// <example>
    /// <code>
    /// // Cadeia de gestores a partir do funcionário 5, sem repetir ninguém (UNION em vez de UNION ALL):
    /// var gestores = Query.WithRecursiveDistinct(
    ///     funcionarios.Where(f =&gt; f.Id == 5),
    ///     atual =&gt; atual.InnerJoin(funcionarios, a =&gt; a.GerenteId, f =&gt; (int?)f.Id, (a, f) =&gt; f));
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> WithRecursiveDistinct<T>(
        IEnumerable<T> anchor, Func<Query<T>, IEnumerable<T>> step, IEqualityComparer<T>? comparer = null,
        int maxRecursion = DefaultMaxRecursion, FluentQueryOptions? options = null)
        => Recursive(anchor, step, maxRecursion, options, comparer ?? Comparers<T>.Equality, distinct: true);

    private static Query<T> Recursive<T>(
        IEnumerable<T> anchor, Func<Query<T>, IEnumerable<T>> step, int maxRecursion, FluentQueryOptions? options,
        IEqualityComparer<T>? comparer, bool distinct)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentOutOfRangeException.ThrowIfNegative(maxRecursion);
        var opts = options ?? FluentQueryOptions.Default;
        return new Query<T>(RecursiveRows(anchor, step, maxRecursion, opts, distinct ? comparer : null), opts, distinct ? "WITH RECURSIVE ... UNION" : "WITH RECURSIVE ... UNION ALL");
    }

    private static IEnumerable<T> RecursiveRows<T>(
        IEnumerable<T> anchor, Func<Query<T>, IEnumerable<T>> step, int maxRecursion, FluentQueryOptions options, IEqualityComparer<T>? distinct)
    {
        var seen = distinct is null ? null : new HashSet<T>(distinct);
        var work = new List<T>();
        foreach (var row in Fresh(anchor, seen, work))
        {
            yield return row;
        }

        for (var iteration = 0; work.Count > 0; iteration++)
        {
            if (iteration == maxRecursion)
            {
                throw new RecursionLimitExceededException(
                    $"WITH RECURSIVE passou de {maxRecursion} iterações. Verifique se os dados têm ciclos (use WithRecursiveDistinct) ou aumente maxRecursion.");
            }

            var next = new List<T>();
            foreach (var row in Fresh(step(new Query<T>(work, options)) ?? [], seen, next))
            {
                yield return row;
            }

            work = next;
        }
    }

    // Linhas ainda não vistas (no UNION), acrescentadas à próxima tabela de trabalho à medida que saem.
    private static IEnumerable<T> Fresh<T>(IEnumerable<T> rows, HashSet<T>? seen, List<T> work)
    {
        foreach (var row in rows)
        {
            if (seen is null || seen.Add(row))
            {
                work.Add(row);
                yield return row;
            }
        }
    }
}
