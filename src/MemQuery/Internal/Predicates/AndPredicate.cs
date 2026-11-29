using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>a AND b</c> (três valores; FALSE em qualquer lado decide sem avaliar o outro).</summary>
internal sealed class AndPredicate<T>(IPredicate<T> left, IPredicate<T> right) : IPredicate<T>
{
    public IPredicate<T> Left { get; } = left;

    public IPredicate<T> Right { get; } = right;

    public SqlBool Evaluate(T row)
    {
        var first = Left.Evaluate(row);
        return first.IsFalse ? first : first & Right.Evaluate(row);
    }

    public string Describe() => $"{Left.Describe()} AND {Right.Describe()}";
}
