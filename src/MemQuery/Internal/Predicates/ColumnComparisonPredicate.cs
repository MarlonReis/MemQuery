using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>[NOT] coluna operador outra_coluna</c>: qualquer lado nulo resulta em <c>UNKNOWN</c>.</summary>
internal sealed class ColumnComparisonPredicate<T, TProp>(
    IColumnAccessor<T, TProp> left,
    IColumnAccessor<T, TProp> right,
    Func<TProp, TProp, bool> relation,
    string symbol,
    bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row)
    {
        var a = left.Get(row);
        var b = right.Get(row);
        return a.HasValue && b.HasValue ? SqlBool.FromBoolean(relation(a.Value, b.Value) != negated) : SqlBool.Unknown;
    }

    public string Describe() => negated ? $"NOT {left.Name} {symbol} {right.Name}" : $"{left.Name} {symbol} {right.Name}";
}
