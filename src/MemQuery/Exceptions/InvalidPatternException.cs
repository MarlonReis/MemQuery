using System;

namespace MemQuery;

/// <summary>
/// Padrão de <c>LIKE</c>, <c>ILIKE</c> ou <c>SIMILAR TO</c> inválido: escape no fim do padrão (SQLSTATE
/// <c>22025</c>, <i>invalid escape sequence</i>) ou expressão mal formada (SQLSTATE <c>2201B</c>,
/// <i>invalid regular expression</i>).
/// </summary>
/// <remarks>Deriva de <see cref="FormatException"/>: código que já captura essa exceção continua funcionando.</remarks>
/// <example>
/// <code>
/// try
/// {
///     var r = q.Where(f =&gt; f.Nome).Like("100!", escape: '!').ToList();   // escape sem caractere depois
/// }
/// catch (InvalidPatternException e)
/// {
///     var codigo = e.SqlState;   // "22025"
/// }
/// </code>
/// </example>
public sealed class InvalidPatternException : FormatException
{
    /// <summary>SQLSTATE de escape inválido: <c>22025</c>.</summary>
    public const string InvalidEscapeSequence = "22025";

    /// <summary>SQLSTATE de expressão regular inválida: <c>2201B</c>.</summary>
    public const string InvalidRegularExpression = "2201B";

    /// <summary>Cria a exceção com a mensagem padrão e SQLSTATE <see cref="InvalidRegularExpression"/>.</summary>
    public InvalidPatternException()
        : this("Padrão inválido.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem e SQLSTATE <see cref="InvalidRegularExpression"/>.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <example>
    /// <code>
    /// var erro = new InvalidPatternException("Padrão SIMILAR TO inválido: '[' sem ']'.");
    /// </code>
    /// </example>
    public InvalidPatternException(string message)
        : this(message, InvalidRegularExpression)
    {
    }

    /// <summary>Cria a exceção com uma mensagem, a causa e SQLSTATE <see cref="InvalidRegularExpression"/>.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// var erro = new InvalidPatternException("Padrão inválido.", new ArgumentException("regex"));
    /// </code>
    /// </example>
    public InvalidPatternException(string message, Exception innerException)
        : base(message, innerException)
        => SqlState = InvalidRegularExpression;

    /// <summary>Cria a exceção com uma mensagem e um SQLSTATE.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="sqlState"><see cref="InvalidEscapeSequence"/> ou <see cref="InvalidRegularExpression"/>.</param>
    /// <example>
    /// <code>
    /// var erro = new InvalidPatternException("Escape no fim do padrão.", InvalidPatternException.InvalidEscapeSequence);
    /// </code>
    /// </example>
    public InvalidPatternException(string message, string sqlState)
        : base(message)
        => SqlState = sqlState;

    /// <summary>Código SQLSTATE do erro.</summary>
    public string SqlState { get; }
}
