using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary><c>IN (...)</c>; a lista é materializada na construção.</summary>
internal sealed class InOperator<TProp>(IReadOnlyCollection<TProp> values, IEqualityComparer<TProp> comparer) : IValueOperator<TProp>
{
    private readonly HashSet<TProp> _set = new(values, comparer);

    public bool Test(TProp candidate) => _set.Contains(candidate);

    public string Describe() => "IN " + SqlLiteral.FormatList(values);
}
