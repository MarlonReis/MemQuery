using System;
using MemQuery.Csv;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvFormatExceptionTests
{
    [Fact]
    public void DerivesFromFluentQueryException_WithSqlState22P04()
    {
        FluentQueryException e = new CsvFormatException();

        Assert.Equal("22P04", e.SqlState);
        Assert.Equal(CsvFormatException.Code, e.SqlState);
        Assert.False(string.IsNullOrWhiteSpace(e.Message));
    }

    [Fact]
    public void StandardConstructors_SetMessageAndInnerException_WithoutLocation()
    {
        var causa = new FormatException("causa");

        var simples = new CsvFormatException("m");
        var comCausa = new CsvFormatException("m", causa);

        Assert.Equal("m", simples.Message);
        Assert.Same(causa, comCausa.InnerException);
        Assert.Null(simples.LineNumber);
        Assert.Null(simples.RecordNumber);
        Assert.Null(simples.ColumnIndex);
        Assert.Null(simples.ColumnName);
        Assert.Null(simples.Field);
    }

    [Fact]
    public void LocationConstructor_KeepsLineRecordColumnAndField()
    {
        var e = new CsvFormatException("m", 7, 6, 2, "valor", "abc", null);

        Assert.Equal(7, e.LineNumber);
        Assert.Equal(6, e.RecordNumber);
        Assert.Equal(2, e.ColumnIndex);
        Assert.Equal("valor", e.ColumnName);
        Assert.Equal("abc", e.Field);
        Assert.Null(e.InnerException);
        Assert.Equal("22P04", e.SqlState);
    }
}
