using System;

namespace MemQuery.Internal.Predicates;

/// <summary>
/// Condição capaz de montar <c>(coluna IS NULL OR teste)</c> com a semântica do SQL: como <c>IS NULL</c>, nunca é
/// <c>UNKNOWN</c>. É a base de <c>IsNullOrEmpty</c>, <c>IsNullOrWhiteSpace</c> e afins.
/// </summary>
/// <typeparam name="T">Tipo das linhas.</typeparam>
/// <typeparam name="TProp">Tipo da coluna (covariante, como em <see cref="ICondition{T, TProp}"/>).</typeparam>
internal interface INullOrTest<T, out TProp>
{
    /// <summary>Monta <c>(coluna IS NULL OR teste)</c>; com <paramref name="negate"/>, <c>(coluna IS NOT NULL AND NOT teste)</c>.</summary>
    /// <param name="test">Teste sobre o valor não nulo.</param>
    /// <param name="sql">O teste em SQL, com <c>{0}</c> no lugar da coluna (por exemplo, <c>{0} = ''</c>).</param>
    /// <param name="negatedSql">A negação do teste em SQL (por exemplo, <c>{0} &lt;&gt; ''</c>).</param>
    /// <param name="negate">Nega o resultado (soma-se a um <c>Not()</c> anterior).</param>
    Query<T> IsNullOr(Func<TProp, bool> test, string sql, string negatedSql, bool negate);
}
