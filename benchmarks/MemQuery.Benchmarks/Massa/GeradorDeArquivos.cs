using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Escreve N GB de eventos parecidos com o S-1200 em XML (um arquivo por evento ou lotes com milhares de
/// <c>&lt;evento&gt;</c>), JSON Lines e CSV, com semente fixa: a mesma <see cref="OpcoesDoGerador"/> gera os mesmos
/// bytes. Uma fração dos arquivos sai com defeito proposital (XML sem a tag de fechamento, linha JSON cortada, valor
/// não numérico no CSV), para medir o custo de tratar falhas por arquivo.
/// </summary>
/// <remarks>
/// Cada formato vai para uma subpasta com um <c>_resumo.txt</c>. Se o resumo já existe com a mesma assinatura, a
/// geração é pulada; senão a subpasta é apagada e escrita de novo. Use sempre uma pasta temporária fora do repositório.
/// </remarks>
/// <param name="opcoes">Parâmetros da geração.</param>
public sealed class GeradorDeArquivos(OpcoesDoGerador opcoes)
{
    private const string NomeDoResumo = "_resumo.txt";
    private const string CabecalhoCsv = "Evento,PerApur,NrInsc,CpfTrab,CodCateg,CodRubr,VrRubr\n";
    private static readonly int[] Categorias = [101, 102, 103, 301, 701, 711];
    private static readonly Encoding Utf8SemBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Subpasta de cada formato.</summary>
    /// <param name="formato">Formato.</param>
    /// <returns>Nome da subpasta.</returns>
    public static string Subpasta(FormatoGerado formato) => formato switch
    {
        FormatoGerado.XmlPorEvento => "xml-evento",
        FormatoGerado.XmlEmLote => "xml-lote",
        FormatoGerado.JsonLines => "jsonl",
        _ => "csv",
    };

    /// <summary>Gera (ou reaproveita, se a assinatura bate) os arquivos de um formato.</summary>
    /// <param name="formato">Formato a gerar.</param>
    /// <returns>O resumo do que está na subpasta.</returns>
    public ResumoDaGeracao Gerar(FormatoGerado formato)
    {
        opcoes.Validar();
        var pasta = Path.Combine(opcoes.Pasta, Subpasta(formato));
        var resumo = Path.Combine(pasta, NomeDoResumo);
        var assinatura = opcoes.Assinatura(formato);
        if (File.Exists(resumo) && LerResumo(resumo, assinatura, formato, pasta) is { } pronto)
        {
            return pronto;
        }

        if (Directory.Exists(pasta))
        {
            Directory.Delete(pasta, recursive: true);
        }

        Directory.CreateDirectory(pasta);
        var sorteio = new Sorteio(opcoes.Semente * 31 + (ulong)formato + 1);
        var contagem = new Contagem();
        var texto = new StringBuilder();
        while (contagem.Bytes < opcoes.TotalBytes)
        {
            EscreverArquivo(formato, pasta, sorteio, contagem, texto);
        }

        var feito = new ResumoDaGeracao(formato, pasta, contagem.Arquivos, contagem.Bytes, contagem.Invalidos, contagem.Eventos, contagem.Rubricas);
        File.WriteAllLines(resumo, [assinatura, .. Numeros(feito).Select(n => n.ToString(CultureInfo.InvariantCulture))]);
        return feito;
    }

    private static long[] Numeros(ResumoDaGeracao r) => [r.Arquivos, r.Bytes, r.Invalidos, r.Eventos, r.Rubricas];

    private static ResumoDaGeracao? LerResumo(string arquivo, string assinatura, FormatoGerado formato, string pasta)
    {
        var linhas = File.ReadAllLines(arquivo);
        if (linhas.Length != 6 || linhas[0] != assinatura)
        {
            return null;
        }

        var n = linhas.Skip(1).Select(l => long.Parse(l, CultureInfo.InvariantCulture)).ToArray();
        return new ResumoDaGeracao(formato, pasta, n[0], n[1], n[2], n[3], n[4]);
    }

    private void EscreverArquivo(FormatoGerado formato, string pasta, Sorteio sorteio, Contagem contagem, StringBuilder texto)
    {
        var alvo = (long)(opcoes.TamanhoMedio * (0.5 + sorteio.Fracao()));
        var invalido = sorteio.Fracao() < opcoes.ProporcaoInvalidos;
        texto.Clear();
        switch (formato)
        {
            case FormatoGerado.XmlPorEvento:
                XmlPorEvento(texto, alvo, invalido, sorteio, contagem);
                break;
            case FormatoGerado.XmlEmLote:
                XmlEmLote(texto, alvo, invalido, sorteio, contagem);
                break;
            case FormatoGerado.JsonLines:
                JsonLines(texto, alvo, invalido, sorteio, contagem);
                break;
            default:
                Csv(texto, alvo, invalido, sorteio, contagem);
                break;
        }

        var caminho = Caminho(formato, pasta, contagem.Arquivos);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        using (var escritor = new StreamWriter(caminho, append: false, Utf8SemBom, bufferSize: 1 << 20))
        {
            foreach (var pedaco in texto.GetChunks())
            {
                escritor.Write(pedaco.Span);
            }
        }

        contagem.Arquivos++;
        contagem.Bytes += texto.Length;   // só ASCII: um caractere é um byte
        contagem.Invalidos += invalido ? 1 : 0;
    }

    private static string Caminho(FormatoGerado formato, string pasta, long indice)
    {
        var numero = indice.ToString("D9", CultureInfo.InvariantCulture);
        return formato switch
        {
            FormatoGerado.XmlPorEvento => Path.Combine(pasta, (indice / 1000).ToString("D5", CultureInfo.InvariantCulture), $"evento-{numero}.xml"),
            FormatoGerado.XmlEmLote => Path.Combine(pasta, $"lote-{numero}.xml"),
            FormatoGerado.JsonLines => Path.Combine(pasta, $"parte-{numero}.jsonl"),
            _ => Path.Combine(pasta, $"parte-{numero}.csv"),
        };
    }

    private static void XmlPorEvento(StringBuilder t, long alvo, bool invalido, Sorteio s, Contagem c)
    {
        t.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n");
        var evento = NovoEvento(s, c);
        AbrirEventoXml(t, evento);
        do
        {
            ItemXml(t, NovaRubrica(s), c);
        }
        while (t.Length < alvo - 30);

        t.Append("  </itens>\n");
        t.Append(invalido ? string.Empty : "</evento>\n");
    }

    private static void XmlEmLote(StringBuilder t, long alvo, bool invalido, Sorteio s, Contagem c)
    {
        t.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<lote>\n");
        do
        {
            var evento = NovoEvento(s, c);
            AbrirEventoXml(t, evento);
            for (var i = 1 + s.Abaixo(20); i > 0; i--)
            {
                ItemXml(t, NovaRubrica(s), c);
            }

            t.Append("  </itens>\n</evento>\n");
        }
        while (t.Length < alvo);

        t.Append(invalido ? string.Empty : "</lote>\n");
    }

    private static void JsonLines(StringBuilder t, long alvo, bool invalido, Sorteio s, Contagem c)
    {
        var defeitoEm = invalido ? alvo / 2 : long.MaxValue;
        do
        {
            var evento = NovoEvento(s, c);
            for (var i = 1 + s.Abaixo(20); i > 0; i--)
            {
                var (rubrica, valor) = NovaRubrica(s);
                c.Rubricas++;
                if (t.Length >= defeitoEm)
                {
                    t.Append(CultureInfo.InvariantCulture, $"{{\"Evento\":{evento.Numero},\"PerApur\":\"20\n");
                    defeitoEm = long.MaxValue;
                    continue;
                }

                t.Append(CultureInfo.InvariantCulture, $"{{\"Evento\":{evento.Numero},\"PerApur\":\"{evento.PerApur}\",\"NrInsc\":\"{evento.NrInsc}\",\"CpfTrab\":\"{evento.CpfTrab}\",\"CodCateg\":{evento.CodCateg},\"CodRubr\":\"{rubrica}\",\"VrRubr\":{valor:0.00}}}\n");
            }
        }
        while (t.Length < alvo);
    }

    private static void Csv(StringBuilder t, long alvo, bool invalido, Sorteio s, Contagem c)
    {
        var defeitoEm = invalido ? alvo / 2 : long.MaxValue;
        t.Append(CabecalhoCsv);
        do
        {
            var evento = NovoEvento(s, c);
            for (var i = 1 + s.Abaixo(20); i > 0; i--)
            {
                var (rubrica, valor) = NovaRubrica(s);
                c.Rubricas++;
                var vr = t.Length >= defeitoEm ? "x1x" : valor.ToString("0.00", CultureInfo.InvariantCulture);
                defeitoEm = t.Length >= defeitoEm ? long.MaxValue : defeitoEm;
                t.Append(CultureInfo.InvariantCulture, $"{evento.Numero},{evento.PerApur},{evento.NrInsc},{evento.CpfTrab},{evento.CodCateg},{rubrica},{vr}\n");
            }
        }
        while (t.Length < alvo);
    }

    private static void AbrirEventoXml(StringBuilder t, Evento e)
        => t.Append(CultureInfo.InvariantCulture, $"<evento id=\"ID{e.Numero:D18}\">\n  <perApur>{e.PerApur}</perApur>\n  <nrInsc>{e.NrInsc}</nrInsc>\n  <cpfTrab>{e.CpfTrab}</cpfTrab>\n  <codCateg>{e.CodCateg}</codCateg>\n  <itens>\n");

    private static void ItemXml(StringBuilder t, (string Rubrica, decimal Valor) item, Contagem c)
    {
        c.Rubricas++;
        t.Append(CultureInfo.InvariantCulture, $"    <item><codRubr>{item.Rubrica}</codRubr><vrRubr>{item.Valor:0.00}</vrRubr></item>\n");
    }

    private static Evento NovoEvento(Sorteio s, Contagem c)
    {
        var numero = ++c.Eventos;
        var mes = s.Abaixo(72);
        return new Evento(
            numero,
            string.Create(CultureInfo.InvariantCulture, $"{2020 + (mes / 12)}-{1 + (mes % 12):D2}"),
            (10_000_000 + (s.Abaixo(500) * 137)).ToString(CultureInfo.InvariantCulture),
            (10_000_000_000 + s.Abaixo(89_999_999_999)).ToString(CultureInfo.InvariantCulture),
            Categorias[s.Abaixo(Categorias.Length)]);
    }

    private static (string Rubrica, decimal Valor) NovaRubrica(Sorteio s)
        => (string.Create(CultureInfo.InvariantCulture, $"R{s.Abaixo(300):D4}"), s.Abaixo(1_000_000) / 100m);

    private sealed record Evento(long Numero, string PerApur, string NrInsc, string CpfTrab, int CodCateg);

    private sealed class Contagem
    {
        public long Arquivos { get; set; }

        public long Bytes { get; set; }

        public long Invalidos { get; set; }

        public long Eventos { get; set; }

        public long Rubricas { get; set; }
    }

    /// <summary>Todos os formatos, na ordem em que o comando <c>--massa-gerar</c> os escreve.</summary>
    public static IReadOnlyList<FormatoGerado> Formatos { get; } = Enum.GetValues<FormatoGerado>();
}
