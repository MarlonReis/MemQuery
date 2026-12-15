using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemQuery.Json;
using MemQuery.Xml;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Leitura com a API de streaming do XML (entrega 2, ADR 0031): <c>XmlQuery.FromXml(Stream)</c> e
/// <c>Elements&lt;EventoRemuneracao&gt;("evento")</c>, um elemento por vez. Mesmo laço de <see cref="LeitoresDeHoje"/>: um
/// arquivo por vez, numa thread, contando a falha e seguindo. Num lote cortado, os eventos anteriores ao erro já foram
/// entregues e contam.
/// </summary>
public static class LeitoresEmStreaming
{
    private const decimal Mil = 1000m;

    /// <summary>XML em lote: cada <c>&lt;evento&gt;</c> do arquivo vira uma linha, sem carregar o lote inteiro.</summary>
    /// <param name="pasta">Subpasta <c>xml-lote</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura XmlEmLote(string pasta)
    {
        long arquivos = 0, falhas = 0, rubricas = 0, acimaDeMil = 0, bytes = 0;
        foreach (var arquivo in Directory.EnumerateFiles(pasta, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            arquivos++;
            bytes += new FileInfo(arquivo).Length;
            using var stream = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 128 * 1024, FileOptions.SequentialScan);
            try
            {
                foreach (var item in XmlQuery.FromXml(stream).Elements<EventoRemuneracao>("evento").AsQuery().SelectMany(e => e.Itens))
                {
                    rubricas++;
                    acimaDeMil += item.VrRubr > Mil ? 1 : 0;
                }
            }
            catch (FormatException)
            {
                falhas++;
            }
        }

        return new ResultadoDaLeitura(arquivos, falhas, rubricas, acimaDeMil, bytes);
    }

    /// <summary>
    /// JSON Lines com <see cref="JsonSourceOptions.Default"/> (entrega 3, ADR 0032): os limites valem por linha, então
    /// os arquivos de 64 MB em média leem sem subir nenhum limite, e só os arquivos com defeito de formato falham.
    /// </summary>
    /// <param name="pasta">Subpasta <c>jsonl</c>.</param>
    /// <returns>As contagens.</returns>
    public static ResultadoDaLeitura JsonLinesComOpcoesPadrao(string pasta)
    {
        long arquivos = 0, falhas = 0, rubricas = 0, acimaDeMil = 0, bytes = 0;
        foreach (var arquivo in Directory.EnumerateFiles(pasta, "*.jsonl", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            arquivos++;
            bytes += new FileInfo(arquivo).Length;
            using var stream = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 128 * 1024, FileOptions.SequentialScan);
            try
            {
                foreach (var rubrica in JsonQuery.FromJsonLines(stream).As(MassaJson.Default.RubricaS1200))
                {
                    rubricas++;
                    acimaDeMil += rubrica.VrRubr > Mil ? 1 : 0;
                }
            }
            catch (JsonDeserializationException)
            {
                falhas++;
            }
        }

        return new ResultadoDaLeitura(arquivos, falhas, rubricas, acimaDeMil, bytes);
    }
}
