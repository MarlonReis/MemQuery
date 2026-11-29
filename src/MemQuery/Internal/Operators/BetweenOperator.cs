using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary><c>BETWEEN low AND high</c> (inclusivo).</summary>
internal sealed class BetweenOperator<TProp>(TProp low, TProp high, IComparer<TProp> comparer) : IValueOperator<TProp>
{
    public bool Test(TProp candidate) => comparer.Compare(candidate, low) >= 0 && comparer.Compare(candidate, high) <= 0;

    public string Describe() => $"BETWEEN {SqlLiteral.Format(low)} AND {SqlLiteral.Format(high)}";
}
