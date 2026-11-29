using System;
using System.Globalization;
using System.IO;
using System.Linq;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace MemQuery.Csv.Tests;

public class CsvWritingTests
{
    private static readonly CsvMap<Medida> Mapa = CsvMap.For<Medida>(m => m
        .Column("sensor", x => x.Sensor)
        .Column("valor", x => x.Valor)
        .Column("fator", x => x.Fator)
        .Reads(r => new Medida(r["sensor"]!, r.Get<int>("valor"), r.Get<decimal?>("fator"))));

    [Fact]
    public void Writes_HeaderAndRecords_WithCrlf()
        => Assert.Equal("sensor,valor,fator\r\nt1,3,\r\nt2,-4,1.5\r\n", new[] { new Medida("t1", 3, null), new Medida("t2", -4, 1.5m) }.ToCsv(Mapa));

    [Theory]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("diz \"oi\"", "\"diz \"\"oi\"\"\"")]
    [InlineData("linha 1\nlinha 2", "\"linha 1\nlinha 2\"")]
    [InlineData("x\r", "\"x\r\"")]
    [InlineData(" espaço", "\" espaço\"")]
    [InlineData("espaço ", "\"espaço \"")]
    [InlineData("", "\"\"")]
    [InlineData("simples", "simples")]
    public void Quotes_OnlyWhenNeeded(string valor, string esperado)
        => Assert.Equal($"sensor\r\n{esperado}\r\n", new[] { new Medida(valor, 0, null) }.ToCsv(CsvMap.For<Medida>(m => m.Column("sensor", x => x.Sensor))));

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+55 81 9999")]
    [InlineData("-2")]
    [InlineData("@SOMA(A1)")]
    [InlineData("\tx")]
    [InlineData("=HYPERLINK(\"http://mal\")")]
    public void FormulaInjection_IsNeutralized_InTextFields(string perigoso)
    {
        var csv = new[] { new Medida(perigoso, -5, -1.5m) }.ToCsv(Mapa, new CsvOptions { HasHeader = false });
        var lido = CsvQuery.FromCsv(csv, new CsvOptions { HasHeader = false }).AsRows().Single();

        Assert.Equal("'" + perigoso, lido[0]);
        Assert.Equal("-5", lido[1]);      // números não são texto: ficam como estão
        Assert.Equal("-1.5", lido[2]);
    }

    [Fact]
    public void FormulaInjection_CanBeDisabled()
    {
        var csv = new[] { new Medida("=1+1", 0, null) }.ToCsv(Mapa, new CsvOptions { EscapeFormulas = false, HasHeader = false });

        Assert.StartsWith("=1+1,", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void CharsAreTextToo()
    {
        var mapa = CsvMap.For<Medida>(m => m.Column("c", x => x.Sensor[0]));

        Assert.Equal("c\r\n'=\r\n", new[] { new Medida("=x", 0, null) }.ToCsv(mapa));
    }

    [Fact]
    public void Formats_DatesInIso_NumbersInTheCulture_BoolsAndEnums()
    {
        var mapa = CsvMap.For<Venda>(m => m
            .Column("loja", v => v.Loja)
            .Column("valor", v => v.Valor)
            .Column("dia", v => v.Dia)
            .Column("hora", _ => new TimeOnly(8, 30))
            .Column("quando", _ => new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc))
            .Column("fuso", _ => new DateTimeOffset(2025, 6, 1, 10, 0, 0, TimeSpan.FromHours(-3)))
            .Column("dura", _ => TimeSpan.FromMinutes(90))
            .Column("ok", _ => true)
            .Column("canal", v => v.Canal)
            .Column("id", _ => Guid.Empty));
        var venda = new Venda("Centro", 1234.5m, new DateOnly(2025, 12, 31), null, Canal.Site);

        Assert.Equal(
            "loja;valor;dia;hora;quando;fuso;dura;ok;canal;id\r\nCentro;1234,5;2025-12-31;08:30:00;2025-06-01T10:00:00Z;2025-06-01T10:00:00-03:00;01:30:00;true;Site;00000000-0000-0000-0000-000000000000\r\n",
            new[] { venda }.ToCsv(mapa, CsvOptions.PtBr));
        Assert.Contains(",1234.5,", new[] { venda }.ToCsv(mapa), StringComparison.Ordinal);
    }

    [Fact]
    public void Options_DelimiterQuoteNewLineHeaderAndComment()
    {
        var opcoes = new CsvOptions { Delimiter = '\t', Quote = '\'', NewLine = "\n", HasHeader = false, CommentPrefix = '#', EscapeFormulas = false };

        var csv = new[] { new Medida("it's", 1, null), new Medida("#não é comentário", 2, null) }.ToCsv(Mapa, opcoes);

        Assert.Equal("'it''s'\t1\t\n'#não é comentário'\t2\t\n", csv);
        Assert.Equal(new[] { "it's", "#não é comentário" }, CsvQuery.FromCsv(csv, opcoes).AsRows().Select(r => r[0]));
    }

    [Fact]
    public void Writer_IsNotClosed_AndArgumentsAreValidated()
    {
        using var destino = new StringWriter(CultureInfo.InvariantCulture);
        Medida[] nada = [];

        nada.ToCsv(destino, Mapa);
        destino.Write("fim");

        Assert.Equal("sensor,valor,fator\r\nfim", destino.ToString());
        Assert.Throws<ArgumentNullException>(() => ((Medida[])null!).ToCsv(Mapa));
        Assert.Throws<ArgumentNullException>(() => nada.ToCsv((CsvMap<Medida>)null!));
        Assert.Throws<ArgumentNullException>(() => nada.ToCsv(Mapa, null!));
        Assert.Throws<ArgumentNullException>(() => nada.ToCsv(null!, Mapa));
        Assert.Throws<ArgumentException>(() => nada.ToCsv(Mapa, new CsvOptions { Quote = ',' }));
        Assert.Throws<ArgumentException>(() => new CsvOptions { NewLine = ";" });
    }

    [Fact]
    public void Query_CanBeWrittenDirectly()
    {
        var consulta = new[] { new Medida("a", 1, null), new Medida("b", 2, null) }.AsQuery().Where(m => m.Valor).GreaterThan(1);

        Assert.Equal("sensor,valor,fator\r\nb,2,\r\n", consulta.ToCsv(Mapa));
    }

    [Fact]
    public void RoundTrip_WithTheSameMap()
        => Prop.ForAll(ArbMap.Default.ArbFor<(string?, int, decimal?)[]>(), linhas =>
        {
            var medidas = linhas.Select(l => new Medida(l.Item1 ?? "", l.Item2, l.Item3)).ToArray();
            var semFormulas = new CsvOptions { EscapeFormulas = false };
            var lidas = CsvQuery.FromCsv(medidas.ToCsv(Mapa, semFormulas), semFormulas).As(Mapa).ToList();
            return lidas.SequenceEqual(medidas);
        }).QuickCheckThrowOnFailure();

    [Fact]
    public void WithProtection_NoTextFieldStartsAsAFormula()
        => Prop.ForAll(ArbMap.Default.ArbFor<string?[]>(), textos =>
        {
            var medidas = textos.Select(t => new Medida(t ?? "", 0, null)).ToArray();
            var lidas = CsvQuery.FromCsv(medidas.ToCsv(Mapa)).AsRows().Select(r => r["sensor"] ?? "").ToList();
            return lidas.All(t => t.Length == 0 || t[0] is not ('=' or '+' or '-' or '@' or '\t' or '\r'));
        }).QuickCheckThrowOnFailure();
}
