using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>( ... )</c>: grupo explícito.</summary>
internal sealed class GroupPredicate<T>(IPredicate<T> inner) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => inner.Evaluate(row);

    public string Describe() => $"({inner.Describe()})";
}
