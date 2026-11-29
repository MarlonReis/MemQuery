using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Text.RegularExpressions;
using MemQuery.Internal.Operators;

namespace MemQuery;

/// <summary>Operadores de texto adicionais (REGEXP, vazio, tamanho).</summary>
/// <example>
/// <code>
/// var comCodigo = q.Where(f =&gt; f.Codigo).Matches("^[A-Z]{2}[0-9]{3}$");   // WHERE Codigo ~ '^[A-Z]{2}[0-9]{3}$' (PostgreSQL)
/// </code>
/// </example>
public static class TextConditionExtensions
{
    /// <summary><c>coluna REGEXP padrão</c>. O tempo de cada avaliação é limitado por <see cref="FluentQueryOptions.RegexTimeout"/> (anti-ReDoS).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="pattern">Expressão regular (.NET).</param>
    /// <param name="options">Opções da expressão regular; <see cref="RegexOptions.CultureInvariant"/> é sempre acrescentada.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> ou <paramref name="pattern"/> é nulo.</exception>
    /// <exception cref="ArgumentException">Quando o padrão é inválido.</exception>
    /// <exception cref="RegexMatchTimeoutException">Na execução, quando uma avaliação passa do tempo limite.</exception>
    /// <example>
    /// <code>
    /// var comCodigo = q.Where(f =&gt; f.Codigo).Matches("^[a-z]{2}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);   // WHERE Codigo ~* '^[a-z]{2}'
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> Matches<T>(
        this ICondition<T, string?> condition,
        [StringSyntax(StringSyntaxAttribute.Regex)] string pattern,
        RegexOptions options = RegexOptions.None)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(pattern);

        var regex = new Regex(pattern, options | RegexOptions.CultureInvariant, condition.Options.RegexTimeout);
        return condition.Satisfies(new DelegateOperator<string?>(v => regex.IsMatch(v!), $"REGEXP '{pattern}'"));
    }

    /// <summary><c>coluna = ''</c> (texto vazio; nulo não é vazio).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semEmail = q.Where(f =&gt; f.Email).IsEmpty();   // WHERE Email = '' (NULL não entra; use IsNull para ele)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsEmpty<T>(this ICondition<T, string?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<string?>(static v => v!.Length == 0, "= ''"));
    }

    /// <summary><c>LENGTH(coluna) BETWEEN min AND max</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="min">Tamanho mínimo.</param>
    /// <param name="max">Tamanho máximo.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var curtos = q.Where(f =&gt; f.Nome).LengthBetween(3, 5);   // WHERE CHAR_LENGTH(Nome) BETWEEN 3 AND 5
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> LengthBetween<T>(this ICondition<T, string?> condition, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<string?>(v => v!.Length >= min && v.Length <= max, $"LENGTH BETWEEN {min} AND {max}"));
    }
}
