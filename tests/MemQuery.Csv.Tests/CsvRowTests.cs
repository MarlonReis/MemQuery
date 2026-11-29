using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvRowTests
{
    private const string Tipos =
        "i,l,d,f,m,b,e,dt,do,to,dto,ts,g,c,s,by,sb,sh,us,ui,ul\n" +
        "-42,9000000000,1.5e3,2.25,1234.5678,TRUE,site,2025-06-01T10:30:00,2025-12-31,23:59:58,2025-06-01T10:30:00-03:00,01:02:03,6f9619ff-8b86-d011-b42d-00cf4fc964ff,x,texto,255,-128,-300,65535,4000000000,18000000000000000000\n" +
        ",,,,,,,,,,,,,,,,,,,,\n";

    private static CsvRow First(string csv, CsvOptions? options = null) => CsvQuery.FromCsv(csv, options ?? CsvOptions.Default).AsRows().First();

    [Fact]
    public void Get_ConvertsEverySupportedType()
    {
        var r = First(Tipos);

        Assert.Equal(-42, r.Get<int>("i"));
        Assert.Equal(9_000_000_000L, r.Get<long>("l"));
        Assert.Equal(1500d, r.Get<double>("d"));
        Assert.Equal(2.25f, r.Get<float>("f"));
        Assert.Equal(1234.5678m, r.Get<decimal>("m"));
        Assert.True(r.Get<bool>("b"));
        Assert.Equal(Canal.Site, r.Get<Canal>("e"));
        Assert.Equal(new DateTime(2025, 6, 1, 10, 30, 0), r.Get<DateTime>("dt"));
        Assert.Equal(new DateOnly(2025, 12, 31), r.Get<DateOnly>("do"));
        Assert.Equal(new TimeOnly(23, 59, 58), r.Get<TimeOnly>("to"));
        Assert.Equal(new DateTimeOffset(2025, 6, 1, 10, 30, 0, TimeSpan.FromHours(-3)), r.Get<DateTimeOffset>("dto"));
        Assert.Equal(new TimeSpan(1, 2, 3), r.Get<TimeSpan>("ts"));
        Assert.Equal(Guid.Parse("6f9619ff-8b86-d011-b42d-00cf4fc964ff"), r.Get<Guid>("g"));
        Assert.Equal('x', r.Get<char>("c"));
        Assert.Equal("texto", r.Get<string>("s"));
        Assert.Equal((byte)255, r.Get<byte>("by"));
        Assert.Equal((sbyte)-128, r.Get<sbyte>("sb"));
        Assert.Equal((short)-300, r.Get<short>("sh"));
        Assert.Equal((ushort)65535, r.Get<ushort>("us"));
        Assert.Equal(4_000_000_000u, r.Get<uint>("ui"));
        Assert.Equal(18_000_000_000_000_000_000ul, r.Get<ulong>("ul"));
    }

    [Fact]
    public void Get_NullableTypes_ReturnNullForEmptyFields()
    {
        var r = CsvQuery.FromCsv(Tipos).AsRows().Last();

        Assert.Null(r.Get<int?>("i"));
        Assert.Null(r.Get<decimal?>("m"));
        Assert.Null(r.Get<DateOnly?>("do"));
        Assert.Null(r.Get<Canal?>("e"));
        Assert.Null(r.Get<string>("s"));
        Assert.Equal(-42, CsvQuery.FromCsv(Tipos).AsRows().First().Get<int?>("i"));
    }

    [Fact]
    public void Get_EmptyIntoNonNullable_IsAnError_WithTheSuggestion()
    {
        var r = CsvQuery.FromCsv(Tipos).AsRows().Last();

        var erro = Assert.Throws<CsvFormatException>(() => r.Get<int>("i"));
        Assert.Contains("Int32?", erro.Message, StringComparison.Ordinal);
        Assert.Equal(3, erro.LineNumber);
        Assert.Equal(2, erro.RecordNumber);
        Assert.Equal("i", erro.ColumnName);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    public void Get_InvalidNumber_IsAnError_WithoutTheValue(string valor)
    {
        var r = First($"n\n{valor}\n");

        var erro = Assert.Throws<CsvFormatException>(() => r.Get<int>("n"));
        Assert.DoesNotContain(valor, erro.Message, StringComparison.Ordinal);
        Assert.Null(erro.Field);
    }

    [Fact]
    public void Get_WithIncludeFieldInErrors_ShowsTheValue()
    {
        var r = First("n\nabc\n", new CsvOptions { IncludeFieldInErrors = true });

        var erro = Assert.Throws<CsvFormatException>(() => r.Get<int>("n"));
        Assert.Equal("abc", erro.Field);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("Telefone")]
    [InlineData("loja,site")]
    public void Get_Enum_RejectsUndefinedValues(string valor)
        => Assert.Throws<CsvFormatException>(() => First($"e\n\"{valor}\"\n").Get<Canal>("e"));

    [Fact]
    public void Get_Enum_AcceptsNamesIgnoringCase_AndDefinedNumbers()
    {
        Assert.Equal(Canal.Loja, First("e\nLOJA\n").Get<Canal>("e"));
        Assert.Equal(Canal.Site, First("e\n1\n").Get<Canal>("e"));
    }

    [Fact]
    public void Get_UsesTheCulture_PtBr()
    {
        var r = First("valor;dia;quando\n\"1.234,56\";31/12/2025;31/12/2025 08:00\n", CsvOptions.PtBr);

        Assert.Equal(1234.56m, r.Get<decimal>("valor"));
        Assert.Equal(new DateOnly(2025, 12, 31), r.Get<DateOnly>("dia"));
        Assert.Equal(new DateTime(2025, 12, 31, 8, 0, 0), r.Get<DateTime>("quando"));
    }

    [Fact]
    public void Get_InvariantCulture_IsTheDefault()
        => Assert.Equal(1234.56m, First("v\n\"1,234.56\"\n").Get<decimal>("v"));

    [Fact]
    public void Get_UnsupportedType_Throws()
        => Assert.Throws<NotSupportedException>(() => First("a\n1\n").Get<Uri>("a"));

    [Fact]
    public void Get_CharNeedsExactlyOneCharacter()
        => Assert.Throws<CsvFormatException>(() => First("c\nab\n").Get<char>("c"));

    [Fact]
    public void Dictionary_Members()
    {
        var r = First("Loja,Valor\nCentro,10\n");
        IReadOnlyDictionary<string, string?> d = r;

        Assert.Equal(2, r.Count);
        Assert.Equal("Centro", r["loja"]);
        Assert.Equal("10", r[1]);
        Assert.Equal(["Loja", "Valor"], r.Keys);
        Assert.Equal(["Centro", "10"], r.Values);
        Assert.True(r.ContainsKey("VALOR"));
        Assert.False(r.ContainsKey("x"));
        Assert.True(r.TryGetValue("valor", out var valor));
        Assert.Equal("10", valor);
        Assert.False(r.TryGetValue("x", out var nada));
        Assert.Null(nada);
        Assert.Equal([new KeyValuePair<string, string?>("Loja", "Centro"), new("Valor", "10")], d.ToList());
        Assert.Equal(2, ((System.Collections.IEnumerable)r).Cast<object>().Count());
        Assert.Equal(10, r.Get<int>(1));
    }

    [Fact]
    public void Dictionary_InvalidAccess_Throws()
    {
        var r = First("a\n1\n");

        Assert.Throws<KeyNotFoundException>(() => r["x"]);
        Assert.Throws<KeyNotFoundException>(() => r.Get<int>("x"));
        Assert.Throws<ArgumentNullException>(() => r[(string)null!]);
        Assert.Throws<ArgumentOutOfRangeException>(() => r[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => r[-1]);
    }

    [Fact]
    public void Options_Presets()
    {
        Assert.Same(CsvOptions.Default, CsvOptions.Rfc4180);
        Assert.Equal(',', CsvOptions.Default.Delimiter);
        Assert.Equal('"', CsvOptions.Default.Quote);
        Assert.True(CsvOptions.Default.HasHeader);
        Assert.True(CsvOptions.Default.EmptyAsNull);
        Assert.False(CsvOptions.Default.Trim);
        Assert.Null(CsvOptions.Default.CommentPrefix);
        Assert.Equal(CultureInfo.InvariantCulture, CsvOptions.Default.Culture);
        Assert.Equal(CsvInvalidRowHandling.Throw, CsvOptions.Default.OnInvalidRow);
        Assert.Equal(1024 * 1024, CsvOptions.Default.MaxFieldLength);
        Assert.Equal(4 * 1024 * 1024, CsvOptions.Default.MaxRecordLength);
        Assert.Equal(10_000_000, CsvOptions.Default.MaxRecords);
        Assert.Equal(1024, CsvOptions.Default.MaxColumns);
        Assert.Equal(';', CsvOptions.PtBr.Delimiter);
        Assert.Equal("pt-BR", CsvOptions.PtBr.Culture.Name);
    }

    [Fact]
    public void Options_AreValidated()
    {
        Assert.Throws<ArgumentException>(() => new CsvOptions { Delimiter = '\n' });
        Assert.Throws<ArgumentException>(() => new CsvOptions { Quote = '\r' });
        Assert.Throws<ArgumentNullException>(() => new CsvOptions { Culture = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxFieldLength = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxRecordLength = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxRecords = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvOptions { MaxColumns = 0 });
        Assert.Throws<ArgumentException>(() => CsvQuery.FromCsv("a", new CsvOptions { Delimiter = '"' }));
        Assert.Throws<ArgumentException>(() => CsvQuery.FromCsv("a", new CsvOptions { CommentPrefix = ',' }));
        Assert.Throws<ArgumentException>(() => CsvQuery.FromCsv("a", new CsvOptions { CommentPrefix = '"' }));
    }

    [Fact]
    public void Arguments_AreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv((string)null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv((System.IO.TextReader)null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv((System.IO.Stream)null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv("a", null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv(System.IO.TextReader.Null, null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv(System.IO.Stream.Null, null!));
    }

    [Fact]
    public void Report_ReturnsACopy()
    {
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };
        var consulta = CsvQuery.FromCsv("a,b\n1\n", opcoes).AsRows();

        _ = consulta.ToList();
        var antes = relatorio.Errors;
        _ = consulta.ToList();

        Assert.Single(antes);
        Assert.Equal(2, relatorio.SkippedRows);
    }
}
