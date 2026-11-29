using System;

namespace MemQuery.Internal.Predicates;

/// <summary>
/// <c>coluna IS [NOT] TRUE|FALSE</c>: como <c>IS NULL</c>, nunca é <c>UNKNOWN</c>. <c>NULL IS TRUE</c> é <c>FALSE</c>,
/// então <c>NULL IS NOT TRUE</c> é <c>TRUE</c>.
/// </summary>
internal sealed class BooleanTestPredicate<T, TProp>(IColumnAccessor<T, TProp> column, Func<TProp, bool> test, string value, bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row)
    {
        var cell = column.Get(row);
        return SqlBool.FromBoolean((cell.HasValue && test(cell.Value)) != negated);
    }

    public string Describe() => $"{column.Name} IS {(negated ? "NOT " : "")}{value}";
}
