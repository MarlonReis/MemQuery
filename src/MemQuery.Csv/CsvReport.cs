using System.Collections.Generic;

namespace MemQuery.Csv;

/// <summary>
/// Relatório das linhas puladas com <see cref="CsvInvalidRowHandling.Skip"/>: um <see cref="CsvFormatException"/> por
/// linha, com linha, registro e coluna. Seguro para uso concorrente.
/// </summary>
/// <example>
/// <code>
/// using MemQuery.Csv;
///
/// var relatorio = new CsvReport();
/// var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };
/// _ = CsvQuery.FromCsv("loja,valor\nCentro,10\nNorte\n", opcoes).AsRows().ToList();
/// var puladas = relatorio.SkippedRows;              // 1
/// var linha = relatorio.Errors[0].LineNumber;       // 3
/// </code>
/// </example>
public sealed class CsvReport
{
    private readonly object _gate = new();
    private readonly List<CsvFormatException> _errors = [];

    /// <summary>Número de linhas puladas.</summary>
    public int SkippedRows
    {
        get
        {
            lock (_gate)
            {
                return _errors.Count;
            }
        }
    }

    /// <summary>Os erros, na ordem em que as linhas foram lidas (cópia: não muda depois de lida).</summary>
    public IReadOnlyList<CsvFormatException> Errors
    {
        get
        {
            lock (_gate)
            {
                return [.. _errors];
            }
        }
    }

    internal void Add(CsvFormatException error)
    {
        lock (_gate)
        {
            _errors.Add(error);
        }
    }
}
