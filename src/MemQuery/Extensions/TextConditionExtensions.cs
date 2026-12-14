using System;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Contracts;
using System.Text.RegularExpressions;
using MemQuery.Internal.Operators;

namespace MemQuery;

/// <summary>Operadores de texto adicionais (REGEXP, vazio, nulo ou vazio, em branco, tamanho).</summary>
/// <example>
/// <code>
/// var comCodigo = q.Where(f =&gt; f.Codigo).Matches("^[A-Z]{2}[0-9]{3}$");   // WHERE Codigo ~ '^[A-Z]{2}[0-9]{3}$' (PostgreSQL)
/// var semEmail = q.Where(f =&gt; f.Email).IsNullOrEmpty();                    // WHERE (Email IS NULL OR Email = '')
/// </code>
/// </example>
public static class TextConditionExtensions
{
    /// <summary><c>coluna REGEXP padrão</c>. O tempo de cada avaliação é limitado por <see cref="MemQueryOptions.RegexTimeout"/> (anti-ReDoS).</summary>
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
    /// <remarks>Nulo é <c>UNKNOWN</c>, como em toda comparação: para tratar nulo como vazio, use <see cref="IsNullOrEmpty{T}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semEmail = q.Where(f =&gt; f.Email).IsEmpty();   // WHERE Email = '' (NULL não entra; para ele, use IsNullOrEmpty)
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

    /// <summary><c>coluna &lt;&gt; ''</c> (texto com ao menos um caractere; nulo não passa).</summary>
    /// <remarks>Nulo é <c>UNKNOWN</c>, como em toda comparação: para tratar nulo como vazio, use <see cref="IsNotNullOrEmpty{T}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comEmail = q.Where(f =&gt; f.Email).IsNotEmpty().ToList();   // WHERE Email &lt;&gt; '': só Ana (NULL não entra)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotEmpty<T>(this ICondition<T, string?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<string?>(static v => v!.Length != 0, "<> ''"));
    }

    /// <summary>
    /// <c>(coluna IS NULL OR coluna = '')</c>, como <see cref="string.IsNullOrEmpty(string)"/>: nunca é <c>UNKNOWN</c>.
    /// Caminho ausente (<c>f.Departamento!.Nome</c> sem departamento) conta como nulo.
    /// </summary>
    /// <remarks>Com <c>Not()</c>, vira <see cref="IsNotNullOrEmpty{T}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semNome = q.Where(f =&gt; f.Nome).IsNullOrEmpty().ToList();   // WHERE (Nome IS NULL OR Nome = ''): o funcionário 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrEmpty<T>(this ICondition<T, string?> condition)
        => NullOrConditions.IsNullOr(condition, static v => v!.Length == 0, "{0} = ''", "{0} <> ''", negate: false);

    /// <summary><c>(coluna IS NOT NULL AND coluna &lt;&gt; '')</c>, o contrário de <see cref="IsNullOrEmpty{T}"/>: nunca é <c>UNKNOWN</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comNome = q.Where(f =&gt; f.Nome).IsNotNullOrEmpty().Count();   // WHERE (Nome IS NOT NULL AND Nome &lt;&gt; ''): 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrEmpty<T>(this ICondition<T, string?> condition)
        => NullOrConditions.IsNullOr(condition, static v => v!.Length == 0, "{0} = ''", "{0} <> ''", negate: true);

    /// <summary>
    /// <c>TRIM(coluna) = ''</c>: texto vazio ou só com espaços em branco (os de <see cref="char.IsWhiteSpace(char)"/>:
    /// espaço, tabulação, quebra de linha...). Nulo não passa.
    /// </summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var emBranco = q.Where(f =&gt; f.Codigo).IsWhiteSpace().Count();   // WHERE TRIM(Codigo) = '': 0 (NULL não entra)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsWhiteSpace<T>(this ICondition<T, string?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<string?>(static v => string.IsNullOrWhiteSpace(v), "TRIM = ''"));
    }

    /// <summary><c>TRIM(coluna) &lt;&gt; ''</c>: texto com ao menos um caractere que não é espaço em branco. Nulo não passa.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var preenchidos = q.Where(f =&gt; f.Cargo).IsNotWhiteSpace().Count();   // WHERE TRIM(Cargo) &lt;&gt; '': 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotWhiteSpace<T>(this ICondition<T, string?> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition.Satisfies(new DelegateOperator<string?>(static v => !string.IsNullOrWhiteSpace(v), "TRIM <> ''"));
    }

    /// <summary>
    /// <c>(coluna IS NULL OR TRIM(coluna) = '')</c>, como <see cref="string.IsNullOrWhiteSpace(string)"/>: nunca é
    /// <c>UNKNOWN</c>. Caminho ausente conta como nulo.
    /// </summary>
    /// <remarks>Com <c>Not()</c>, vira <see cref="IsNotNullOrWhiteSpace{T}"/>.</remarks>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semEmail = q.Where(f =&gt; f.Email).IsNullOrWhiteSpace().Count();   // WHERE (Email IS NULL OR TRIM(Email) = ''): 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrWhiteSpace<T>(this ICondition<T, string?> condition)
        => NullOrConditions.IsNullOr(condition, static v => string.IsNullOrWhiteSpace(v), "TRIM({0}) = ''", "TRIM({0}) <> ''", negate: false);

    /// <summary><c>(coluna IS NOT NULL AND TRIM(coluna) &lt;&gt; '')</c>, o contrário de <see cref="IsNullOrWhiteSpace{T}"/>: nunca é <c>UNKNOWN</c>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comCodigo = q.Where(f =&gt; f.Codigo).IsNotNullOrWhiteSpace().ToList();   // WHERE (Codigo IS NOT NULL AND TRIM(Codigo) &lt;&gt; ''): Ana e Bruno
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrWhiteSpace<T>(this ICondition<T, string?> condition)
        => NullOrConditions.IsNullOr(condition, static v => string.IsNullOrWhiteSpace(v), "TRIM({0}) = ''", "TRIM({0}) <> ''", negate: true);

    /// <summary><c>CHAR_LENGTH(coluna) = tamanho</c>, em caracteres UTF-16 (<see cref="string.Length"/>).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <param name="length">Tamanho exato.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="length"/> é negativo.</exception>
    /// <example>
    /// <code>
    /// var codigos = q.Where(f =&gt; f.Codigo).HasLength(5).Count();   // WHERE CHAR_LENGTH(Codigo) = 5: 2
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> HasLength<T>(this ICondition<T, string?> condition, int length)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return condition.Satisfies(new DelegateOperator<string?>(v => v!.Length == length, $"LENGTH = {length}"));
    }

    /// <summary><c>(coluna IS NOT NULL AND coluna &lt;&gt; '')</c>: texto não nulo com ao menos um caractere. Outro nome de <see cref="IsNotNullOrEmpty{T}"/> (como o <c>hasLength</c> do Spring).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comNome = q.Where(f =&gt; f.Nome).HasLength().Count();   // WHERE (Nome IS NOT NULL AND Nome &lt;&gt; ''): 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> HasLength<T>(this ICondition<T, string?> condition) => condition.IsNotNullOrEmpty();

    /// <summary><c>TRIM(coluna) = ''</c>: texto vazio ou só com espaços em branco; nulo não passa. Outro nome de <see cref="IsWhiteSpace{T}"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var emBranco = q.Where(f =&gt; f.Codigo).IsBlank().Count();   // WHERE TRIM(Codigo) = '': 0 (NULL não entra; use IsNullOrBlank)
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsBlank<T>(this ICondition<T, string?> condition) => condition.IsWhiteSpace();

    /// <summary><c>TRIM(coluna) &lt;&gt; ''</c>: texto com algum caractere que não é espaço em branco; nulo não passa (<c>UNKNOWN</c>, também com <c>Not()</c>). Outro nome de <see cref="IsNotWhiteSpace{T}"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var preenchidos = q.Where(f =&gt; f.Cargo).IsNotBlank().Count();   // WHERE TRIM(Cargo) &lt;&gt; '': 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotBlank<T>(this ICondition<T, string?> condition) => condition.IsNotWhiteSpace();

    /// <summary><c>(coluna IS NOT NULL AND TRIM(coluna) &lt;&gt; '')</c>: texto não nulo com algum caractere visível. Outro nome de <see cref="IsNotNullOrWhiteSpace{T}"/> (como o <c>hasText</c> do Spring).</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comCargo = q.Where(f =&gt; f.Cargo).HasText().Count();   // WHERE (Cargo IS NOT NULL AND TRIM(Cargo) &lt;&gt; ''): 4
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> HasText<T>(this ICondition<T, string?> condition) => condition.IsNotNullOrWhiteSpace();

    /// <summary><c>(coluna IS NULL OR TRIM(coluna) = '')</c>: nulo, vazio ou só espaços; nunca é <c>UNKNOWN</c>. Outro nome de <see cref="IsNullOrWhiteSpace{T}"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var semCargo = q.Where(f =&gt; f.Cargo).IsNullOrBlank().ToList();   // WHERE (Cargo IS NULL OR TRIM(Cargo) = ''): Carla
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNullOrBlank<T>(this ICondition<T, string?> condition) => condition.IsNullOrWhiteSpace();

    /// <summary><c>(coluna IS NOT NULL AND TRIM(coluna) &lt;&gt; '')</c>, o contrário de <see cref="IsNullOrBlank{T}"/>: nunca é <c>UNKNOWN</c>. Outro nome de <see cref="IsNotNullOrWhiteSpace{T}"/>.</summary>
    /// <typeparam name="T">Tipo das linhas.</typeparam>
    /// <param name="condition">Condição sobre uma coluna de texto.</param>
    /// <returns>A consulta com a condição.</returns>
    /// <exception cref="ArgumentNullException">Quando <paramref name="condition"/> é nulo.</exception>
    /// <example>
    /// <code>
    /// var comEmail = q.Where(f =&gt; f.Email).IsNotNullOrBlank().ToList();   // WHERE (Email IS NOT NULL AND TRIM(Email) &lt;&gt; ''): Ana
    /// </code>
    /// </example>
    [Pure]
    public static Query<T> IsNotNullOrBlank<T>(this ICondition<T, string?> condition) => condition.IsNotNullOrWhiteSpace();
}
