using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Comandos de linha de comando do benchmark de massa (ADR 0030), fora do BenchmarkDotNet:
/// <c>--massa-gerar [GB] [proporção de inválidos]</c> (padrão: 1 GB e as proporções de <see cref="MassaLinhaDeBase.Opcoes"/>) escreve os quatro formatos em <c>MEMQUERY_MASSA_DIR</c>, e
/// <c>--massa-medir &lt;formato&gt;</c> faz uma leitura única e imprime MB/s, alocação e pico de memória do processo, e
/// <c>--massa-medir XmlEmLote streaming</c> faz o mesmo com a leitura por elemento da entrega 2 (ADR 0031) e
/// <c>--massa-medir JsonLines padrao</c> com as opções padrão do JSON, limitadas por linha na entrega 3 (ADR 0032).
/// </summary>
public static class ComandosDeMassa
{
    /// <summary>Executa o comando, se <paramref name="args"/> tiver um.</summary>
    /// <param name="args">Argumentos do programa.</param>
    /// <returns>O código de saída, ou <see langword="null"/> quando nenhum comando de massa foi pedido.</returns>
    public static int? Executar(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var resto = args.SkipWhile(a => a is not ("--massa-gerar" or "--massa-medir")).ToArray();
        return resto switch
        {
            ["--massa-gerar", .. var p] => Gerar(p),
            ["--massa-medir", var formato] => Medir(Enum.Parse<FormatoGerado>(formato, ignoreCase: true), variante: null),
            ["--massa-medir", "XmlEmLote", "streaming"] => Medir(FormatoGerado.XmlEmLote, variante: "streaming"),
            ["--massa-medir", "JsonLines", "padrao"] => Medir(FormatoGerado.JsonLines, variante: "padrao"),
            _ => null,
        };
    }

    private static int Gerar(string[] parametros)
    {
        var gb = parametros.Length > 0 ? double.Parse(parametros[0], CultureInfo.InvariantCulture) : 1.0;
        foreach (var formato in GeradorDeArquivos.Formatos)
        {
            var padrao = MassaLinhaDeBase.Opcoes(formato) with { TotalGb = gb };
            var opcoes = parametros.Length > 1 ? padrao with { ProporcaoInvalidos = double.Parse(parametros[1], CultureInfo.InvariantCulture) } : padrao;
            var relogio = Stopwatch.StartNew();
            var r = new GeradorDeArquivos(opcoes).Gerar(formato);
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{r.Formato,-12} {r.Arquivos,9} arquivos {r.Bytes / 1e6,9:0.0} MB {r.Invalidos,6} inválidos {r.Eventos,10} eventos {r.Rubricas,11} rubricas  {relogio.Elapsed.TotalSeconds:0.0} s  {r.Pasta}"));
        }

        return 0;
    }

    private static int Medir(FormatoGerado formato, string? variante)
    {
        var pasta = new GeradorDeArquivos(MassaLinhaDeBase.Opcoes(formato)).Gerar(formato).Pasta;
        var alocadoAntes = GC.GetTotalAllocatedBytes(precise: true);
        var relogio = Stopwatch.StartNew();
        var rotulo = variante is null ? "" : $" ({variante})";
        var r = variante switch
        {
            "streaming" => LeitoresEmStreaming.XmlEmLote(pasta),
            "padrao" => LeitoresEmStreaming.JsonLinesComOpcoesPadrao(pasta),
            _ => LeitoresDeHoje.Ler(formato, pasta),
        };
        relogio.Stop();
        var alocado = GC.GetTotalAllocatedBytes(precise: true) - alocadoAntes;
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{formato}{rotulo}\t{r.Arquivos} arquivos\t{r.Falhas} falhas\t{r.Rubricas} rubricas\t{r.Bytes / 1e6:0.0} MB\t{relogio.Elapsed.TotalSeconds:0.00} s\t{r.Bytes / 1e6 / relogio.Elapsed.TotalSeconds:0.0} MB/s\t{alocado / 1e6:0.0} MB alocados\tpico {PicoDeMemoria.Bytes() / 1e6:0.0} MB"));
        return 0;
    }
}
