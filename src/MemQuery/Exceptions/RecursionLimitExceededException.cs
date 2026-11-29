using System;

namespace MemQuery;

/// <summary>
/// Uma CTE recursiva (<c>WITH RECURSIVE</c>) passou do limite de iterações (SQLSTATE <c>54001</c>,
/// <i>statement too complex</i>). Em geral indica um ciclo nos dados.
/// </summary>
/// <remarks>
/// Deriva de <see cref="InvalidOperationException"/>: código que já captura essa exceção continua funcionando.
/// Para dados com ciclos, use <c>WithRecursiveDistinct</c> (equivalente a <c>UNION</c> em vez de <c>UNION ALL</c>);
/// para hierarquias profundas, aumente <c>maxRecursion</c> (padrão <see cref="Query.DefaultMaxRecursion"/>).
/// </remarks>
/// <example>
/// <code>
/// try
/// {
///     var ciclo = Query.WithRecursive(new[] { 1 }, anterior =&gt; anterior, maxRecursion: 10).ToList();   // 1 → 1 → 1 ...
/// }
/// catch (RecursionLimitExceededException e)
/// {
///     var codigo = e.SqlState;   // "54001"
/// }
/// </code>
/// </example>
public sealed class RecursionLimitExceededException : InvalidOperationException
{
    /// <summary>Código SQLSTATE do erro: <c>54001</c>.</summary>
    public const string Code = "54001";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public RecursionLimitExceededException()
        : base("WITH RECURSIVE passou do limite de iterações.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <example>
    /// <code>
    /// var erro = new RecursionLimitExceededException("WITH RECURSIVE passou de 1000 iterações.");
    /// </code>
    /// </example>
    public RecursionLimitExceededException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// var erro = new RecursionLimitExceededException("Limite atingido.", new InvalidOperationException("ciclo"));
    /// </code>
    /// </example>
    public RecursionLimitExceededException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Código SQLSTATE do erro (<see cref="Code"/>).</summary>
    public string SqlState { get; } = Code;
}
