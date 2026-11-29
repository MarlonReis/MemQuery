using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>
/// <c>[NOT] coluna operador</c> cujo teste já é de três valores (por exemplo, <c>IN</c> com <c>NULL</c> na lista
/// ou <c>BETWEEN</c> com limite nulo).
/// </summary>
internal sealed class ThreeValuedPredicate<T, TProp>(
    IColumnAccessor<T, TProp> column,
    Func<TProp, SqlBool> test,
    string description,
    bool negated) : IPredicate<T>
{
    public SqlBool Evaluate(T row)
    {
        var value = column.Get(row);
        if (!value.HasValue)
        {
            return SqlBool.Unknown;
        }

        var result = test(value.Value);
        return negated ? !result : result;
    }

    public string Describe() => negated ? $"NOT {column.Name} {description}" : $"{column.Name} {description}";
}
