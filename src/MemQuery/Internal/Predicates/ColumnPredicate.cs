using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>[NOT] coluna operador</c>: coluna nula resulta em <c>UNKNOWN</c>, também negada.</summary>
internal sealed class ColumnPredicate<T, TProp>(IColumnAccessor<T, TProp> column, IValueOperator<TProp> op, bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row)
    {
        var value = column.Get(row);
        return value.HasValue ? SqlBool.FromBoolean(op.Test(value.Value) != negated) : SqlBool.Unknown;
    }

    public string Describe() => negated ? $"NOT {column.Name} {op.Describe()}" : $"{column.Name} {op.Describe()}";
}
