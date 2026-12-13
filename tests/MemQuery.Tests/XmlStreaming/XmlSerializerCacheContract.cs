using System;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Serialization;
using MemQuery.Xml.Internal;
using Xunit;

namespace MemQuery.Tests.XmlStreaming;

/// <summary>
/// Suíte de contrato de <see cref="IXmlSerializerCache"/>: toda implementação devolve o mesmo serializador para o mesmo
/// tipo e raiz, um diferente para outra raiz, é segura entre threads e entrega um serializador que funciona.
/// </summary>
public abstract class XmlSerializerCacheContract
{
    private protected abstract IXmlSerializerCache Create();

    [Fact]
    public void MesmoTipoERaiz_MesmoSerializador()
    {
        var cache = Create();

        Assert.Same(cache.Get(typeof(Evento), null), cache.Get(typeof(Evento), null));
        Assert.Same(cache.Get(typeof(Evento), new XmlRootAttribute("evento")), cache.Get(typeof(Evento), new XmlRootAttribute("evento")));
        Assert.Same(
            cache.Get(typeof(Evento), new XmlRootAttribute("evento") { Namespace = "urn:a" }),
            cache.Get(typeof(Evento), new XmlRootAttribute("evento") { Namespace = "urn:a" }));
    }

    [Fact]
    public void OutroTipoNomeOuNamespace_OutroSerializador()
    {
        var cache = Create();
        var padrao = cache.Get(typeof(Evento), new XmlRootAttribute("evento"));

        Assert.NotSame(padrao, cache.Get(typeof(Evento), null));
        Assert.NotSame(padrao, cache.Get(typeof(Evento), new XmlRootAttribute("outro")));
        Assert.NotSame(padrao, cache.Get(typeof(Evento), new XmlRootAttribute("evento") { Namespace = "urn:a" }));
        Assert.NotSame(cache.Get(typeof(Evento), null), cache.Get(typeof(Pedido), null));
    }

    [Fact]
    public void RaizInformada_ValeNaDesserializacao()
    {
        var cache = Create();
        using var texto = new System.IO.StringReader("<x xmlns=\"urn:a\"><valor>3</valor></x>");
        using var leitor = System.Xml.XmlReader.Create(texto, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null });

        var evento = (Evento)cache.Get(typeof(Evento), new XmlRootAttribute("x") { Namespace = "urn:a" }).Deserialize(leitor)!;

        Assert.Equal(3m, evento.Valor);
    }

    [Fact]
    public async Task ChamadasConcorrentes_RecebemOMesmoSerializador()
    {
        var cache = Create();
        using var largada = new System.Threading.Barrier(8);

        var serializadores = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(
            () =>
            {
                largada.SignalAndWait();
                return cache.Get(typeof(Evento), new XmlRootAttribute("concorrente"));
            },
            System.Threading.CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default))).ConfigureAwait(true);

        Assert.Single(serializadores.Distinct());
    }
}

/// <summary>A implementação do pacote passa no contrato.</summary>
public sealed class XmlSerializerCacheTests : XmlSerializerCacheContract
{
    private protected override IXmlSerializerCache Create() => new XmlSerializerCache();
}
