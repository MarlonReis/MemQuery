using System.Collections.ObjectModel;
using System.Xml.Serialization;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Evento de remuneração parecido com o S-1200 do eSocial, na forma que o <c>XmlSerializer</c> lê: um
/// <c>&lt;evento&gt;</c> com o período, o empregador, o trabalhador e os itens (rubricas).
/// </summary>
/// <remarks>Os dados são sintéticos (gerados com semente fixa) e só ASCII, para que bytes e caracteres coincidam.</remarks>
[XmlRoot("evento")]
public sealed class EventoRemuneracao
{
    /// <summary>Identificador do evento (atributo <c>id</c>).</summary>
    [XmlAttribute("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Período de apuração, no formato <c>AAAA-MM</c>.</summary>
    [XmlElement("perApur")]
    public string PerApur { get; set; } = string.Empty;

    /// <summary>Número de inscrição do empregador (8 dígitos, raiz do CNPJ).</summary>
    [XmlElement("nrInsc")]
    public string NrInsc { get; set; } = string.Empty;

    /// <summary>CPF do trabalhador (11 dígitos, sintético).</summary>
    [XmlElement("cpfTrab")]
    public string CpfTrab { get; set; } = string.Empty;

    /// <summary>Código da categoria do trabalhador.</summary>
    [XmlElement("codCateg")]
    public int CodCateg { get; set; }

    /// <summary>Itens de remuneração (uma rubrica cada).</summary>
    [XmlArray("itens")]
    [XmlArrayItem("item")]
    public Collection<ItemRemuneracao> Itens { get; } = [];
}

/// <summary>Um item de remuneração do <see cref="EventoRemuneracao"/>: a rubrica e o valor.</summary>
public sealed class ItemRemuneracao
{
    /// <summary>Código da rubrica.</summary>
    [XmlElement("codRubr")]
    public string CodRubr { get; set; } = string.Empty;

    /// <summary>Valor da rubrica.</summary>
    [XmlElement("vrRubr")]
    public decimal VrRubr { get; set; }
}

/// <summary>Arquivo com milhares de <c>&lt;evento&gt;</c> sob uma raiz <c>&lt;lote&gt;</c>.</summary>
[XmlRoot("lote")]
public sealed class LoteDeEventos
{
    /// <summary>Os eventos do lote, na ordem do arquivo.</summary>
    [XmlElement("evento")]
    public Collection<EventoRemuneracao> Eventos { get; } = [];
}

/// <summary>Uma rubrica de um evento, achatada numa linha: a forma usada no JSON Lines e no CSV.</summary>
/// <param name="Evento">Número sequencial do evento.</param>
/// <param name="PerApur">Período de apuração (<c>AAAA-MM</c>).</param>
/// <param name="NrInsc">Inscrição do empregador.</param>
/// <param name="CpfTrab">CPF do trabalhador.</param>
/// <param name="CodCateg">Categoria do trabalhador.</param>
/// <param name="CodRubr">Código da rubrica.</param>
/// <param name="VrRubr">Valor da rubrica.</param>
public sealed record RubricaS1200(long Evento, string PerApur, string NrInsc, string CpfTrab, int CodCateg, string CodRubr, decimal VrRubr);
