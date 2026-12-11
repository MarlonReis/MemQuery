using System;
using System.Globalization;

namespace MemQuery.Internal.Predicates;

/// <summary>
/// <c>(coluna IS NULL OR teste)</c> e, negado, <c>(coluna IS NOT NULL AND NOT teste)</c>: como <c>IS NULL</c>, nunca é
/// <c>UNKNOWN</c>. Caminho ausente conta como nulo.
/// </summary>
internal sealed class NullOrPredicate<T, TProp>(
    IColumnAccessor<T, TProp> column,
    Func<TProp, bool> test,
    string sql,
    string negatedSql,
    bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row)
    {
        var cell = column.Get(row);
        return SqlBool.FromBoolean((cell.IsNullOrMissing || test(cell.Value)) != negated);
    }

    public string Describe()
        => negated
            ? $"({column.Name} IS NOT NULL AND {string.Format(CultureInfo.InvariantCulture, negatedSql, column.Name)})"
            : $"({column.Name} IS NULL OR {string.Format(CultureInfo.InvariantCulture, sql, column.Name)})";
}
