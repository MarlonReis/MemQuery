using System;
using System.Linq;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvMappingTests
{
    private const string Vendas = "loja,valor,dia,desconto,canal\nCentro,10.5,2025-06-01,,site\nNorte,20,2025-06-02,5,Loja\n";

    private static readonly Venda[] Esperadas =
    [
        new("Centro", 10.5m, new DateOnly(2025, 6, 1), null, Canal.Site),
        new("Norte", 20m, new DateOnly(2025, 6, 2), 5, Canal.Loja),
    ];

    private static readonly CsvOptions Pular = new() { OnInvalidRow = CsvInvalidRowHandling.Skip };

    [Fact]
    public void Delegate_ReadsEachRecord()
    {
        var vendas = CsvQuery.FromCsv(Vendas)
            .As(r => new Venda(r["loja"]!, r.Get<decimal>("valor"), r.Get<DateOnly>("dia"), r.Get<int?>("desconto"), r.Get<Canal>(4)))
            .ToList();

        Assert.Equal(Esperadas, vendas);
    }

    [Fact]
    public void Delegate_ConversionErrors_AreRowErrors()
    {
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };

        var valores = CsvQuery.FromCsv("v\n1\nx\n3\n", opcoes).As(r => r.Get<int>("v")).ToList();

        Assert.Equal([1, 3], valores);
        Assert.Equal(3, relatorio.Errors.Single().LineNumber);
        Assert.Equal("v", relatorio.Errors.Single().ColumnName);
    }

    [Fact]
    public void Delegate_OwnExceptions_AreWrappedAsRowErrors()
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("v\n1\n").As<int>(r => int.Parse("x" + r[0], System.Globalization.CultureInfo.InvariantCulture)).ToList());

        Assert.IsType<FormatException>(erro.InnerException);
        Assert.Equal(2, erro.LineNumber);
        Assert.Single(CsvQuery.FromCsv("v\n1\n2\n", Pular).As(r => r[0] == "1" ? throw new ArgumentException("não") : r[0]));
    }

    [Fact]
    public void Delegate_OtherExceptions_PassThrough()
        => Assert.Throws<InvalidOperationException>(() => CsvQuery.FromCsv("v\n1\n", Pular).As<int>(_ => throw new InvalidOperationException("bug")).ToList());

    [Fact]
    public void Record_GivesAccessToTheCurrentRecord()
    {
        var info = CsvQuery.FromCsv("a,b\n\"x\ny\",2\n3,4\n")
            .As(r => (r.Count, r.LineNumber, r.RecordNumber, Span: r.GetSpan(0).ToString(), r.HasColumn("B"), r.HasColumn("c"), Por: r[1]))
            .ToList();

        Assert.Equal([(2, 2L, 1L, "x\ny", true, false, "2"), (2, 4L, 2L, "3", true, false, "4")], info);
    }

    [Fact]
    public void Record_InvalidAccess()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CsvQuery.FromCsv("a\n1\n").As(r => r[1]).ToList());
        Assert.Throws<ArgumentOutOfRangeException>(() => CsvQuery.FromCsv("a\n1\n").As(r => r.GetSpan(-1).Length).ToList());
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv("a\n1\n").As(r => r.HasColumn(null!)).ToList());
        var faltando = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("a\n1\n", Pular).As(r => r["b"]).ToList());
        Assert.Contains("'b'", faltando.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Map_ReadsAndChecksTheHeaderBeforeTheFirstRow()
    {
        var mapa = CsvMap.For<Medida>(m => m
            .Column("sensor", x => x.Sensor)
            .Column("valor", x => x.Valor)
            .Column("fator", x => x.Fator)
            .Reads(r => new Medida(r["sensor"]!, r.Get<int>("valor"), r.Get<decimal?>("fator"))));

        Assert.Equal([new Medida("t1", 3, null), new Medida("t2", 4, 1.5m)], CsvQuery.FromCsv("Sensor,Valor,Fator\nt1,3,\nt2,4,1.5\n").As(mapa).ToList());
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("sensor,valor\nt1,3\n", Pular).As(mapa).ToList());
        Assert.Contains("fator", erro.Message, StringComparison.Ordinal);
        Assert.Equal(1, erro.LineNumber);
    }

    [Fact]
    public void Map_IsImmutable_AndValidatesItsColumns()
    {
        var vazio = CsvMap.For<Medida>(m => m);
        var comSensor = vazio.Column("sensor", x => x.Sensor);

        Assert.Empty(vazio.Columns);
        Assert.Equal(["sensor"], comSensor.Columns);
        Assert.Throws<ArgumentException>(() => comSensor.Column("SENSOR", x => x.Valor));
        Assert.Throws<ArgumentException>(() => comSensor.Column("", x => x.Valor));
        Assert.Throws<ArgumentNullException>(() => comSensor.Column<int>("valor", null!));
        Assert.Throws<ArgumentNullException>(() => comSensor.Reads(null!));
        Assert.Throws<ArgumentNullException>(() => CsvMap.For<Medida>(null!));
        Assert.Throws<ArgumentNullException>(() => CsvMap.For<Medida>(_ => null!));
        Assert.Throws<ArgumentException>(() => CsvQuery.FromCsv("sensor\n").As(comSensor));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv("sensor\n").As((CsvMap<Medida>)null!));
        Assert.Throws<ArgumentNullException>(() => CsvQuery.FromCsv("sensor\n").As((Func<CsvRecord, Medida>)null!));
    }

    [Fact]
    public void AsRecord_UsesTheStaticAbstractMember()
        => Assert.Equal([new Linha("A1", 3)], CsvQuery.FromCsv("sku,quantidade\nA1,3\n").AsRecord<Linha>().ToList());

    [Fact]
    public void Reflection_PositionalRecord_ByHeaderNamesIgnoringCase()
        => Assert.Equal(Esperadas, CsvQuery.FromCsv(Vendas).As<Venda>().ToList());

    [Fact]
    public void Reflection_CsvColumn_ByNameOnPropertyAndByIndexOnParameter()
        => Assert.Equal([new VendaRenomeada("Centro", 10.5m)], CsvQuery.FromCsv("loja,valor\nCentro,10.5\n").As<VendaRenomeada>().ToList());

    [Fact]
    public void Reflection_ClassWithSettersAndInit()
    {
        var produto = CsvQuery.FromCsv("sku,preço,estoque,extra\nA1,9.90,5,x\n").As<Produto>().Single();

        Assert.Equal("A1", produto.Sku);
        Assert.Equal(9.90m, produto.Preco);
        Assert.Equal(-1, produto.Estoque);
        Assert.Equal("padrão", produto.SemColuna);
    }

    [Fact]
    public void Reflection_ConstructorThenRemainingProperties()
    {
        var mista = CsvQuery.FromCsv("sku,quantidade\nA1,4\n").As<Mista>().Single();

        Assert.Equal(("A1", 4), (mista.Sku, mista.Quantidade));
    }

    [Fact]
    public void Reflection_ChoosesTheLargestMatchingConstructor()
    {
        Assert.Equal(2, CsvQuery.FromCsv("a,b\nx,y\n").As<DoisConstrutores>().Single().Usado);
        Assert.Equal(1, CsvQuery.FromCsv("a\nx\n").As<DoisConstrutores>().Single().Usado);
    }

    [Fact]
    public void Reflection_OptionalParameters_UseTheirDefault()
    {
        Assert.Equal(new ComOpcional("Centro"), CsvQuery.FromCsv("loja\nCentro\n").As<ComOpcional>().Single());
        Assert.Equal(new ComOpcional("Centro", 2), CsvQuery.FromCsv("loja,peso\nCentro,2\n").As<ComOpcional>().Single());
    }

    [Fact]
    public void Reflection_Struct_WithProperties()
        => Assert.Equal(new Ponto { X = 1, Y = 2 }, CsvQuery.FromCsv("x,y\n1,2\n").As<Ponto>().Single());

    [Fact]
    public void Reflection_WithoutHeader_UsesConstructorPositions()
    {
        var semCabecalho = new CsvOptions { HasHeader = false };

        Assert.Equal([new Medida("t1", 3, 0.5m)], CsvQuery.FromCsv("t1,3,0.5\n", semCabecalho).As<Medida>().ToList());
    }

    [Fact]
    public void Reflection_MissingColumns_AreFatal_AndListed()
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("loja\nCentro\n", Pular).As<Venda>().ToList());

        Assert.Contains("valor", erro.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("canal", erro.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Loja,", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reflection_WithoutPublicConstructor_IsFatal()
        => Assert.Contains("construtor", Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("nome\nx\n").As<SemConstrutorPublico>().ToList()).Message, StringComparison.Ordinal);

    [Fact]
    public void Reflection_UnsupportedMemberType_Throws()
        => Assert.Throws<NotSupportedException>(() => CsvQuery.FromCsv("nome,site\nx,http://a\n").As<ComUri>().ToList());

    [Fact]
    public void Reflection_ConversionErrors_AreRowErrors_WithTheColumn()
    {
        var relatorio = new CsvReport();
        var opcoes = new CsvOptions { OnInvalidRow = CsvInvalidRowHandling.Skip, Report = relatorio };

        var vendas = CsvQuery.FromCsv(Vendas + "Sul,muito,2025-06-03,,site\n", opcoes).As<Venda>().ToList();

        Assert.Equal(Esperadas, vendas);
        Assert.Equal("valor", relatorio.Errors.Single().ColumnName);
        Assert.Equal(4, relatorio.Errors.Single().LineNumber);
    }

    [Fact]
    public void Reflection_ConstructorExceptions_AreRowErrors()
    {
        var erro = Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("nome\n\" \"\n").As<Validado>().ToList());

        Assert.IsType<ArgumentException>(erro.InnerException);
        Assert.Single(CsvQuery.FromCsv("nome\n\" \"\nok\n", Pular).As<Validado>());
    }

    [Fact]
    public void Reflection_EmptyIntoNonNullable_IsARowError()
        => Assert.Contains("Decimal?", Assert.Throws<CsvFormatException>(() => CsvQuery.FromCsv("loja,valor,dia,desconto,canal\nA,,2025-01-01,,site\n").As<Venda>().ToList()).Message, StringComparison.Ordinal);
}
