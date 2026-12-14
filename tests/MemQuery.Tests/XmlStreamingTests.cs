using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using MemQuery.Tests.XmlStreaming;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.Tests;

/// <summary>Leitura em streaming por elemento (ADR 0031): fluxos, namespaces, codificação, segurança e erros.</summary>
public class XmlStreamingTests
{
    private const string Lote = """
        <lote>
          <evento id="A"><valor>10.5</valor></evento>
          <evento id="B"><valor>4.5</valor></evento>
          <evento id="C"><valor>85</valor></evento>
        </lote>
        """;

    private const string Xxe = "<?xml version=\"1.0\"?><!DOCTYPE lote [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><lote><evento><obs>&x;</obs></evento></lote>";

    private const string BilionDeRisadas =
        "<?xml version=\"1.0\"?><!DOCTYPE lote [<!ENTITY a \"rs\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\"><!ENTITY c \"&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;\">]><lote><evento><obs>&c;</obs></evento></lote>";

    [Theory]
    [InlineData("<lote><evento id=\"A\"/><evento id=\"B\"></lote>")]
    [InlineData("<lote><evento id=\"A\"/><evento id=\"B\">")]
    public void LeitorProprio_QueSoLeOAtributo_NaoEscondeUmArquivoTruncado(string xml)
    {
        // Fechar a subárvore engolia o erro do fim do arquivo e o leitor do fluxo só parava: o "B" saía como se o
        // documento estivesse completo.
        using var ids = XmlQuery.FromXml(xml).Elements("evento", r => r.GetAttribute("id")).AsQuery().GetEnumerator();

        Assert.True(ids.MoveNext());
        Assert.Equal("A", ids.Current);
        var erro = Assert.Throws<FormatException>(() => ids.MoveNext());
        Assert.StartsWith("XML inválido na linha 1", erro.Message, StringComparison.Ordinal);
        Assert.Contains("depois de 1 elemento(s) <evento>", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Stream_Elements_SomaUmRegistroPorElemento()
    {
        using var stream = TestStream.Utf8(Lote);

        var total = XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery().Where(e => e.Valor).GreaterThan(5m).Sum(e => e.Valor);

        Assert.Equal(95.5m, total);
        Assert.False(stream.Disposed);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void TextReader_Elements_LeNaOrdemENaoFecha()
    {
        using var reader = new StringReader(Lote);

        var ids = XmlQuery.FromXml(reader).Elements<Evento>("evento").AsQuery().Select(e => e.Id).ToList();

        Assert.Equal(["A", "B", "C"], ids);
        Assert.Equal(-1, reader.Peek());   // lido até o fim e ainda aberto (Peek num StringReader fechado lança)
    }

    [Fact]
    public void Texto_PodeSerPercorridoMaisDeUmaVez()
    {
        var eventos = XmlQuery.FromXml(Lote).Elements<Evento>("evento").AsQuery();

        Assert.Equal(3, eventos.Count());
        Assert.Equal(100m, eventos.Sum(e => e.Valor));
    }

    [Fact]
    public void Stream_SegundaEnumeracao_LancaInvalidOperation()
    {
        using var stream = TestStream.Utf8(Lote);
        var eventos = XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery();
        Assert.Equal(3, eventos.Count());

        var erro = Assert.Throws<InvalidOperationException>(() => eventos.Count());

        Assert.Equal(
            "Esta fonte XML lê de um Stream ou TextReader, que só pode ser percorrido uma vez. Materialize o resultado antes de reutilizá-lo, por exemplo com .ToList().",
            erro.Message);
    }

    [Fact]
    public void TextReader_SegundaEnumeracao_LancaInvalidOperation()
    {
        using var reader = new StringReader(Lote);
        var eventos = XmlQuery.FromXml(reader).Elements("evento", r => r.GetAttribute("id")).AsQuery();
        _ = eventos.ToList();

        Assert.Throws<InvalidOperationException>(() => eventos.ToList());
    }

    [Fact]
    public void Stream_NadaELidoAntesDaEnumeracao()
    {
        using var stream = TestStream.Utf8(Lote);

        var consulta = XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery().Where(e => e.Valor).GreaterThan(0m);

        Assert.Equal(0, stream.Position);
        Assert.Equal(3, consulta.Count());
    }

    [Fact]
    public void Stream_Xml_LeUmaVezEGuarda()
    {
        using var stream = TestStream.Utf8(Lote);
        var fonte = XmlQuery.FromXml(stream);

        Assert.Equal(Lote, fonte.Xml);
        Assert.Same(fonte.Xml, fonte.Xml);
        Assert.False(stream.Disposed);
        Assert.Throws<InvalidOperationException>(() => fonte.Elements<Evento>("evento").AsQuery().Count());
    }

    [Fact]
    public void Stream_As_DesserializaODocumentoEPodeRepetir()
    {
        using var stream = TestStream.Utf8("<Pedido><Numero>7</Numero><Cliente>ACME</Cliente></Pedido>");
        var documento = XmlQuery.FromXml(stream).As<Pedido>();

        Assert.Equal(7, documento.Deserialize().Numero);
        Assert.Equal("ACME", documento.FromItem().Single().Cliente);
    }

    [Fact]
    public void Stream_DepoisDeElements_XmlLancaInvalidOperation()
    {
        using var stream = TestStream.Utf8(Lote);
        var fonte = XmlQuery.FromXml(stream);
        _ = fonte.Elements<Evento>("evento").AsQuery().Count();

        Assert.Throws<InvalidOperationException>(() => fonte.Xml);
    }

    [Fact]
    public void Namespace_NuloAceitaQualquer_VazioSoSemNamespace_OuOInformado()
    {
        const string xml = """
            <lote xmlns:b="urn:b">
              <evento id="1"><valor>1</valor></evento>
              <a:evento xmlns:a="urn:a" id="2"><a:valor>2</a:valor></a:evento>
              <b:evento id="3"><b:valor>3</b:valor></b:evento>
            </lote>
            """;

        Assert.Equal(["1", "2", "3"], XmlQuery.FromXml(xml).Elements("evento", r => r.GetAttribute("id")!).AsQuery().ToList());
        Assert.Equal(["1"], XmlQuery.FromXml(xml).Elements("evento", "", r => r.GetAttribute("id")!).AsQuery().ToList());
        Assert.Equal(["3"], XmlQuery.FromXml(xml).Elements("evento", "urn:b", r => r.GetAttribute("id")!).AsQuery().ToList());

        // O XmlSerializer usa o namespace do próprio elemento como raiz: o mesmo tipo lê os três.
        Assert.Equal(6m, XmlQuery.FromXml(xml).Elements<Evento>("evento").AsQuery().Sum(e => e.Valor));
        Assert.Equal(2m, XmlQuery.FromXml(xml).Elements<Evento>("evento", "urn:a").AsQuery().Single().Valor);
    }

    [Fact]
    public void NamespacePadraoHerdado_VaiJuntoNaCopiaDoElemento()
    {
        const string xml = "<lote xmlns=\"urn:x\"><evento id=\"1\"><valor>9</valor></evento></lote>";

        var copia = XmlQuery.FromXml(xml).Elements("evento", r => r.ReadOuterXml()).AsQuery().Single();

        Assert.Equal("<evento id=\"1\" xmlns=\"urn:x\"><valor>9</valor></evento>", copia);
        Assert.Equal(9m, XmlQuery.FromXml(xml).Elements<Evento>("evento", "urn:x").AsQuery().Single().Valor);
    }

    [Fact]
    public void AninhadoComOMesmoNome_FazParteDoDeFora()
    {
        const string xml = "<lote><evento id=\"fora\"><obs>a</obs><evento id=\"dentro\"/></evento><evento id=\"segundo\"/></lote>";

        var ids = XmlQuery.FromXml(xml).Elements("evento", r => XElement.Load(r)).AsQuery().Select(e => (string?)e.Attribute("id")).ToList();

        Assert.Equal(["fora", "segundo"], ids);
    }

    [Fact]
    public void ElementoVazio_ViraObjetoComValoresPadrao()
    {
        var eventos = XmlQuery.FromXml("<lote><evento/><evento id=\"x\"/></lote>").Elements<Evento>("evento").AsQuery().ToList();

        Assert.Equal(2, eventos.Count);
        Assert.Null(eventos[0].Id);
        Assert.Equal("x", eventos[1].Id);
        Assert.Equal(0m, eventos[1].Valor);
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void Bom_DefineACodificacao(string codificacao)
    {
        var encoding = Encoding.GetEncoding(codificacao);
        const string xml = "<lote><evento><obs>ação</obs></evento></lote>";
        var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(xml)).ToArray();

        using (var stream = new TestStream(bytes))
        {
            Assert.Equal("ação", XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery().Single().Obs);
        }

        using (var stream = new TestStream(bytes))
        {
            Assert.Equal(xml, XmlQuery.FromXml(stream).Xml);
        }
    }

    [Fact]
    public void DeclaracaoDeCodificacao_SemBom_ERespeitada()
    {
        var bytes = Encoding.Latin1.GetBytes("<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><lote><evento><obs>ação</obs></evento></lote>");
        using var stream = new TestStream(bytes);

        Assert.Equal("ação", XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery().Single().Obs);
    }

    [Fact]
    public void Cdata_EComentarios()
    {
        const string xml = "<lote><evento><!-- removido --><obs><![CDATA[<b>1 & 2</b>]]></obs></evento></lote>";

        Assert.Equal("<b>1 & 2</b>", XmlQuery.FromXml(xml).Elements<Evento>("evento").AsQuery().Single().Obs);
        var copia = XmlQuery.FromXml(xml).Elements("evento", r => r.ReadOuterXml()).AsQuery().Single();
        Assert.Equal("<evento><obs><![CDATA[<b>1 & 2</b>]]></obs></evento>", copia);
    }

    public static TheoryData<string, Func<string, XmlSource>> Entradas => new()
    {
        { "texto", xml => XmlQuery.FromXml(xml) },
        { "stream", xml => XmlQuery.FromXml(TestStream.Utf8(xml)) },
        { "textreader", xml => XmlQuery.FromXml(new StringReader(xml)) },
        { "texto com opções", xml => XmlQuery.FromXml(xml, new XmlSourceOptions()) },
        { "stream com opções", xml => XmlQuery.FromXml(TestStream.Utf8(xml), new XmlSourceOptions()) },
        { "textreader com opções", xml => XmlQuery.FromXml(new StringReader(xml), new XmlSourceOptions()) },
    };

    [Theory]
    [MemberData(nameof(Entradas))]
    public void DtdEXxe_SaoBloqueadosEmTodasAsEntradas(string entrada, Func<string, XmlSource> abrir)
    {
        ArgumentNullException.ThrowIfNull(abrir);
        foreach (var xml in new[] { Xxe, BilionDeRisadas })
        {
            var porElemento = Assert.Throws<FormatException>(() => abrir(xml).Elements<Evento>("evento").AsQuery().ToList());
            Assert.IsType<XmlException>(porElemento.InnerException);
            Assert.Contains("DTD", porElemento.InnerException!.Message, StringComparison.Ordinal);

            Assert.Throws<FormatException>(() => abrir(xml).Elements("evento", r => r.ReadOuterXml()).AsQuery().ToList());
            Assert.Throws<FormatException>(() => abrir(xml).As<Pedido>().Deserialize());
        }

        Assert.NotEmpty(entrada);
    }

    [Fact]
    public void XmlCortado_EntregaOsAnterioresEDepoisLancaFormatException()
    {
        const string xml = "<lote>\n<evento><valor>1</valor></evento>\n<evento><valor>2</valor></evento>\n<evento><valor>3";
        var lidos = 0m;
        using var stream = TestStream.Utf8(xml);

        var erro = Assert.Throws<FormatException>(() =>
        {
            foreach (var e in XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery())
            {
                lidos += e.Valor;
            }
        });

        Assert.Equal(3m, lidos);
        Assert.StartsWith("XML inválido na linha 4, coluna ", erro.Message, StringComparison.Ordinal);
        Assert.Contains(", depois de 2 elemento(s) <evento>: ", erro.Message, StringComparison.Ordinal);
        Assert.EndsWith(" Verifique se o documento está completo e não tem DTD.", erro.Message, StringComparison.Ordinal);
        Assert.IsType<XmlException>(erro.InnerException);
    }

    [Fact]
    public void TipoErrado_LancaFormatExceptionComNumeroLinhaEColuna()
    {
        const string xml = "<lote>\n  <evento><valor>1</valor></evento>\n  <evento><valor>dez</valor></evento>\n</lote>";

        var erro = Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml).Elements<Evento>("evento").AsQuery().ToList());

        Assert.StartsWith("Elemento <evento> nº 2 (linha 3, coluna 4): não foi possível converter em Evento: ", erro.Message, StringComparison.Ordinal);
        Assert.EndsWith(" Verifique o nome do elemento, o namespace e os tipos dos campos.", erro.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidOperationException>(erro.InnerException);
    }

    [Fact]
    public void DesserializadorProprio_ErrosDeConversaoViramFormatException()
    {
        const string xml = "<lote><n>1</n><n>x</n></lote>";

        var formato = Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml).Elements("n", r => int.Parse(r.ReadElementContentAsString(), System.Globalization.CultureInfo.InvariantCulture)).AsQuery().ToList());
        var xmlErro = Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml).Elements("n", r => r.ReadElementContentAsInt()).AsQuery().ToList());
        var operacao = Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml).Elements<int>("n", _ => throw new InvalidOperationException("recusado")).AsQuery().ToList());

        Assert.IsType<FormatException>(formato.InnerException);
        Assert.IsType<XmlException>(xmlErro.InnerException);
        Assert.StartsWith("Elemento <n> nº 2 (linha 1, coluna 16): não foi possível converter em Int32: ", xmlErro.Message, StringComparison.Ordinal);
        Assert.Equal("Elemento <n> nº 1 (linha 1, coluna 8): não foi possível converter em Int32: recusado Verifique o nome do elemento, o namespace e os tipos dos campos.", operacao.Message);
    }

    [Fact]
    public void DesserializadorProprio_OutrasExcecoesPassamDireto()
        => Assert.Throws<ArgumentException>(() => XmlQuery.FromXml("<l><n/></l>").Elements<int>("n", _ => throw new ArgumentException("bug")).AsQuery().ToList());

    [Fact]
    public void DesserializadorProprio_RecebeOLeitorNoElemento()
    {
        var nomes = XmlQuery.FromXml("<l><n a=\"1\">x</n></l>").Elements("n", r => $"{r.NodeType}:{r.LocalName}:{r.GetAttribute("a")}:{r.Depth}").AsQuery().Single();

        Assert.Equal("Element:n:1:0", nomes);
    }

    [Fact]
    public async Task Cancelamento_NoMeio_ParaALeituraENaoFechaOStream()
    {
        using var stream = TestStream.Utf8(Lote);
        using var cancelamento = new CancellationTokenSource();
        var lidos = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var e in XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery().ToAsyncEnumerable(cancelamento.Token).ConfigureAwait(true))
            {
                lidos++;
                if (lidos == 2)
                {
                    await cancelamento.CancelAsync().ConfigureAwait(true);
                }
            }
        }).ConfigureAwait(true);

        Assert.Equal(2, lidos);
        Assert.False(stream.Disposed);
    }

    [Fact]
    public void StreamQueFalhaNoMeio_PropagaIOExceptionDepoisDosElementosLidos()
    {
        var xml = "<lote>" + string.Concat(Enumerable.Range(1, 2000).Select(i => $"<evento id=\"{i}\"><valor>1</valor></evento>")) + "</lote>";
        using var stream = TestStream.Utf8(xml, failAt: xml.Length / 2);
        var lidos = 0;

        var erro = Assert.Throws<IOException>(() =>
        {
            foreach (var unused in XmlQuery.FromXml(stream).Elements<Evento>("evento").AsQuery())
            {
                lidos++;
            }
        });

        Assert.InRange(lidos, 1, 1999);
        Assert.StartsWith($"Falha de leitura no elemento <evento> nº {lidos + 1} (linha 1, coluna ", erro.Message, StringComparison.Ordinal);
        Assert.EndsWith("): disco removido", erro.Message, StringComparison.Ordinal);
        Assert.Equal("disco removido", erro.InnerException!.Message);
        Assert.False(stream.Disposed);
    }

    [Fact]
    public void Argumentos_SaoValidados()
    {
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml((TextReader)null!));
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml((string)null!, XmlSourceOptions.Default));
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml(Lote, null!));
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml(Stream.Null, null!));
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml(TextReader.Null, null!));

        var fonte = XmlQuery.FromXml(Lote);
        Assert.Throws<ArgumentNullException>(() => fonte.Elements<Evento>(null!));
        Assert.Throws<ArgumentException>(() => fonte.Elements<Evento>(""));
        Assert.Throws<ArgumentException>(() => fonte.Elements<Evento>("", "urn:a"));
        Assert.Throws<ArgumentException>(() => fonte.Elements("", r => 1));
        Assert.Throws<ArgumentNullException>(() => fonte.Elements("evento", (Func<XmlReader, int>)null!));
        Assert.Throws<ArgumentNullException>(() => fonte.Elements<int>("evento", "urn:a", null!));
    }

    [Fact]
    public void SemElementos_ConsultaVazia()
    {
        Assert.Empty(XmlQuery.FromXml("<lote/>").Elements<Evento>("evento").AsQuery().ToList());
        using var stream = TestStream.Utf8("<lote><outro/></lote>");
        Assert.Empty(XmlQuery.FromXml(stream).Elements("evento", r => 1).AsQuery().ToList());
    }

    [Fact]
    public void FromXmlString_ContinuaComOLimitePadraoDeDocumento()
        => Assert.Equal(50_000_000, XmlSourceOptions.Default.MaxCharactersPerElement);
}
