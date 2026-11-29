using System;

namespace MemQuery;

/// <summary>
/// Base dos erros de dados dos pacotes de entrada do MemQuery (<c>MemQuery.Json</c>, <c>MemQuery.Csv</c>):
/// permite capturar qualquer falha de leitura ou desserialização num único <c>catch</c>.
/// </summary>
/// <remarks>
/// <para>
/// As três exceções do núcleo (<see cref="CardinalityViolationException"/>, <see cref="RecursionLimitExceededException"/>
/// e <see cref="InvalidPatternException"/>) continuam derivando de <see cref="InvalidOperationException"/> e de
/// <see cref="FormatException"/>, para não quebrar quem já as captura (ADR 0013).
/// </para>
/// <para>
/// A mensagem descreve onde o erro aconteceu e o que fazer; ela nunca inclui o valor lido, que pode conter dados pessoais.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// try
/// {
///     throw new CsvFormatException("Aspas sem fechamento na linha 3.");
/// }
/// catch (FluentQueryException e)
/// {
///     var codigo = e.SqlState;   // "22P04" para CSV mal formado, "22032" para JSON inválido
/// }
/// </code>
/// </example>
public abstract class FluentQueryException : Exception
{
    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    protected FluentQueryException()
        : base("Erro de dados no MemQuery.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro, sem o valor lido.</param>
    /// <example>
    /// <code>
    /// public sealed class ErroDeLeitura : FluentQueryException
    /// {
    ///     public ErroDeLeitura(string mensagem) : base(mensagem) { }
    ///
    ///     public override string SqlState =&gt; "22000";
    /// }
    /// </code>
    /// </example>
    protected FluentQueryException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro, sem o valor lido.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// public sealed class ErroDeConversao : FluentQueryException
    /// {
    ///     public ErroDeConversao(string mensagem, Exception causa) : base(mensagem, causa) { }
    /// }
    /// </code>
    /// </example>
    protected FluentQueryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Código SQLSTATE do erro, para tratá-lo como num banco de dados; <see langword="null"/> quando não há um
    /// equivalente. As exceções derivadas sobrescrevem com o seu código.
    /// </summary>
    public virtual string? SqlState => null;
}
