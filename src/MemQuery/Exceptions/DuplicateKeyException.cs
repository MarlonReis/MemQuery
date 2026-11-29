using System;

namespace MemQuery;

/// <summary>
/// Duas linhas têm a mesma chave num mapa com <see cref="DuplicateKeyPolicy.Throw"/> (SQLSTATE <c>23505</c>,
/// <i>unique violation</i>), como uma restrição <c>UNIQUE</c> no banco.
/// </summary>
/// <remarks>
/// <see cref="KeyText"/> traz a chave como texto seguro: formatada na cultura invariante, com caracteres de controle
/// escapados e no máximo 64 caracteres. O objeto da chave não é guardado (ADR 0019, D3).
/// </remarks>
/// <example>
/// <code>
/// try
/// {
///     throw new DuplicateKeyException("A chave 'TI' aparece em mais de uma linha.");
/// }
/// catch (FluentQueryException e) when (e.SqlState == "23505")
/// {
///     // chave repetida: use DuplicateKeyPolicy.KeepFirst ou KeepLast se for esperado
/// }
/// </code>
/// </example>
public sealed class DuplicateKeyException : FluentQueryException
{
    /// <summary>Código SQLSTATE do erro: <c>23505</c>.</summary>
    public const string Code = "23505";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public DuplicateKeyException()
        : base("Chave duplicada: duas linhas têm a mesma chave.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <example>
    /// <code>
    /// var erro = new DuplicateKeyException("A chave 'A1' aparece duas vezes.");
    /// </code>
    /// </example>
    public DuplicateKeyException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// var erro = new DuplicateKeyException("Chave duplicada.", new ArgumentException("chave"));
    /// </code>
    /// </example>
    public DuplicateKeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal DuplicateKeyException(string keyText, long rowNumber)
        : base($"Chave duplicada: '{keyText}' já apareceu antes da linha {rowNumber}. Use DuplicateKeyPolicy.KeepFirst ou KeepLast se repetições são esperadas, ou ToLookup/ToMultiMap para agrupar.")
    {
        KeyText = keyText;
        RowNumber = rowNumber;
    }

    /// <summary>A chave repetida como texto seguro (até 64 caracteres, sem caracteres de controle); <see langword="null"/> quando não informada.</summary>
    public string? KeyText { get; }

    /// <summary>Posição (a partir de 1) da linha que repetiu a chave, na ordem da consulta; <see langword="null"/> quando não informada.</summary>
    public long? RowNumber { get; }

    /// <inheritdoc/>
    public override string? SqlState => Code;
}
