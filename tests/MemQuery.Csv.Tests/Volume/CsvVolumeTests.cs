using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace MemQuery.Csv.Tests.Volume;

/// <summary>Os testes de volume medem a memória do processo: rodam sozinhos, sem outras classes em paralelo.</summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ColecaoDeVolume
{
    public const string Nome = "Volume";
}

/// <summary>
/// Garantia do ADR 0032: com as opções padrão, um CSV com mais registros que o antigo limite por documento
/// (10.000.000) lê inteiro em streaming, e o heap não cresce com o número de registros.
/// </summary>
[Collection(ColecaoDeVolume.Nome)]
[Trait("Categoria", "Volume")]
public sealed class CsvVolumeTests(ITestOutputHelper saida)
{
    private const long Limite = 64L * 1024 * 1024;
    private const int AmostraACada = 65_536;

    [Fact]
    public void MaisDeDezMilhoesDeRegistros_ComAsOpcoesPadrao()
    {
        using var fluxo = new RepeatingStream("loja,valor\n", "Centro,1\n", 10_000_001, "");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapInicial = GC.GetGCMemoryInfo().HeapSizeBytes;
        var picoDoHeap = 0L;
        long lidos = 0;

        foreach (var linha in CsvQuery.FromCsv(fluxo).AsRows().AsEnumerable())
        {
            if (++lidos % AmostraACada == 0)
            {
                picoDoHeap = Math.Max(picoDoHeap, GC.GetGCMemoryInfo().HeapSizeBytes);
            }
        }

        saida.WriteLine($"{fluxo.Length / 1e6:0} MB, {lidos} registros, heap inicial {heapInicial / 1e6:0.0} MB, pico {picoDoHeap / 1e6:0.0} MB");
        Assert.Equal(fluxo.Repetitions, lidos);
        Assert.True(GC.CollectionCount(0) > 0, "nenhuma coleta durante a leitura: a medida do heap não valeria");
        Assert.True(picoDoHeap - heapInicial < Limite, $"pico do heap {picoDoHeap / 1e6:0.0} MB (início {heapInicial / 1e6:0.0} MB), limite 64 MB");
    }
}
