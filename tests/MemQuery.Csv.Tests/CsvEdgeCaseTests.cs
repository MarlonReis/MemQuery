using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemQuery.Csv.Internal;
using Xunit;

namespace MemQuery.Csv.Tests;

/// <summary>
/// Fronteiras que os testes de mutação (Stryker) mostraram sem verificação: limites exatos, a primeira coluna, o BOM
/// só no começo do texto, linhas contadas depois de linhas vazias e o mapeamento por reflexão sem cabeçalho.
/// </summary>
public class CsvEdgeCaseTests
{
    private static CsvFormatException Fails(Func<object?> action) => Assert.Throws<CsvFormatException>(action);

    private static List<CsvRow> Rows(string csv, CsvOptions? options = null) => CsvQuery.FromCsv(csv, options ?? CsvOptions.Default).AsRows().ToList();

    [Fact]
    public void NewLine_Invalid_ExplainsTheAcceptedValues()
    {
        var erro = Assert.Throws<ArgumentException>(() => new CsvOptions { NewLine = "\t" });

        Assert.Equal("NewLine precisa ser \"\\r\\n\", \"\\n\" ou \"\\r\". (Parameter 'value')", erro.Message);
    }

    [Fact]
    public void FirstColumn_IsFoundByEveryLookup()
    {
        var linha = Rows("loja,valor\nCentro,10\n").Single();
        var registro = CsvQuery.FromCsv("loja,valor\nCentro,10\n").As(r => r.HasColumn("LOJA")).Single();

        Assert.True(linha.ContainsKey("loja"));
        Assert.True(linha.TryGetValue("LOJA", out var loja));
        Assert.Equal("Centro", loja);
        Assert.False(linha.TryGetValue("outra", out var nada));
        Assert.Null(nada);
        Assert.True(registro);
    }

    [Fact]
    public void Record_IndexPastTheLastField_IsOutOfRange()
    {
        var erro = Assert.Throws<ArgumentOutOfRangeException>(() => CsvQuery.FromCsv("a,b\n1,2\n").As(r => r[2]).ToList());

        Assert.Equal("index", erro.ParamName);
    }

    [Fact]
    public void Record_IsReusedForEveryRow()
    {
        var registros = CsvQuery.FromCsv("a\n1\n2\n3\n").As(r => r).ToList();

        Assert.Equal(3, registros.Count);
        Assert.Single(registros.Distinct());
    }

    [Fact]
    public void Map_WithMissingColumns_NamesThem()
    {
        var mapa = CsvMap.For<Linha>(m => m.Column("sku", l => l.Sku).Column("quantidade", l => l.Quantidade).Reads(r => new Linha(r["sku"]!, 0)));

        var erro = Fails(() => CsvQuery.FromCsv("codigo\nA1\n").As(mapa).ToList());

        Assert.Equal("O cabeçalho não tem as colunas do mapeamento: sku, quantidade (linha 1, registro 0, coluna 1).", erro.Message);
    }

    [Fact]
    public void Map_RejectingARecord_SaysWhichType()
    {
        var erro = Fails(() => CsvQuery.FromCsv("a\nx\n").As<int>(r => throw new FormatException("ruim")).ToList());

        Assert.Equal("O mapeamento para Int32 rejeitou o registro (linha 2, registro 1, coluna 'a').", erro.Message);
        Assert.IsType<FormatException>(erro.InnerException);
    }

    [Fact]
    public void ErrorMessage_WithoutTheField_EndsAfterThePosition()
    {
        var erro = Fails(() => Rows("loja,valor\nCentro,1\"0\n"));

        Assert.Equal(
            "Aspas no meio de um campo sem aspas; um campo com aspas começa com aspas, e aspas dentro dele são escritas em dobro (linha 2, registro 1, coluna 'valor').",
            erro.Message);
    }

    [Fact]
    public void ErrorMessage_InAColumnWithoutAName_UsesTheColumnNumber()
    {
        var erro = Fails(() => Rows("loja,,valor\nCentro,1\"0,2\n"));

        Assert.Null(erro.ColumnName);
        Assert.Equal(1, erro.ColumnIndex);
        Assert.Contains("(linha 2, registro 1, coluna 2)", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_InAColumnPastTheHeader_HasNoColumnName()
    {
        var erro = Fails(() => Rows("a,b\n1,2,x\"y\n"));

        Assert.Equal(2, erro.ColumnIndex);
        Assert.Null(erro.ColumnName);
    }

    [Fact]
    public void Header_WithSeveralEmptyNames_IsAccepted()
    {
        var linha = Rows("a,,,b\n1,2,3,4\n").Single();

        Assert.Equal("4", linha["b"]);
        Assert.Equal("2", linha[1]);
    }

    [Fact]
    public void Header_WithARepeatedName_IsFatal()
    {
        var erro = Fails(() => Rows("a,b,A\n1,2,3\n"));

        Assert.Equal("O cabeçalho tem a coluna repetida; renomeie uma delas (linha 1, registro 0, coluna 'A').", erro.Message);
        Assert.Equal(2, erro.ColumnIndex);
        Assert.False(erro.IsRowError);
    }

    [Theory]
    [InlineData("a,b,c\n1,2\n", 2, 1)]
    [InlineData("a,b,c\n1,2,3,4\n", 4, 2)]
    public void WrongColumnCount_PointsAtTheLastColumnBothHave(string csv, int campos, int coluna)
    {
        var erro = Fails(() => Rows(csv));

        Assert.Equal(coluna, erro.ColumnIndex);
        Assert.StartsWith($"O registro tem {campos} colunas, mas o cabeçalho tem 3", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Trim_KeepsTheSpacesOfAQuotedField_BeforeAnEmptyField()
    {
        var opcoes = new CsvOptions { Trim = true, HasHeader = false, EmptyAsNull = false };

        var linha = Rows("\" x \",\n", opcoes).Single();

        Assert.Equal(" x ", linha[0]);
        Assert.Equal("", linha[1]);
    }

    [Fact]
    public void Trim_WithAnEmptyFirstField_Works()
    {
        var opcoes = new CsvOptions { Trim = true, HasHeader = false };

        var linha = Rows(",b\n", opcoes).Single();

        Assert.Null(linha[0]);
        Assert.Equal("b", linha[1]);
    }

    [Fact]
    public void MaxFieldLength_AcceptsAFieldOfExactlyTheLimit_InAnyColumn()
    {
        var opcoes = new CsvOptions { MaxFieldLength = 3, HasHeader = false };

        Assert.Equal("ccc", Rows("aaa,bbb,ccc\n", opcoes).Single()[2]);
        var erro = Fails(() => Rows("aaa,bbbb\n", opcoes));
        Assert.Equal("O campo passou do limite de 3 caracteres. Aumente CsvOptions.MaxFieldLength se o arquivo for confiável. (linha 1, registro 1, coluna 2).", erro.Message);
    }

    [Fact]
    public void MaxRecordLength_AcceptsARecordOfExactlyTheLimit()
    {
        var opcoes = new CsvOptions { MaxRecordLength = 6, HasHeader = false };

        Assert.Equal("ccc", Rows("aaa,ccc\n", opcoes).Single()[1]);
        var erro = Fails(() => Rows("aaa,cccc\n", opcoes));
        Assert.Equal("O registro passou do limite de 6 caracteres. Aumente CsvOptions.MaxRecordLength se o arquivo for confiável. (linha 1, registro 1, coluna 2).", erro.Message);
    }

    [Fact]
    public void BlankLines_AreCountedInTheLineNumber()
    {
        var erro = Fails(() => Rows("a,b\n\n\r\n\r1,2,3\n"));

        Assert.Equal(5, erro.LineNumber);
    }

    [Fact]
    public void NulAfterAClosingQuote_IsARowError()
    {
        var erro = Fails(() => Rows("a,b\n\"x\"\0,y\n"));

        Assert.StartsWith("Caractere depois das aspas de fechamento", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NulDelimiter_SeparatesFields_AndDoesNotEndTheRecord()
    {
        var linha = Rows("a\0b\n1\02\n", new CsvOptions { Delimiter = '\0' }).Single();

        Assert.Equal("1", linha["a"]);
        Assert.Equal("2", linha["b"]);
    }

    [Fact]
    public void NulQuote_ClosesAQuotedField()
    {
        var linha = Rows("a,b\n\0x,y\0,2\n", new CsvOptions { Quote = '\0' }).Single();

        Assert.Equal("x,y", linha["a"]);
        Assert.Equal("2", linha["b"]);
    }

    [Fact]
    public void Comment_WithANulCharacter_IsSkippedEntirely()
    {
        var opcoes = new CsvOptions { CommentPrefix = '#' };

        var linhas = Rows("a,b\n# x\0y,z\n1,2\n", opcoes);

        Assert.Equal("1", Assert.Single(linhas)["a"]);
        Assert.Equal(3, linhas[0].LineNumber);
    }

    [Theory]
    [InlineData("\"l1\nl2\n\nl4\nl5\"")]
    [InlineData("\"l1\r\nl2\n\nl4\r\nl5\"")]
    public void QuotedField_WithSeveralLineBreaks_CountsEachOne(string campo)
    {
        var erro = Fails(() => Rows("a,b\n" + campo + ",1\n1,2,3\n"));

        Assert.Equal(7, erro.LineNumber);
    }

    [Fact]
    public void Bom_AtTheStartOfTheText_IsIgnored()
    {
        Assert.Equal("1", Rows("\uFEFFa,b\n1,2\n").Single()["a"]);
        Assert.Equal("\uFEFF1", Rows("a\n\uFEFF1\n").Single()["a"]);
    }

    [Fact]
    public void Bom_InsideTheText_IsKept_EvenAtTheEdgeOfARead()
    {
        using var leitor = new TrickleReader("a\n1\uFEFF2\n", 1);

        Assert.Equal("1\uFEFF2", CsvQuery.FromCsv(leitor).AsRows().Single()["a"]);
    }

    [Fact]
    public void ReaderCreatedHere_IsClosedAtTheEnd()
    {
        var entrada = new ProprioInput("a\n1\n");

        Assert.Single(new CsvRecords<CsvRow>(entrada, CsvOptions.Default, (_, _) => (p, _) => null!).ToList());
        Assert.True(entrada.Reader!.Disposed);
        Assert.True(new StringCsvInput("").OwnsReader);
        Assert.True(new OnceCsvInput(new MemoryStream()).OwnsReader);
        Assert.False(new OnceCsvInput(new StringReader("")).OwnsReader);
    }

    [Fact]
    public void Enumerable_WorksThroughTheNonGenericInterfaces()
    {
        IEnumerable registros = new CsvRecords<string>(new StringCsvInput("a\n1\n"), CsvOptions.Default, (_, _) => (p, _) => p.FieldText(0)!);

        var e = registros.GetEnumerator();
        Assert.True(e.MoveNext());
        Assert.Equal("1", e.Current);
        Assert.False(e.MoveNext());
        Assert.Throws<NotSupportedException>(e.Reset);
    }

    [Fact]
    public void Writing_FormatsBooleansTimeSpansAndOtherValues()
    {
        var mapa = CsvMap.For<int>(m => m
            .Column("falso", _ => false)
            .Column("verdadeiro", _ => true)
            .Column("duracao", _ => new TimeSpan(1, 2, 3, 4, 5))
            .Column("uri", _ => new Uri("https://exemplo.org/a"))
            .Column("nulo", _ => new SemTexto()));

        Assert.Equal("falso,verdadeiro,duracao,uri,nulo\r\nfalse,true,1.02:03:04.0050000,https://exemplo.org/a,\"\"\r\n", new[] { 1 }.ToCsv(mapa));
    }

    [Fact]
    public void Reflection_ConstructorArguments_AreNotSetAgainThroughSetters()
    {
        Assert.Equal("ANA", CsvQuery.FromCsv("nome\nana\n").As<Normalizado>().Single().Nome);
    }

    [Fact]
    public void Reflection_WithoutHeader_LeavesUnmatchedPropertiesAlone()
    {
        var item = CsvQuery.FromCsv("a,b\n", new CsvOptions { HasHeader = false }).As<SoPropriedades>().Single();

        Assert.Null(item.X);
        Assert.Equal("padrão", item.Terceira);
    }

    [Fact]
    public void Reflection_ColumnIndex_PastTheEnd_IsIgnoredForAProperty()
    {
        var item = CsvQuery.FromCsv("x,y\n1,2\n").As<SoPropriedades>().Single();

        Assert.Equal("1", item.X);
        Assert.Equal("padrão", item.Terceira);
        Assert.Equal("3", CsvQuery.FromCsv("x,y,z\n1,2,3\n").As<SoPropriedades>().Single().Terceira);
    }

    [Fact]
    public void Reflection_ParameterAttribute_WinsOverThePropertyAttribute()
    {
        Assert.Equal("1", CsvQuery.FromCsv("a,b\n1,2\n").As<DoisAtributos>().Single().Valor);
    }

    [Fact]
    public void Reflection_ParameterWithoutAProperty_IsMatchedByName()
    {
        Assert.Equal("X1", CsvQuery.FromCsv("codigo\nX1\n").As<SemPropriedade>().Single().Valor);
    }

    [Fact]
    public void Reflection_UnsupportedType_IsRejectedWhenTheHeaderIsRead()
    {
        var porConstrutor = Assert.Throws<NotSupportedException>(() => CsvQuery.FromCsv("nome,site\n").As<ComUri>().ToList());
        var porSetter = Assert.Throws<NotSupportedException>(() => CsvQuery.FromCsv("nome,site\n").As<ComSetterDeUri>().ToList());

        Assert.Equal("ComUri tem um membro do tipo Uri, que não é aceito numa coluna CSV; use um mapeamento explícito (CsvMap ou delegate).", porConstrutor.Message);
        Assert.StartsWith("ComSetterDeUri tem um membro do tipo Uri", porSetter.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reflection_WithHeader_DoesNotFallBackToThePosition()
    {
        var erro = Fails(() => CsvQuery.FromCsv("x,y\n1,2\n").As<TresComPadrao>().ToList());

        Assert.Equal("O cabeçalho não tem as colunas que TresComPadrao exige: A, B, C (linha 1, registro 0, coluna 1).", erro.Message);
    }

    [Fact]
    public void Reflection_WithoutHeader_ANamedColumnIsNotTakenByPosition()
    {
        var erro = Fails(() => CsvQuery.FromCsv("a,b\n", new CsvOptions { HasHeader = false }).As<ComNomeInexistente>().ToList());

        Assert.Contains("ComNomeInexistente exige: A", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reflection_WithoutHeader_AParameterPastTheLastColumnUsesItsDefault()
    {
        var item = CsvQuery.FromCsv("a,b\n", new CsvOptions { HasHeader = false }).As<TresComPadrao>().Single();

        Assert.Equal(new TresComPadrao("a", "b", "c"), item);
    }

    [Fact]
    public void Reflection_NoPublicConstructor_SaysSo()
    {
        var erro = Fails(() => CsvQuery.FromCsv("nome\nx\n").As<SemConstrutorPublico>().ToList());

        Assert.StartsWith("SemConstrutorPublico não tem construtor público (linha 1", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reflection_ConstructorThatThrows_IsARowError()
    {
        var erro = Fails(() => CsvQuery.FromCsv("nome\n \n", new CsvOptions { EmptyAsNull = false }).As<Validado>().ToList());

        Assert.StartsWith("Validado rejeitou o registro (linha 2", erro.Message, StringComparison.Ordinal);
        Assert.IsType<ArgumentException>(erro.InnerException);
    }

    [Theory]
    [InlineData("Canal", "Valor que não é um nome de Canal")]
    [InlineData("Int32", "Valor que não converte para Int32")]
    public void Conversion_Errors_DescribeTheProblem(string tipo, string problema)
    {
        var erro = tipo == "Canal"
            ? Fails(() => CsvQuery.FromCsv("v\nx\n").As(r => r.Get<Canal>("v")).ToList())
            : Fails(() => CsvQuery.FromCsv("v\nx\n").As(r => r.Get<int>("v")).ToList());

        Assert.Equal($"{problema} (linha 2, registro 1, coluna 'v').", erro.Message);
    }

    [Fact]
    public void Conversion_ToAnUnsupportedType_IsNotSupported()
    {
        var erro = Assert.Throws<NotSupportedException>(() => CsvQuery.FromCsv("v\nx\n").As(r => r.Get<Uri>("v")).ToList());

        Assert.Equal("O tipo Uri não é aceito numa coluna CSV.", erro.Message);
    }

    /// <summary>Entrada que cria o próprio leitor e o registra, para conferir que ele é fechado.</summary>
    private sealed class ProprioInput(string text) : CsvInput
    {
        public TrickleReader? Reader { get; private set; }

        public override bool OwnsReader => true;

        public override TextReader Open() => Reader = new TrickleReader(text, 100);
    }
}
