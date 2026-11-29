using System;

namespace MemQuery;

/// <summary>
/// O comando afetaria a mesma linha mais de uma vez, ou uma subconsulta escalar devolveu mais de uma linha
/// (SQLSTATE <c>21000</c>, <i>cardinality violation</i>).
/// </summary>
/// <remarks>
/// Deriva de <see cref="InvalidOperationException"/>: código que já captura essa exceção continua funcionando.
/// Lançada por <see cref="Query{T}.AsScalar"/>, por <c>Upsert</c>/<c>UpsertInPlace</c> com chaves repetidas na
/// entrada e por <c>Merge(...).Execute()</c> quando uma linha de destino casa com mais de uma linha de origem.
/// </remarks>
/// <example>
/// <code>
/// try
/// {
///     var unico = q.Where(f =&gt; f.Idade).GreaterThan(20).AsScalar();   // SELECT (SELECT * ... ) com várias linhas
/// }
/// catch (CardinalityViolationException e) when (e.SqlState == "21000")
/// {
///     // a subconsulta devolveu mais de uma linha
/// }
/// </code>
/// </example>
public sealed class CardinalityViolationException : InvalidOperationException
{
    /// <summary>Código SQLSTATE do erro: <c>21000</c>.</summary>
    public const string Code = "21000";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public CardinalityViolationException()
        : base("Violação de cardinalidade: o comando afetaria a mesma linha mais de uma vez.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <example>
    /// <code>
    /// var erro = new CardinalityViolationException("MERGE: a chave 'A1' casa com duas linhas de origem.");
    /// </code>
    /// </example>
    public CardinalityViolationException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// var erro = new CardinalityViolationException("UPSERT: chave repetida.", new ArgumentException("chave"));
    /// </code>
    /// </example>
    public CardinalityViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Código SQLSTATE do erro (<see cref="Code"/>), para tratar o erro como num banco de dados.</summary>
    public string SqlState { get; } = Code;
}
