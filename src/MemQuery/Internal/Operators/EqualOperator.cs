using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary><c>= valor</c>.</summary>
internal sealed class EqualOperator<TProp>(TProp value, IEqualityComparer<TProp> comparer) : IValueOperator<TProp>
{
    public bool Test(TProp candidate) => comparer.Equals(candidate, value);

    public string Describe() => "= " + SqlLiteral.Format(value);
}
