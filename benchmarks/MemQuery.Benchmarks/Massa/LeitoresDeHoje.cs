using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using MemQuery.Csv;
using MemQuery.Json;
using MemQuery.Xml;

namespace MemQuery.Benchmarks.Massa;

/// <summary>Contagens de uma leitura de linha de base.</summary>
/// <param name="Arquivos">Arquivos abertos.</param>
/// <param name="Falhas">Arquivos que lançaram erro de formato (contados e pulados, como o usuário faria hoje).</param>
/// <param name="Rubricas">Rubricas lidas (inclusive as entregues antes do erro, no JSON Lines e no CSV).</param>
/// <param name="AcimaDeMil">Rubricas com valor acima de 1.000.</param>
/// <param name="Bytes">Tamanho somado dos arquivos.</param>
public sealed record ResultadoDaLeitura(long Arquivos, long Falhas, long Rubricas, long AcimaDeMil, long Bytes);

/// <summary>
/// Leitura de uma pasta inteira com a API pública de hoje (antes do programa de processamento em massa, ADR 0030):
/// um arquivo por vez, sem paralelismo, com <c>FromCsv(Stream)</c>, <c>FromJsonLines(Stream)</c> e
/// <c>FromXml(string)</c>. Um arquivo com defeito lança exceção; o laço a captura, conta a falha e segue, que é o
/// que um usuário precisa escrever hoje para não perder o lote inteiro.
/// </summary>
public static class LeitoresDeHoje
{
    private const decimal Mil = 1000m;
    private static readonly JsonSourceOptions SemLimiteDeDocumento = new() { MaxBytes = long.MaxValue, MaxItems = long.MaxValue };

    /// <summary>CSV: <c>CsvQuery.FromCsv(Stream).As&lt;T&gt;()</c> em cada arquivo.</summary>
    /// <param name="pasta">Subpasta <c>csv</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura Csv(string pasta)
        => PorArquivo(pasta, "*.csv", (arquivo, c) =>
        {
            using var stream = Abrir(arquivo);
            Contar(CsvQuery.FromCsv(stream).As<RubricaS1200>(), r => r.VrRubr, c);
        });

    /// <summary>
    /// JSON Lines: <c>JsonQuery.FromJsonLines(Stream, opções).As(JsonTypeInfo)</c> em cada arquivo, com
    /// <see cref="JsonSourceOptions.MaxBytes"/> e <see cref="JsonSourceOptions.MaxItems"/> no máximo: com os padrões
    /// (50 MB e 1.000.000 de linhas por documento) os arquivos de 64 MB em média falham pelo limite, não pelo formato.
    /// </summary>
    /// <param name="pasta">Subpasta <c>jsonl</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura JsonLines(string pasta)
        => PorArquivo(pasta, "*.jsonl", (arquivo, c) =>
        {
            using var stream = Abrir(arquivo);
            Contar(JsonQuery.FromJsonLines(stream, SemLimiteDeDocumento).As(MassaJson.Default.RubricaS1200), r => r.VrRubr, c);
        });

    /// <summary>XML, um evento por arquivo: <c>File.ReadAllText</c> e <c>XmlQuery.FromXml(string).As&lt;T&gt;()</c>.</summary>
    /// <param name="pasta">Subpasta <c>xml-evento</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura XmlPorEvento(string pasta)
        => PorArquivo(pasta, "*.xml", (arquivo, c) =>
            Contar(XmlQuery.FromXml(File.ReadAllText(arquivo)).As<EventoRemuneracao>().FromItem().SelectMany(e => e.Itens), i => i.VrRubr, c));

    /// <summary>XML em lote: o arquivo inteiro numa <c>string</c> e um <c>LoteDeEventos</c> com todos os eventos.</summary>
    /// <param name="pasta">Subpasta <c>xml-lote</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura XmlEmLote(string pasta)
        => PorArquivo(pasta, "*.xml", (arquivo, c) =>
            Contar(XmlQuery.FromXml(File.ReadAllText(arquivo)).As<LoteDeEventos>().FromItem().SelectMany(l => l.Eventos).SelectMany(e => e.Itens), i => i.VrRubr, c));

    /// <summary>Lê a subpasta de um formato com o leitor de hoje correspondente.</summary>
    /// <param name="formato">Formato.</param>
    /// <param name="pasta">Subpasta do formato.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura Ler(FormatoGerado formato, string pasta) => formato switch
    {
        FormatoGerado.XmlPorEvento => XmlPorEvento(pasta),
        FormatoGerado.XmlEmLote => XmlEmLote(pasta),
        FormatoGerado.JsonLines => JsonLines(pasta),
        _ => Csv(pasta),
    };

    private static FileStream Abrir(string arquivo)
        => new(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 128 * 1024, FileOptions.SequentialScan);

    private static void Contar<T>(IEnumerable<T> linhas, Func<T, decimal> valor, Contagem c)
    {
        foreach (var linha in linhas)
        {
            c.Rubricas++;
            c.AcimaDeMil += valor(linha) > Mil ? 1 : 0;
        }
    }

    private static ResultadoDaLeitura PorArquivo(string pasta, string padrao, Action<string, Contagem> ler)
    {
        var c = new Contagem();
        foreach (var arquivo in Directory.EnumerateFiles(pasta, padrao, SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            c.Arquivos++;
            c.Bytes += new FileInfo(arquivo).Length;
            try
            {
                ler(arquivo, c);
            }
            catch (Exception e) when (e is MemQueryException or XmlException or InvalidOperationException or FormatException)
            {
                c.Falhas++;
            }
        }

        return new ResultadoDaLeitura(c.Arquivos, c.Falhas, c.Rubricas, c.AcimaDeMil, c.Bytes);
    }

    private sealed class Contagem
    {
        public long Arquivos { get; set; }

        public long Falhas { get; set; }

        public long Rubricas { get; set; }

        public long AcimaDeMil { get; set; }

        public long Bytes { get; set; }
    }
}
