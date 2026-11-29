using System;

namespace MemQuery.Json;

/// <summary>
/// O JSON não pôde ser lido ou convertido para o tipo pedido (SQLSTATE <c>22032</c>, <i>invalid JSON text</i>).
/// </summary>
/// <remarks>
/// A mensagem diz onde o erro aconteceu (caminho JSON, linha e posição em bytes) e qual tipo era esperado; ela nunca
/// inclui o valor lido. Os mesmos dados ficam em <see cref="Path"/>, <see cref="LineNumber"/>,
/// <see cref="BytePositionInLine"/> e <see cref="TargetType"/>. A causa original, quando há, fica em
/// <see cref="Exception.InnerException"/>.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Json;
///
/// try
/// {
///     throw new JsonDeserializationException("Esperado um array em '$.itens'.");
/// }
/// catch (JsonDeserializationException e) when (e.SqlState == JsonDeserializationException.Code)
/// {
///     var onde = $"{e.Path} (linha {e.LineNumber})";
/// }
/// </code>
/// </example>
public sealed class JsonDeserializationException : FluentQueryException
{
    /// <summary>Código SQLSTATE do erro: <c>22032</c> (<i>invalid JSON text</i>, SQL:2016).</summary>
    public const string Code = "22032";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public JsonDeserializationException()
        : this("JSON inválido.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro, sem o valor lido.</param>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var erro = new JsonDeserializationException("Esperado um array em '$.itens'.");
    /// </code>
    /// </example>
    public JsonDeserializationException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro, sem o valor lido.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// using MemQuery.Json;
    ///
    /// var erro = new JsonDeserializationException("JSON truncado.", new FormatException("fim inesperado"));
    /// </code>
    /// </example>
    public JsonDeserializationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Código SQLSTATE do erro: <see cref="Code"/>.</summary>
    public override string SqlState => Code;

    internal JsonDeserializationException(string message, string? path, long? lineNumber, long? bytePositionInLine, Type? targetType, Exception? innerException)
        : base(message, innerException!)
    {
        Path = path;
        LineNumber = lineNumber;
        BytePositionInLine = bytePositionInLine;
        TargetType = targetType;
    }

    /// <summary>Caminho JSON do ponto do erro, como <c>$.itens[3].valor</c>, quando conhecido.</summary>
    public string? Path { get; }

    /// <summary>Linha do erro, contada a partir de 1, quando conhecida.</summary>
    public long? LineNumber { get; }

    /// <summary>Posição do erro na linha, em bytes e contada a partir de 0, quando conhecida.</summary>
    public long? BytePositionInLine { get; }

    /// <summary>Tipo que se tentava desserializar, quando conhecido.</summary>
    public Type? TargetType { get; }
}
