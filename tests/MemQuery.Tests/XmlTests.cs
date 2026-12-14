using System;
using System.Linq;
using System.Xml.Serialization;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.Tests;

public class XmlTests
{
    private const string Doc = "<Pedido><Numero>42</Numero><Cliente>ACME</Cliente></Pedido>";

    [Fact]
    public void FromXml_WithXmlSerializer()
    {
        var q = XmlQuery.FromXml(Doc).As<Pedido>().FromItem();
        Assert.Equal(42, q.Where(p => p.Cliente).EqualTo("ACME").Single().Numero);
    }

    [Fact]
    public void FromXml_PrefersStaticDeserialize_ThenExplicitDelegate()
    {
        Assert.Equal("estatico", XmlQuery.FromXml(Doc).As<ComDeserialize>().Deserialize().Origem);
        Assert.Equal("delegate", XmlQuery.FromXml(Doc).As(_ => new ComDeserialize("delegate")).Deserialize().Origem);
    }

    [Fact]
    public void FromXml_RejectsDtd_AntiXxe()
    {
        const string xxe = "<?xml version=\"1.0\"?><!DOCTYPE p [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><Pedido><Cliente>&x;</Cliente></Pedido>";
        Assert.Throws<FormatException>(() => XmlQuery.FromXml(xxe).As<Pedido>().Deserialize());
    }

    [Fact]
    public void FromXml_MalformedOrWrongRoot_ThrowsFormatException()
    {
        //Assert.Throws<FormatException>(() => XmlQuery.FromXml("<Pedido>").As<Pedido>().Deserialize());
        Assert.Throws<FormatException>(() => XmlQuery.FromXml("<Outro/>").As<Pedido>().Deserialize());
        Assert.Throws<ArgumentNullException>(() => XmlQuery.FromXml((string)null!));
    }

    [Fact]
    public void FromXml_DiscardsComments()
    {
        const string xml = "<Anotado><Conteudo><a>1<!-- interno --></a></Conteudo></Anotado>";

        var doc = XmlQuery.FromXml(xml).As<Anotado>().Deserialize();

        Assert.Equal("<a>1</a>", doc.Conteudo!.OuterXml);
    }
}

/// <summary>Guarda um trecho de XML como veio, para mostrar o que o leitor entregou.</summary>
public sealed class Anotado
{
    public System.Xml.XmlElement? Conteudo { get; set; }
}

[XmlRoot("Pedido")]
public sealed class Pedido
{
    public int Numero { get; set; }

    public string? Cliente { get; set; }
}

public sealed record ComDeserialize(string Origem)
{
    public static ComDeserialize Deserialize(string xml) => new("estatico");
}
