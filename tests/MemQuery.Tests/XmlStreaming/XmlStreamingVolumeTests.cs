using System;
using System.Linq;
using MemQuery.Xml;
using Xunit;
using Xunit.Abstractions;

namespace MemQuery.Tests.XmlStreaming;

/// <summary>Os testes de volume medem a memória do processo: rodam sozinhos, sem outras classes em paralelo.</summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ColecaoDeVolume
{
    public const string Nome = "Volume";
}

/// <summary>
/// Garantia de memória da leitura por elemento (ADR 0031): 2 GB de XML gerados sob demanda, sem arquivo em disco,
/// lidos com <c>Elements&lt;Evento&gt;("evento")</c> e somados. O heap depois de cada coleta fica abaixo de 64 MB do
/// começo ao fim, enquanto a leitura aloca dezenas de GB ao todo: a memória não cresce com o tamanho do fluxo.
/// </summary>
[Collection(ColecaoDeVolume.Nome)]
[Trait("Categoria", "Volume")]
public sealed class XmlStreamingVolumeTests(ITestOutputHelper saida)
{
    private const long DoisGb = 2L * 1024 * 1024 * 1024;
    private const long Limite = 64L * 1024 * 1024;
    private const int AmostraACada = 4096;

    [Fact]
    public void DoisGb_SomadosComPicoAbaixoDe64Mb()
    {
        using var fluxo = new SyntheticXmlStream(DoisGb, obsCharacters: 3800);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapInicial = GC.GetGCMemoryInfo().HeapSizeBytes;
        var alocadoAntes = GC.GetTotalAllocatedBytes(precise: true);
        var picoDoHeap = 0L;
        long lidos = 0;

        var total = XmlQuery.FromXml(fluxo).Elements<Evento>("evento").AsQuery()
            .Select(e =>
            {
                if (++lidos % AmostraACada == 0)
                {
                    picoDoHeap = Math.Max(picoDoHeap, GC.GetGCMemoryInfo().HeapSizeBytes);
                }

                return e;
            })
            .Sum(e => e.Valor + e.Itens.Sum());

        var alocado = GC.GetTotalAllocatedBytes(precise: true) - alocadoAntes;
        saida.WriteLine($"{fluxo.Length / 1e9:0.00} GB, {lidos} elementos, {alocado / 1e9:0.0} GB alocados, heap inicial {heapInicial / 1e6:0.0} MB, pico do heap {picoDoHeap / 1e6:0.0} MB");

        Assert.Equal(fluxo.Elements, lidos);
        Assert.Equal(fluxo.Elements * 6.25m, total);
        Assert.True(fluxo.Length >= DoisGb, $"fluxo de {fluxo.Length} bytes");
        Assert.True(GC.CollectionCount(0) > 0, "nenhuma coleta durante a leitura: a medida do heap não valeria");
        Assert.True(alocado > DoisGb, $"alocou só {alocado} bytes: o fluxo não foi lido inteiro?");
        Assert.True(picoDoHeap - heapInicial < Limite, $"pico do heap {picoDoHeap / 1e6:0.0} MB (início {heapInicial / 1e6:0.0} MB), limite 64 MB");
    }
}
