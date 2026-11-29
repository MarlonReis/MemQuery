using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary><c>&gt;</c>, <c>&gt;=</c>, <c>&lt;</c>, <c>&lt;=</c>.</summary>
internal sealed class ComparisonOperator<TProp>(ComparisonKind kind, TProp value, IComparer<TProp> comparer) : IValueOperator<TProp>
{
    public bool Test(TProp candidate) => Accept(kind, comparer.Compare(candidate, value));

    public string Describe() => Symbol(kind) + " " + SqlLiteral.Format(value);

    internal static bool Accept(ComparisonKind kind, int comparison) => kind switch
    {
        ComparisonKind.GreaterThan => comparison > 0,
        ComparisonKind.GreaterThanOrEqual => comparison >= 0,
        ComparisonKind.LessThan => comparison < 0,
        _ => comparison <= 0,
    };

    internal static string Symbol(ComparisonKind kind) => kind switch
    {
        ComparisonKind.GreaterThan => ">",
        ComparisonKind.GreaterThanOrEqual => ">=",
        ComparisonKind.LessThan => "<",
        _ => "<=",
    };
}
