using System.Linq;
using MemQuery.Docs.Samples.ESocial.S1200;
using MemQuery.Xml;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>Os modelos gerados do XSD leem a massa XML.</summary>
public class SmokeTests
{
    /// <summary>S-1200 completo, com período anterior.</summary>
    [Fact]
    public void Xml_DeserializesS1200()
    {
        var doc = XmlQuery.FromXml(Massa.XmlS1200[4]).As<ESocialS1200>().Deserialize();
        Assert.Equal("95678901451", doc.EvtRemun.IdeTrabalhador.CpfTrab);
        var itens = doc.EvtRemun.DmDev[0].InfoPerApur!.IdeEstabLot[0].RemunPerApur[0].ItensRemun;
        Assert.Equal(7, itens.Count);
        Assert.Equal(9800.00m, itens[0].VrRubr);
        Assert.Equal(220m, itens[0].QtdRubr);
        Assert.Null(itens[0].FatorRubr);
        Assert.Equal("ID1973164820000002026110109000000005", doc.EvtRemun.Id);
        Assert.NotNull(doc.EvtRemun.DmDev[0].InfoPerAnt);
    }
}
