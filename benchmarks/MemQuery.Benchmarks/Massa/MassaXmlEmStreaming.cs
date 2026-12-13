using System;
using System.Globalization;
using System.IO;
using BenchmarkDotNet.Attributes;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// XML em lote (1 GB, 63 arquivos de 16 MB em média) lido de dois jeitos na mesma rodada: o de hoje
/// (<c>File.ReadAllText</c> e o lote inteiro desserializado, a linha de base do ADR 0030) e o streaming por elemento
/// da entrega 2 (ADR 0031). Mesmo job da linha de base (<c>ShortRun</c>) e pico de memória por processo em
/// <c>pico-memoria.txt</c>.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class MassaXmlEmStreaming
{
    private string _pasta = string.Empty;

    /// <summary>Gera os arquivos do XML em lote, se ainda não existem.</summary>
    [GlobalSetup]
    public void Setup() => _pasta = new GeradorDeArquivos(MassaLinhaDeBase.Opcoes(FormatoGerado.XmlEmLote)).Gerar(FormatoGerado.XmlEmLote).Pasta;

    /// <summary>Linha de base: o arquivo inteiro numa <c>string</c> e o lote inteiro em objetos.</summary>
    /// <returns>Rubricas acima de 1.000.</returns>
    [Benchmark(Baseline = true)]
    public long Hoje() => LeitoresDeHoje.XmlEmLote(_pasta).AcimaDeMil;

    /// <summary>Streaming: <c>FromXml(Stream).Elements&lt;EventoRemuneracao&gt;("evento")</c>.</summary>
    /// <returns>Rubricas acima de 1.000.</returns>
    [Benchmark]
    public long Streaming() => LeitoresEmStreaming.XmlEmLote(_pasta).AcimaDeMil;

    /// <summary>Registra o pico de memória do processo da linha de base.</summary>
    [GlobalCleanup(Target = nameof(Hoje))]
    public void CleanupHoje() => RegistrarPico(nameof(Hoje));

    /// <summary>Registra o pico de memória do processo do streaming.</summary>
    [GlobalCleanup(Target = nameof(Streaming))]
    public void CleanupStreaming() => RegistrarPico(nameof(Streaming));

    private static void RegistrarPico(string cenario)
    {
        var linha = string.Create(CultureInfo.InvariantCulture, $"XmlEmLote {cenario}\t{PicoDeMemoria.Bytes()}\n");
        File.AppendAllText(Path.Combine(MassaLinhaDeBase.PastaRaiz, "pico-memoria.txt"), linha);
        Console.WriteLine("// pico de memória: " + linha);
    }
}
