using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace MemQuery.Json.Tests.Volume;

/// <summary>Os testes de volume medem a memória do processo: rodam sozinhos, sem outras classes em paralelo.</summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ColecaoDeVolume
{
    public const string Nome = "Volume";
}

/// <summary>
/// Garantia do ADR 0032: com as opções padrão, um documento muito maior que os antigos limites por documento (50 MB e
/// 1.000.000 de itens) lê inteiro em streaming, e o heap não cresce com o tamanho do fluxo.
/// </summary>
[Collection(ColecaoDeVolume.Nome)]
[Trait("Categoria", "Volume")]
public sealed class JsonVolumeTests(ITestOutputHelper saida)
{
    private const long Limite = 64L * 1024 * 1024;
    private const int AmostraACada = 4096;
    private static readonly string Obs = new('x', 80);

    [Fact]
    public void JsonLines_DuzentosMb_ComMaisDeUmMilhaoDeLinhas()
    {
        using var fluxo = new RepeatingStream("", $"{{\"sensor\":\"{Obs}\",\"valor\":1}}\n", 2_000_000, "");
        Medir(fluxo, () => JsonQuery.FromJsonLines(fluxo).As(TestJsonContext.Default.Medida).AsEnumerable(), fluxo.Repetitions);
    }

    [Fact]
    public void Array_DuzentosMb_ComMaisDeUmMilhaoDeItens()
    {
        using var fluxo = new RepeatingStream("[", $"{{\"sensor\":\"{Obs}\",\"valor\":1}},", 2_000_000, "{\"sensor\":\"a\",\"valor\":1}]");
        Medir(fluxo, () => JsonQuery.FromJson(fluxo).As(TestJsonContext.Default.Medida).FromArray().AsEnumerable(), fluxo.Repetitions + 1);
    }

    private void Medir(RepeatingStream fluxo, Func<System.Collections.Generic.IEnumerable<Medida>> itens, long esperados)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heapInicial = GC.GetGCMemoryInfo().HeapSizeBytes;
        var picoDoHeap = 0L;
        long lidos = 0;

        foreach (var _ in itens())
        {
            if (++lidos % AmostraACada == 0)
            {
                picoDoHeap = Math.Max(picoDoHeap, GC.GetGCMemoryInfo().HeapSizeBytes);
            }
        }

        saida.WriteLine($"{fluxo.Length / 1e6:0} MB, {lidos} itens, heap inicial {heapInicial / 1e6:0.0} MB, pico {picoDoHeap / 1e6:0.0} MB");
        Assert.Equal(esperados, lidos);
        Assert.True(fluxo.Length > 3 * 50L * 1024 * 1024, $"fluxo de {fluxo.Length} bytes: precisa passar bem do antigo limite de 50 MB");
        Assert.True(GC.CollectionCount(0) > 0, "nenhuma coleta durante a leitura: a medida do heap não valeria");
        Assert.True(picoDoHeap - heapInicial < Limite, $"pico do heap {picoDoHeap / 1e6:0.0} MB (início {heapInicial / 1e6:0.0} MB), limite 64 MB");
    }
}
