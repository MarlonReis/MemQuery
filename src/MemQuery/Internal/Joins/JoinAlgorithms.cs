using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace MemQuery.Internal.Joins;

/// <summary>
/// Algoritmos de junção por hash. Regras do SQL: chaves nulas (ou compostas com parte nula) nunca casam;
/// o lado indexado é lido uma vez; cada chave é avaliada uma vez por linha.
/// </summary>
internal static class JoinAlgorithms
{
    public static IEnumerable<TResult> Inner<TLeft, TRight, [DynamicallyAccessedMembers(JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Func<TLeft, TKey> leftKey, Func<TRight, TKey> rightKey,
        Func<TLeft, TRight, TResult> result)
    {
        var index = JoinIndex<TRight, TKey>.Build(right, rightKey);

        foreach (var l in left)
        {
            foreach (var r in index.Matches(leftKey(l)))
            {
                yield return result(l, r.Item);
            }
        }
    }

    public static IEnumerable<TResult> Left<TLeft, TRight, [DynamicallyAccessedMembers(JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Func<TLeft, TKey> leftKey, Func<TRight, TKey> rightKey,
        Func<TLeft, Maybe<TRight>, TResult> result)
    {
        var index = JoinIndex<TRight, TKey>.Build(right, rightKey);

        foreach (var l in left)
        {
            var matched = false;
            foreach (var r in index.Matches(leftKey(l)))
            {
                matched = true;
                yield return result(l, Maybe<TRight>.Some(r.Item));
            }

            if (!matched)
            {
                yield return result(l, Maybe<TRight>.None);
            }
        }
    }

    public static IEnumerable<TResult> Full<TLeft, TRight, [DynamicallyAccessedMembers(JoinKey.KeyMembers)] TKey, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Func<TLeft, TKey> leftKey, Func<TRight, TKey> rightKey,
        Func<Maybe<TLeft>, Maybe<TRight>, TResult> result)
    {
        var index = JoinIndex<TRight, TKey>.Build(right, rightKey);
        var matchedRights = new bool[index.Count];

        foreach (var l in left)
        {
            var matched = false;
            foreach (var r in index.Matches(leftKey(l)))
            {
                matched = true;
                matchedRights[r.Index] = true;
                yield return result(Maybe<TLeft>.Some(l), Maybe<TRight>.Some(r.Item));
            }

            if (!matched)
            {
                yield return result(Maybe<TLeft>.Some(l), Maybe<TRight>.None);
            }
        }

        foreach (var r in Unmatched(index, matchedRights))
        {
            yield return result(Maybe<TLeft>.None, Maybe<TRight>.Some(r));
        }
    }

    private static IEnumerable<TRight> Unmatched<TRight, [DynamicallyAccessedMembers(JoinKey.KeyMembers)] TKey>(JoinIndex<TRight, TKey> index, bool[] matched)
    {
        for (var i = 0; i < index.Count; i++)
        {
            if (!matched[i])
            {
                yield return index[i];
            }
        }
    }

    public static IEnumerable<TResult> Cross<TLeft, TRight, TResult>(
        IEnumerable<TLeft> left, IEnumerable<TRight> right, Func<TLeft, TRight, TResult> result)
    {
        // O lado direito é lido uma única vez (pode só enumerar uma vez ou ser caro de recalcular).
        var rights = right.ToList();

        foreach (var l in left)
        {
            foreach (var r in rights)
            {
                yield return result(l, r);
            }
        }
    }
}
