using System;

namespace MemQuery;

/// <summary>
/// Uma linha tem chave <c>NULL</c> num mapa, que não aceita chave nula (SQLSTATE <c>23502</c>, <i>not null violation</i>).
/// </summary>
/// <remarks>
/// <c>ToLookup</c> aceita <c>NULL</c> como um grupo, como o <c>GROUP BY</c>; os mapas não. Para descartar essas
/// linhas, filtre antes com <c>.Where(chave).IsNotNull()</c> (ADR 0019, D4).
/// </remarks>
/// <example>
/// <code>
/// try
/// {
///     throw new NullKeyException("A linha 3 tem chave NULL.");
/// }
/// catch (FluentQueryException e) when (e.SqlState == "23502")
/// {
///     // filtre as chaves nulas antes de materializar
/// }
/// </code>
/// </example>
public sealed class NullKeyException : FluentQueryException
{
    /// <summary>Código SQLSTATE do erro: <c>23502</c>.</summary>
    public const string Code = "23502";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public NullKeyException()
        : base("Chave NULL: um mapa não aceita chave nula.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <example>
    /// <code>
    /// var erro = new NullKeyException("A linha 2 tem chave NULL.");
    /// </code>
    /// </example>
    public NullKeyException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// var erro = new NullKeyException("Chave NULL.", new ArgumentNullException("key"));
    /// </code>
    /// </example>
    public NullKeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal NullKeyException(long rowNumber)
        : base($"Chave NULL na linha {rowNumber}: um mapa não aceita chave nula. Filtre antes com .Where(chave).IsNotNull(), ou use ToLookup, que agrupa os NULL.")
    {
        RowNumber = rowNumber;
    }

    /// <summary>Posição (a partir de 1) da linha com chave nula, na ordem da consulta; <see langword="null"/> quando não informada.</summary>
    public long? RowNumber { get; }

    /// <inheritdoc/>
    public override string? SqlState => Code;
}
