using System;
using System.Diagnostics.Contracts;
using MemQuery.Internal;
using MemQuery.Internal.Operators;
using MemQuery.Internal.Text;

namespace MemQuery;

/// <summary>Operadores de texto para <see cref="ICondition{T, TProp}"/> (LIKE, ILIKE, prefixo, sufixo, contém).</summary>
/// <example>
/// <code>
/// var comA = q.Where(f =&gt; f.Nome).Like("A%");                     // WHERE Nome LIKE 'A%'
/// var semCaixa = q.Where(f =&gt; f.Nome).ILike("%a");                // WHERE Nome ILIKE '%a'
/// </code>
/// </example>
public static class StringConditionExtensions
{
    /// <summary><c>coluna LIKE padrão [ESCAPE c]</c>: <c>%</c> casa qualquer sequência, <c>_</c> casa um caractere. Diferencia maiúsculas.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="pattern">Padrão LIKE.</param>
    /// <param name="escape">Caractere de escape opcional (por exemplo, <c>'\\'</c> para buscar <c>%</c> literal).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="pattern"/> é nulo.</exception>
    /// <exception cref="InvalidPatternException">Quando o padrão termina com o caractere de escape.</exception>
    /// <example>
    /// <code>
    /// var comA = q.Where(f =&gt; f.Nome).Like("A%");                          // WHERE Nome LIKE 'A%': Ana
    /// var porcento = q.Where(f =&gt; f.Codigo).Like("AB!%%", escape: '!');    // WHERE Codigo LIKE 'AB!%%' ESCAPE '!'
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> Like<T>(this ICondition<T, string?> condition, string pattern, char? escape = null)
        => LikeCore(condition, pattern, escape, ignoreCase: false);

    /// <summary><c>coluna ILIKE padrão</c>: como <see cref="Like{T}"/>, sem diferenciar maiúsculas (PostgreSQL).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="pattern">Padrão LIKE.</param>
    /// <param name="escape">Caractere de escape opcional.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="pattern"/> é nulo.</exception>
    /// <exception cref="InvalidPatternException">Quando o padrão termina com o caractere de escape.</exception>
    /// <example>
    /// <code>
    /// var terminaEmA = q.Where(f =&gt; f.Nome).ILike("%A");   // WHERE Nome ILIKE '%A': Ana, Carla
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> ILike<T>(this ICondition<T, string?> condition, string pattern, char? escape = null)
        => LikeCore(condition, pattern, escape, ignoreCase: true);

    /// <summary>
    /// <c>coluna SIMILAR TO padrão [ESCAPE c]</c> (SQL:1999): <c>%</c> e <c>_</c> como no LIKE, mais <c>|</c>, <c>*</c>,
    /// <c>+</c>, <c>?</c>, <c>{m,n}</c>, <c>( )</c> e <c>[ ]</c> como em expressões regulares. O padrão casa o texto inteiro
    /// e diferencia maiúsculas.
    /// </summary>
    /// <remarks>Executa em tempo linear (<see cref="System.Text.RegularExpressions.RegexOptions.NonBacktracking"/>), imune a ReDoS.</remarks>
    /// <example>
    /// <code>
    /// q.Where(p =&gt; p.Codigo).SimilarTo("(AB|CD)[0-9]{3}");   // AB123, CD999...
    /// </code>
    /// </example>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="pattern">Padrão SIMILAR TO.</param>
    /// <param name="escape">Caractere de escape opcional.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="pattern"/> é nulo.</exception>
    /// <exception cref="InvalidPatternException">Quando o padrão é inválido.</exception>
    [Pure]
    public static Query<T> SimilarTo<T>(this ICondition<T, string?> condition, string pattern, char? escape = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var regex = SimilarToPattern.Compile(pattern, escape, condition.Options.RegexTimeout);
        var text = "SIMILAR TO " + SqlLiteral.Format(pattern) + (escape is { } e ? $" ESCAPE '{e}'" : string.Empty);
        return condition.Satisfies(new DelegateOperator<string?>(v => regex.IsMatch(v!), text));
    }

    /// <summary><c>coluna LIKE 'prefixo%'</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="prefix">Prefixo.</param>
    /// <param name="comparison">Comparação de texto (padrão: ordinal).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="prefix"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comecaComB = q.Where(f =&gt; f.Nome).StartsWith("b", StringComparison.OrdinalIgnoreCase);   // WHERE Nome ILIKE 'b%'
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> StartsWith<T>(this ICondition<T, string?> condition, string prefix, StringComparison comparison = StringComparison.Ordinal)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(prefix);
        return condition.Satisfies(new DelegateOperator<string?>(v => v!.StartsWith(prefix, comparison), $"LIKE '{prefix}%'"));
    }

    /// <summary><c>coluna LIKE '%sufixo'</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="suffix">Sufixo.</param>
    /// <param name="comparison">Comparação de texto (padrão: ordinal).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="suffix"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var empresa = q.Where(f =&gt; f.Email).EndsWith("@empresa.com");   // WHERE Email LIKE '%@empresa.com'
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> EndsWith<T>(this ICondition<T, string?> condition, string suffix, StringComparison comparison = StringComparison.Ordinal)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(suffix);
        return condition.Satisfies(new DelegateOperator<string?>(v => v!.EndsWith(suffix, comparison), $"LIKE '%{suffix}'"));
    }

    /// <summary><c>coluna LIKE '%trecho%'</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="value">Trecho procurado.</param>
    /// <param name="comparison">Comparação de texto (padrão: ordinal).</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comAr = q.Where(f =&gt; f.Nome).Contains("ar");   // WHERE Nome LIKE '%ar%': Carla
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> Contains<T>(this ICondition<T, string?> condition, string value, StringComparison comparison = StringComparison.Ordinal)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(value);
        return condition.Satisfies(new DelegateOperator<string?>(v => v!.Contains(value, comparison), $"LIKE '%{value}%'"));
    }

    /// <summary>Igualdade de texto sem diferenciar maiúsculas (ordinal).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="value">Valor comparado.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="value"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var ana = q.Where(f =&gt; f.Nome).EqualToIgnoreCase("ANA");   // WHERE UPPER(Nome) = UPPER('ANA')
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> EqualToIgnoreCase<T>(this ICondition<T, string?> condition, string value)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(value);
        return condition.Satisfies(new DelegateOperator<string?>(v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase), $"ILIKE '{value}'"));
    }

    private static Query<T> LikeCore<T>(ICondition<T, string?> condition, string pattern, char? escape, bool ignoreCase)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var matcher = LikePattern.Parse(pattern, escape, ignoreCase);
        var keyword = ignoreCase ? "ILIKE" : "LIKE";
        var escapeText = escape is { } e ? $" ESCAPE '{e}'" : string.Empty;
        return condition.Satisfies(new DelegateOperator<string?>(v => matcher.IsMatch(v!), $"{keyword} '{pattern}'{escapeText}"));
    }
}
