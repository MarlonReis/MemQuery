using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>NOT ( ... )</c>: <c>NOT UNKNOWN</c> continua <c>UNKNOWN</c>.</summary>
internal sealed class NotPredicate<T>(IPredicate<T> inner) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => !inner.Evaluate(row);

    public string Describe() => $"NOT ({inner.Describe()})";
}
