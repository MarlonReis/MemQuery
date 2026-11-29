using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>Predicado de três valores sobre a linha inteira (usado por operadores que tratam o NULL por conta própria).</summary>
internal sealed class RowPredicate<T>(Func<T, SqlBool> test, string description) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => test(row);

    public string Describe() => description;
}
