using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary>Comparações com lógica de três valores: qualquer lado nulo dá <c>UNKNOWN</c>.</summary>
internal static class SqlComparer
{
    public static SqlBool Compare<TProp>(Maybe<TProp> left, SqlComparison comparison, TProp right)
    {
        if (!left.HasValue || right is null)
        {
            return SqlBool.Unknown;
        }

        return comparison switch
        {
            SqlComparison.Equal => Comparers<TProp>.Equality.Equals(left.Value, right),
            SqlComparison.NotEqual => !Comparers<TProp>.Equality.Equals(left.Value, right),
            _ => ComparisonOperator<TProp>.Accept(ToKind(comparison), Comparers<TProp>.Default.Compare(left.Value, right)),
        };
    }

    public static string Symbol(SqlComparison comparison) => comparison switch
    {
        SqlComparison.Equal => "=",
        SqlComparison.NotEqual => "<>",
        _ => ComparisonOperator<object>.Symbol(ToKind(comparison)),
    };

    /// <summary><c>IS [NOT] DISTINCT FROM</c>: igualdade em que <c>NULL</c> é igual a <c>NULL</c>; nunca é <c>UNKNOWN</c>.</summary>
    public static bool IsNotDistinct<TProp>(Maybe<TProp> left, Maybe<TProp> right)
        => left.HasValue && right.HasValue
            ? Comparers<TProp>.Equality.Equals(left.Value, right.Value)
            : left.HasValue == right.HasValue;

    private static ComparisonKind ToKind(SqlComparison comparison) => comparison switch
    {
        SqlComparison.GreaterThan => ComparisonKind.GreaterThan,
        SqlComparison.GreaterThanOrEqual => ComparisonKind.GreaterThanOrEqual,
        SqlComparison.LessThan => ComparisonKind.LessThan,
        SqlComparison.LessThanOrEqual => ComparisonKind.LessThanOrEqual,
        _ => throw new ArgumentOutOfRangeException(nameof(comparison), comparison, "Operador de comparação desconhecido."),
    };
}
