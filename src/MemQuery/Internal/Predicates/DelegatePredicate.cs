using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>Predicado livre em C# (<c>Filter</c>, <c>EXISTS</c>): nunca é <c>UNKNOWN</c>.</summary>
internal sealed class DelegatePredicate<T>(Func<T, bool> predicate, string description) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => SqlBool.FromBoolean(predicate(row));

    public string Describe() => description;
}
