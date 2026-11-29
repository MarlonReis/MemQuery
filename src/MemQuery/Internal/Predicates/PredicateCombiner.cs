using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>Combina predicados respeitando a precedência do SQL: <c>AND</c> liga mais forte que <c>OR</c>.</summary>
/// <remarks>
/// <c>Where(a).Or(b).And(c)</c> equivale a <c>a OR (b AND c)</c>, exatamente como o texto
/// <c>WHERE a OR b AND c</c> seria lido por um banco. Use <c>AndGroup</c>/<c>OrGroup</c> para outro agrupamento.
/// </remarks>
internal static class PredicateCombiner
{
    public static IPredicate<T> Combine<T>(IPredicate<T>? current, LogicalOperator op, IPredicate<T> next)
    {
        if (current is null)
        {
            return next;
        }

        if (op == LogicalOperator.Or)
        {
            return new OrPredicate<T>(current, next);
        }

        // AND se liga ao último termo do OR (o mais à direita), não à expressão inteira.
        return current is OrPredicate<T> or
            ? new OrPredicate<T>(or.Left, Combine(or.Right, LogicalOperator.And, next))
            : new AndPredicate<T>(current, next);
    }

    public static Func<T, bool> ToFunc<T>(IPredicate<T>? predicate)
        => predicate is null ? static _ => true : row => predicate.Evaluate(row).IsTrue;
}
