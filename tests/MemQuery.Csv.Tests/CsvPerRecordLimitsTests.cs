using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace MemQuery.Csv.Tests;

/// <summary>
/// Limites por registro (ADR 0032): <see cref="CsvOptions.MaxRecordLength"/> e <see cref="CsvOptions.MaxFieldLength"/>
/// valem para cada registro, e <see cref="CsvOptions.MaxRecords"/> só limita o documento quando é definido.
/// </summary>
public class CsvPerRecordLimitsTests
{
    private static string Registros(int quantos) => "a\n" + string.Concat(Enumerable.Range(0, quantos).Select(i => $"{i}\n"));

    [Fact]
    public void MaxRecords_IsUnlimitedByDefault_AndAcceptsNull()
    {
        Assert.Null(new CsvOptions().MaxRecords);
        var semLimite = new CsvOptions { MaxRecords = null };

        Assert.Equal(5_000, CsvQuery.FromCsv(Registros(5_000), semLimite).AsRows().Count());
        Assert.Equal(5_000, CsvQuery.FromCsv(Registros(5_000)).AsRows().Count());
    }

    [Fact]
    public void MaxRecords_WhenSet_IsInclusive_InEveryInput()
    {
        var tres = new CsvOptions { MaxRecords = 3 };

        Assert.Equal(3, CsvQuery.FromCsv(Registros(3), tres).AsRows().Count());
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Registros(3)));
        Assert.Equal(3, CsvQuery.FromCsv(stream, tres).AsRows().Count());
        using var leitor = new TrickleReader(Registros(4), 2);
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv(leitor, tres).AsRows().ToList());
        Assert.Contains("limite de 3 registros", erro.Message, StringComparison.Ordinal);
        Assert.Equal(4, erro.RecordNumber);
    }

    [Fact]
    public void MaxRecords_RejectsNonPositive_AndKeepsTheValue()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxRecords = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxRecords = -1 });
        Assert.Equal(1, new CsvOptions { MaxRecords = 1 }.MaxRecords);
    }

    [Fact]
    public void ManyRecords_ReadWithATinyRecordLength()
    {
        // O limite é por registro: 20.000 registros de até 5 caracteres passam com MaxRecordLength = 5.
        var opcoes = new CsvOptions { MaxRecordLength = 5 };

        using var leitor = new TrickleReader(Registros(20_000), 4096);
        Assert.Equal(20_000, CsvQuery.FromCsv(leitor, opcoes).AsRows().Count());
    }
}
