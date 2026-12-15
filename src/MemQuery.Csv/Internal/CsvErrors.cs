using System;
using System.Globalization;

namespace MemQuery.Csv.Internal;

/// <summary>Onde está o leitor: linha física, registro e coluna.</summary>
internal readonly record struct CsvPosition(long Line, long Record, int Column, string? ColumnName);

/// <summary>Mensagens de erro: dizem onde e o que fazer; o valor do campo só entra com <see cref="CsvOptions.IncludeFieldInErrors"/>.</summary>
internal static class CsvErrors
{
    public static CsvFormatException Row(string problem, CsvPosition at, string? field, CsvOptions options, Exception? cause = null)
        => Create(problem, at, field, options, cause, isRowError: true);

    public static CsvFormatException Fatal(string problem, CsvPosition at, CsvOptions options, string? field = null)
        => Create(problem, at, field, options, null, isRowError: false);

    public static CsvFormatException TooLong(string what, int limit, string option, CsvPosition at, CsvOptions options)
        => Fatal(string.Create(CultureInfo.InvariantCulture, $"{what} passou do limite de {limit} caracteres. Aumente CsvOptions.{option} se o arquivo for confiável."), at, options);

    private static CsvFormatException Create(string problem, CsvPosition at, string? field, CsvOptions options, Exception? cause, bool isRowError)
    {
        // Coluna sem nome no cabeçalho chega como null (CsvHeader.NameAt), nunca como texto vazio.
        var column = at.ColumnName is { } name ? $"coluna '{name}'" : string.Create(CultureInfo.InvariantCulture, $"coluna {at.Column + 1}");
        var where = string.Create(CultureInfo.InvariantCulture, $"linha {at.Line}, registro {at.Record}, {column}");
        var value = options.IncludeFieldInErrors && field is not null ? $" Valor: '{field}'." : "";
        return new CsvFormatException($"{problem} ({where}).{value}", at.Line, at.Record, at.Column, at.ColumnName,
            options.IncludeFieldInErrors ? field : null, cause)
        {
            IsRowError = isRowError,
        };
    }
}
