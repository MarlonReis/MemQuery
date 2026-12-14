using System;
using System.Globalization;
using System.IO;
using BenchmarkDotNet.Attributes;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Linha de base do programa de processamento em massa (ADR 0030): ler 1 GB gerado de cada formato com o código de
/// hoje. Não há par nem orçamento em <c>budget.json</c>: é a referência contra a qual as entregas seguintes medem.
/// </summary>
/// <remarks>
/// Os arquivos ficam em <c>MEMQUERY_MASSA_DIR</c> (padrão: <c>memquery-massa</c> na pasta temporária) e são gerados na
/// primeira execução. Cada operação lê o formato inteiro e leva segundos, por isso o job é o <c>ShortRun</c> (1
/// processo, 3 aquecimentos, 3 medições). O pico de memória de cada cenário (um processo por cenário) vai para
/// <c>pico-memoria.txt</c> na mesma pasta.
/// </remarks>
[MemoryDiagnoser]
[ShortRunJob]
public class MassaLinhaDeBase
{
    /// <summary>Variável de ambiente com a pasta dos arquivos gerados.</summary>
    public const string VariavelDaPasta = "MEMQUERY_MASSA_DIR";

    private string _pasta = string.Empty;

    /// <summary>Formato lido.</summary>
    [ParamsAllValues]
    public FormatoGerado Formato { get; set; }

    /// <summary>Pasta raiz dos arquivos gerados.</summary>
    public static string PastaRaiz => Environment.GetEnvironmentVariable(VariavelDaPasta) is { Length: > 0 } pasta
        ? pasta
        : Path.Combine(Path.GetTempPath(), "memquery-massa");

    /// <summary>
    /// Opções de 1 GB de cada formato usadas pela linha de base: eventos de 4 KB com 1% de arquivos inválidos, lotes
    /// XML de 16 MB e partes de JSON Lines e CSV de 64 MB com 10% (com poucos arquivos grandes, 1% daria zero).
    /// </summary>
    /// <param name="formato">Formato.</param>
    /// <returns>As opções.</returns>
    public static OpcoesDoGerador Opcoes(FormatoGerado formato) => new(
        PastaRaiz,
        TotalGb: 1,
        TamanhoMedio: formato switch
        {
            FormatoGerado.XmlPorEvento => 4 * 1024,
            FormatoGerado.XmlEmLote => 16 * 1024 * 1024,
            _ => 64 * 1024 * 1024,
        },
        ProporcaoInvalidos: formato == FormatoGerado.XmlPorEvento ? 0.01 : 0.1);

    /// <summary>Gera os arquivos do formato, se ainda não existem.</summary>
    [GlobalSetup]
    public void Setup() => _pasta = new GeradorDeArquivos(Opcoes(Formato)).Gerar(Formato).Pasta;

    /// <summary>Lê todos os arquivos do formato com o leitor de hoje.</summary>
    /// <returns>Rubricas acima de 1.000 (para o resultado não ser descartado).</returns>
    [Benchmark]
    public long Ler() => LeitoresDeHoje.Ler(Formato, _pasta).AcimaDeMil;

    /// <summary>Registra o pico de memória do processo deste cenário.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        var linha = string.Create(CultureInfo.InvariantCulture, $"{Formato}\t{PicoDeMemoria.Bytes()}\n");
        File.AppendAllText(Path.Combine(PastaRaiz, "pico-memoria.txt"), linha);
        Console.WriteLine("// pico de memória: " + linha);
    }
}
