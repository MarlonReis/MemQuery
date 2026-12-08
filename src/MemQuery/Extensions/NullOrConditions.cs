using System;
using System.Globalization;
using MemQuery.Internal.Operators;
using MemQuery.Internal.Predicates;

namespace MemQuery;

/// <summary>
/// Monta <c>(coluna IS NULL OR teste)</c> para os operadores <c>IsNullOr...</c> de texto, coleção e <see cref="Guid"/>.
/// </summary>
internal static class NullOrConditions
{
    /// <summary>
    /// Usa o teste de nulo da própria condição (nunca <c>UNKNOWN</c>, como no SQL). Implementações externas de
    /// <see cref="ICondition{T, TProp}"/> caem no <c>Satisfies</c>, em que nulo é <c>UNKNOWN</c> (como em <c>IsTrue</c>).
    /// </summary>
    public static Query<T> IsNullOr<T, TProp>(ICondition<T, TProp> condition, Func<TProp, bool> test, string sql, string negatedSql, bool negate)
    {
        ArgumentNullException.ThrowIfNull(condition);
        if (condition is INullOrTest<T, TProp> nullOr)
        {
            return nullOr.IsNullOr(test, sql, negatedSql, negate);
        }

        // Sem acesso ao nulo: só o teste do valor, com o SQL sem o nome da coluna (o Satisfies já o põe na frente).
        var text = string.Format(CultureInfo.InvariantCulture, negate ? negatedSql : sql, string.Empty).TrimStart();
        return condition.Satisfies(new DelegateOperator<TProp>(v => test(v) != negate, text));
    }
}
