using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary><c>coluna IS [NOT] NULL</c> (inclui caminho ausente): nunca é <c>UNKNOWN</c>.</summary>
internal sealed class NullPredicate<T, TProp>(IColumnAccessor<T, TProp> column, bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => SqlBool.FromBoolean(column.Get(row).IsNullOrMissing != negated);

    public string Describe() => negated ? $"{column.Name} IS NOT NULL" : $"{column.Name} IS NULL";
}
