using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using MemQuery.Xml.Internal;
using MemQuery.Tests.XmlStreaming;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.Tests.Mutation;

/// <summary>Limites exatos e mensagens da leitura por elemento (ADR 0031): o valor do limite passa, um a mais falha.</summary>
public class XmlStreamingEdgeCaseTests
{
    private const string Elemento = "<evento id=\"1\"><valor>2.5</valor></evento>";

    // O que o limite conta: nomes de elementos (evento, valor), nome e valor de atributos (id, 1) e texto (2.5).
    private const int Tamanho = 6 + 2 + 1 + 5 + 3;

    private static string Lote(int elementos) => "<lote>\n" + string.Concat(Enumerable.Repeat(Elemento + "\n", elementos)) + "</lote>";

    [Fact]
    public void MaxCharactersPerElement_ExatoPassa_UmAMenosFalha()
    {
        const int tamanho = Tamanho;

        var lidos = XmlQuery.FromXml(Lote(3), new XmlSourceOptions { MaxCharactersPerElement = tamanho }).Elements<Evento>("evento").AsQuery().Count();
        var erro = Assert.Throws<FormatException>(() =>
            XmlQuery.FromXml(Lote(3), new XmlSourceOptions { MaxCharactersPerElement = tamanho - 1 }).Elements<Evento>("evento").AsQuery().ToList());

        Assert.Equal(3, lidos);
        Assert.Equal(
            $"Elemento <evento> nº 1 (linha 2, coluna 2): passou do limite de {tamanho - 1} caracteres. Se o arquivo for confiável, aumente XmlSourceOptions.MaxCharactersPerElement.",
            erro.Message);
        Assert.Null(erro.InnerException);
    }

    [Fact]
    public void MaxCharactersPerElement_ValeParaCadaElemento_NaoParaOFluxo()
    {
        using var stream = TestStream.Utf8(Lote(1000));

        var total = XmlQuery.FromXml(stream, new XmlSourceOptions { MaxCharactersPerElement = Tamanho }).Elements<Evento>("evento").AsQuery().Sum(e => e.Valor);

        Assert.Equal(2500m, total);
    }

    [Fact]
    public void MaxCharactersPerElement_ElementoGrande_ParaAntesDoFim()
    {
        // O elemento tem 100 mil filhos (800 mil bytes); com limite de 100, a leitura para no nó que passa do limite, sem
        // ler o resto do fluxo. O limite é conferido a cada nó: um único nó de texto ou atributo é lido inteiro pelo
        // XmlReader antes da conferência (ADR 0031).
        var grande = "<lote><evento><itens>" + string.Concat(Enumerable.Repeat("<i>x</i>", 100_000)) + "</itens></evento></lote>";
        using var stream = TestStream.Utf8(grande);

        var erro = Assert.Throws<FormatException>(() =>
            XmlQuery.FromXml(stream, new XmlSourceOptions { MaxCharactersPerElement = 100 }).Elements<Evento>("evento").AsQuery().ToList());

        Assert.StartsWith("Elemento <evento> nº 1 (linha 1, coluna 8): passou do limite de 100 caracteres.", erro.Message, StringComparison.Ordinal);
        Assert.True(stream.Position < grande.Length, $"leu {stream.Position} de {grande.Length} bytes");
    }

    [Fact]
    public void MaxElements_ExatoPassa_UmAMaisFalha()
    {
        var tres = XmlQuery.FromXml(Lote(3), new XmlSourceOptions { MaxElements = 3 }).Elements<Evento>("evento").AsQuery().Count();
        var lidos = 0;
        var erro = Assert.Throws<FormatException>(() =>
        {
            foreach (var unused in XmlQuery.FromXml(Lote(3), new XmlSourceOptions { MaxElements = 2 }).Elements("evento", r => 1).AsQuery())
            {
                lidos++;
            }
        });

        Assert.Equal(3, tres);
        Assert.Equal(2, lidos);
        Assert.Equal(
            "Elemento <evento> nº 3 (linha 4, coluna 2): passou do limite de 2 elementos. Se o arquivo for confiável, aumente XmlSourceOptions.MaxElements.",
            erro.Message);
    }

    [Fact]
    public void MaxElements_Nulo_SemLimite()
        => Assert.Equal(5000, XmlQuery.FromXml(Lote(5000), new XmlSourceOptions { MaxElements = null }).Elements("evento", r => 1).AsQuery().Count());

    [Theory]
    [InlineData("stream")]
    [InlineData("textreader")]
    public void Xml_DeFluxo_ExatoPassa_UmAMenosFalha(string entrada)
    {
        var xml = Lote(500);   // maior que o bloco de leitura de 8192 caracteres

        using (var exato = Abrir(entrada, xml))
        {
            Assert.Equal(xml, XmlQuery.FromXml(exato, new XmlSourceOptions { MaxCharactersPerElement = xml.Length }).Xml);
        }

        using var maior = Abrir(entrada, xml);
        var erro = Assert.Throws<FormatException>(() => XmlQuery.FromXml(maior, new XmlSourceOptions { MaxCharactersPerElement = xml.Length - 1 }).Xml);

        Assert.Equal(
            $"O documento XML passou do limite de {xml.Length - 1} caracteres. Para arquivos grandes, leia um elemento por vez com Elements; se o documento for confiável, aumente XmlSourceOptions.MaxCharactersPerElement.",
            erro.Message);
    }

    [Fact]
    public void Xml_DeTexto_NaoTemLimite_OLimiteValeNaDesserializacao()
    {
        const string nota = "<Pedido><Numero>1</Numero></Pedido>";
        var opcoes = new XmlSourceOptions { MaxCharactersPerElement = nota.Length - 1 };

        Assert.Equal(nota, XmlQuery.FromXml(nota, opcoes).Xml);
        Assert.Throws<FormatException>(() => XmlQuery.FromXml(nota, opcoes).As<Pedido>().Deserialize());
        Assert.Equal(1, XmlQuery.FromXml(nota, opcoes with { MaxCharactersPerElement = nota.Length }).As<Pedido>().Deserialize().Numero);
    }

    [Fact]
    public void Opcoes_Padrao()
    {
        Assert.Equal(50_000_000, new XmlSourceOptions().MaxCharactersPerElement);
        Assert.Null(XmlSourceOptions.Default.MaxElements);
        Assert.Equal(new XmlSourceOptions(), XmlSourceOptions.Default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Opcoes_ValoresNaoPositivos_SaoRecusados(long valor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new XmlSourceOptions { MaxCharactersPerElement = valor });
        Assert.Throws<ArgumentOutOfRangeException>(() => new XmlSourceOptions { MaxElements = valor });
        Assert.Throws<ArgumentOutOfRangeException>(() => XmlSourceOptions.Default with { MaxElements = valor });
    }

    [Fact]
    public void Opcoes_UmEOMenorValorAceito()
    {
        var minimo = new XmlSourceOptions { MaxCharactersPerElement = 1, MaxElements = 1 };

        Assert.Equal(1, minimo.MaxCharactersPerElement);
        Assert.Equal(1, minimo.MaxElements);
    }

    [Fact]
    public void Limite_ContaTextoCdataEEspacosSignificativos()
    {
        // e (1) + space (5) + preserve (8) + " " (1) + ab (2) = 17
        const string xml = "<l><e xml:space=\"preserve\"> <![CDATA[ab]]></e></l>";

        Assert.Equal(" ab", XmlQuery.FromXml(xml, new XmlSourceOptions { MaxCharactersPerElement = 17 }).Elements("e", r => XElement.Load(r).Value).AsQuery().Single());
        Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml, new XmlSourceOptions { MaxCharactersPerElement = 16 }).Elements("e", r => XElement.Load(r).Value).AsQuery().Single());
    }

    [Fact]
    public void Limite_NaoContaEspacosEntreElementosNemInstrucoes()
    {
        const string xml = "<l><e>\n  <?pi dados?>\n  <f/>\n</e></l>";   // e (1) + f (1)

        Assert.Single(XmlQuery.FromXml(xml, new XmlSourceOptions { MaxCharactersPerElement = 2 }).Elements("e", r => 1).AsQuery().ToList());
        Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml, new XmlSourceOptions { MaxCharactersPerElement = 1 }).Elements("e", r => XElement.Load(r)).AsQuery().Count());
    }

    [Fact]
    public void Limite_FuncaoQueEngoleAExcecao_AindaFalha_EOLeitorParaDeLer()
    {
        var leuDepois = true;
        var erro = Assert.Throws<FormatException>(() => XmlQuery.FromXml("<l><e><a/><b/><c/></e></l>", new XmlSourceOptions { MaxCharactersPerElement = 2 })
            .Elements("e", r =>
            {
                try
                {
                    XElement.Load(r);
                }
                catch (XmlException)
                {
                    leuDepois = r.Read();
                }

                return 0;
            })
            .AsQuery().ToList());

        Assert.False(leuDepois);
        Assert.StartsWith("Elemento <e> nº 1 (linha 1, coluna 5): passou do limite de 2 caracteres.", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void XmlMalformado_LidoPelaFuncao_ViraErroDeXml()
    {
        var direto = Assert.Throws<FormatException>(() => XmlQuery.FromXml("<l><e><a></e></l>").Elements("e", r => XElement.Load(r)).AsQuery().ToList());
        var escondido = Assert.Throws<FormatException>(() => XmlQuery.FromXml("<l><e><a></e></l>").Elements<int>("e", r =>
        {
            try
            {
                XElement.Load(r);
            }
            catch (XmlException)
            {
            }

            throw new FormatException("sem a causa");
        }).AsQuery().ToList());

        Assert.StartsWith("XML inválido na linha 1, coluna ", direto.Message, StringComparison.Ordinal);
        Assert.Contains("depois de 0 elemento(s) <e>", direto.Message, StringComparison.Ordinal);
        Assert.StartsWith("Elemento <e> nº 1 (linha 1, coluna 5): não foi possível converter em Int32: sem a causa", escondido.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LeitorComLimite_RepassaTudoAoLeitorDeDentro()
    {
        const string xml = "<p:e xmlns:p=\"urn:p\" a=\"1\" p:b=\"2\"><f/>texto</p:e>";
        using var esperado = XmlReader.Create(new StringReader(xml));
        using var fonte = XmlReader.Create(new StringReader(xml));
        using var limitado = new XmlElementLimitReader(fonte, long.MaxValue);

        while (esperado.Read())
        {
            Assert.True(limitado.Read());
            Assert.Equal(
                (esperado.NodeType, esperado.LocalName, esperado.NamespaceURI, esperado.Prefix, esperado.Value, esperado.Depth, esperado.IsEmptyElement, esperado.AttributeCount, esperado.EOF, esperado.ReadState, esperado.BaseURI),
                (limitado.NodeType, limitado.LocalName, limitado.NamespaceURI, limitado.Prefix, limitado.Value, limitado.Depth, limitado.IsEmptyElement, limitado.AttributeCount, limitado.EOF, limitado.ReadState, limitado.BaseURI));
            if (esperado.NodeType == XmlNodeType.Element && esperado.LocalName == "e")
            {
                Assert.Equal(esperado.GetAttribute(0), limitado.GetAttribute(0));
                Assert.Equal("1", limitado.GetAttribute("a"));
                Assert.Equal("2", limitado.GetAttribute("b", "urn:p"));
                Assert.Equal("urn:p", limitado.LookupNamespace("p"));
                Assert.Same(fonte.NameTable, limitado.NameTable);
                Assert.True(limitado.MoveToAttribute("a"));
                Assert.Equal("a", limitado.LocalName);
                Assert.True(limitado.ReadAttributeValue());
                Assert.Equal(XmlNodeType.Text, limitado.NodeType);
                Assert.True(limitado.MoveToAttribute("b", "urn:p"));
                Assert.Equal("b", limitado.LocalName);
                Assert.True(limitado.MoveToFirstAttribute());
                Assert.Equal("p", limitado.LocalName);
                Assert.True(limitado.MoveToNextAttribute());
                Assert.Equal("a", limitado.LocalName);
                Assert.True(limitado.MoveToElement());
                Assert.Equal("e", limitado.LocalName);
                Assert.Throws<InvalidOperationException>(limitado.ResolveEntity);
            }
        }

        Assert.False(limitado.Read());
        Assert.False(limitado.Exceeded);
    }

    [Fact]
    public void LeitorComLimite_FecharFechaOLeitorDeDentro()
    {
        using var fonte = XmlReader.Create(new StringReader("<e/>"));
        var limitado = new XmlElementLimitReader(fonte, 10);

        limitado.Dispose();

        Assert.Equal(ReadState.Closed, fonte.ReadState);
    }

    [Fact]
    public void LeitorComLimite_ContaAteOLimiteEParaNoPrimeiroNoAcima()
    {
        using var fonte = XmlReader.Create(new StringReader("<e a=\"12\">xyz</e>"));   // e (1) + a (1) + 12 (2) = 4; xyz (3) = 7
        using var limitado = new XmlElementLimitReader(fonte, 6);

        Assert.True(limitado.Read());
        Assert.False(limitado.Exceeded);
        Assert.Equal(XmlNodeType.Element, limitado.NodeType);   // voltou ao elemento depois de contar os atributos
        var erro = Assert.Throws<XmlException>(() => limitado.Read());
        Assert.True(limitado.Exceeded);
        Assert.False(limitado.Read());
        Assert.Equal("O elemento passou do limite de caracteres (XmlSourceOptions.MaxCharactersPerElement).", erro.Message);
    }

    [Fact]
    public void Elements_FuncQueNaoLeOElemento_PulaOElementoInteiro()
    {
        // Sem fechar a subárvore, o leitor do fluxo ficaria na abertura do <e> externo e acharia o <e> aninhado.
        const string xml = "<l><e id=\"1\"><e id=\"2\"/></e><e id=\"3\"/></l>";

        var ids = XmlQuery.FromXml(xml).Elements("e", r => r.GetAttribute("id")).AsQuery().ToList();

        Assert.Equal(["1", "3"], ids);
    }

    [Fact]
    public void Elements_FuncQueEmbrulhaXmlException_UsaAExcecaoDaFuncNaMensagem()
    {
        const string xml = "<l><e><f></e></l>";

        var erro = Assert.Throws<FormatException>(() => XmlQuery.FromXml(xml).Elements("e", Embrulhar).AsQuery().ToList());

        Assert.Contains("depois de 0 elemento(s) <e>: embrulho", erro.Message, StringComparison.Ordinal);
    }

    private static int Embrulhar(XmlReader leitor)
    {
        try
        {
            while (leitor.Read())
            {
            }
        }
        catch (XmlException e)
        {
            throw new XmlException("embrulho", e);
        }

        return 0;
    }

    /// <summary>O XML como <see cref="TextReader"/>: direto ou por um <see cref="StreamReader"/> sobre bytes UTF-8.</summary>
    private static TextReader Abrir(string entrada, string xml) => entrada == "stream" ? new StreamReader(TestStream.Utf8(xml)) : new StringReader(xml);
}
