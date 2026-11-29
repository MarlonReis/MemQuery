using System;

namespace MemQuery.Csv;

/// <summary>
/// O CSV está mal formado, passou de um limite ou um campo não pôde ser convertido (SQLSTATE <c>22P04</c>,
/// <i>bad copy file format</i>, o código do PostgreSQL para <c>COPY</c> com arquivo inválido).
/// </summary>
/// <remarks>
/// A mensagem diz a linha física, o número do registro e a coluna; o valor do campo só aparece em <see cref="Field"/>
/// quando a leitura pediu isso explicitamente, porque pode conter dados pessoais.
/// </remarks>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// try
/// {
///     throw new CsvFormatException("Aspas sem fechamento.");
/// }
/// catch (CsvFormatException e)
/// {
///     var onde = $"linha {e.LineNumber}, coluna {e.ColumnName ?? "?"}";
/// }
/// </code>
/// </example>
public sealed class CsvFormatException : FluentQueryException
{
    /// <summary>Código SQLSTATE do erro: <c>22P04</c>.</summary>
    public const string Code = "22P04";

    /// <summary>Cria a exceção com a mensagem padrão.</summary>
    public CsvFormatException()
        : this("CSV mal formado.")
    {
    }

    /// <summary>Cria a exceção com uma mensagem.</summary>
    /// <param name="message">Descrição do erro, sem o valor do campo.</param>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var erro = new CsvFormatException("Aspas sem fechamento.");
    /// </code>
    /// </example>
    public CsvFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Cria a exceção com uma mensagem e a causa.</summary>
    /// <param name="message">Descrição do erro, sem o valor do campo.</param>
    /// <param name="innerException">Exceção que causou esta.</param>
    /// <example>
    /// <code>
    /// using MemQuery.Csv;
    ///
    /// var erro = new CsvFormatException("Valor inválido para decimal.", new FormatException("valor inválido"));
    /// </code>
    /// </example>
    public CsvFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Código SQLSTATE do erro: <see cref="Code"/>.</summary>
    public override string SqlState => Code;

    internal CsvFormatException(string message, long? lineNumber, long? recordNumber, int? columnIndex, string? columnName, string? field, Exception? innerException)
        : base(message, innerException!)
    {
        LineNumber = lineNumber;
        RecordNumber = recordNumber;
        ColumnIndex = columnIndex;
        ColumnName = columnName;
        Field = field;
    }

    /// <summary>Linha física do erro no texto, contada a partir de 1, quando conhecida.</summary>
    public long? LineNumber { get; }

    /// <summary>Número do registro (sem contar o cabeçalho), contado a partir de 1, quando conhecido.</summary>
    public long? RecordNumber { get; }

    /// <summary>Índice da coluna, contado a partir de 0, quando conhecido.</summary>
    public int? ColumnIndex { get; }

    /// <summary>Nome da coluna no cabeçalho, quando há cabeçalho.</summary>
    public string? ColumnName { get; }

    /// <summary>Valor do campo; só é preenchido quando a leitura pediu para incluir o campo nos erros.</summary>
    public string? Field { get; }

    /// <summary>O erro é de uma linha só e pode ser pulado com <see cref="CsvInvalidRowHandling.Skip"/>.</summary>
    internal bool IsRowError { get; init; }
}
