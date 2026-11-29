using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MemQuery.Docs.Samples;

/// <summary>
/// Massa de dados fictícia dos exemplos: os arquivos de <c>samples/MemQuery.Docs.Samples/Data</c>, embutidos no
/// assembly. Gerada por <c>samples/tools/gerar_massa.py</c>; CPFs e CNPJs têm dígitos verificadores válidos e não
/// pertencem a pessoas ou empresas reais.
/// </summary>
/// <example>
/// <code>
/// var primeiroS1010 = MemQuery.Docs.Samples.Massa.XmlS1010[0];   // &lt;eSocial xmlns="...evtTabRubrica/v_S_01_03_00"&gt;...
/// </code>
/// </example>
public static class Massa
{
    /// <summary>CNPJ raiz (8 dígitos) do empregador fictício, como vai em <c>ideEmpregador/nrInsc</c>.</summary>
    public const string CnpjRaiz = "97316482";

    /// <summary>Competência (período de apuração) da massa.</summary>
    public const string Competencia = "2026-10";

    /// <summary>Os 15 eventos S-1010 em XML (14 inclusões e 1 alteração), um documento por evento.</summary>
    public static IReadOnlyList<string> XmlS1010 => Arquivos("xml/S1010-");

    /// <summary>Os 6 eventos S-1200 em XML, um por trabalhador.</summary>
    public static IReadOnlyList<string> XmlS1200 => Arquivos("xml/S1200-");

    /// <summary>Os 5 eventos S-1210 em XML (um trabalhador ficou sem pagamento).</summary>
    public static IReadOnlyList<string> XmlS1210 => Arquivos("xml/S1210-");

    /// <summary>Os eventos S-1010 num array JSON.</summary>
    public static string JsonS1010 => Texto("json/S1010.json");

    /// <summary>Os eventos S-1200 em JSON Lines (NDJSON), um evento por linha.</summary>
    public static string NdjsonS1200 => Texto("json/S1200.ndjson");

    /// <summary>Os eventos S-1210 dentro de um envelope <c>{ "empresa", "competencia", "eventos": [...] }</c>.</summary>
    public static string JsonS1210 => Texto("json/S1210.json");

    /// <summary>A tabela de rubricas em CSV no padrão brasileiro (<c>;</c> e vírgula decimal).</summary>
    public static string CsvRubricas => Texto("csv/rubricas.csv");

    /// <summary>Os itens de remuneração do S-1200 achatados, uma linha por <c>itensRemun</c>, em CSV RFC 4180.</summary>
    public static string CsvRemuneracao => Texto("csv/remuneracao.csv");

    /// <summary>Os pagamentos do S-1210 achatados, uma linha por <c>infoPgto</c>, em CSV pt-BR.</summary>
    public static string CsvPagamentos => Texto("csv/pagamentos.csv");

    /// <summary>Cadastro auxiliar de trabalhadores (nome e lotação). Não é um evento eSocial: o nome vem do S-2200.</summary>
    public static string CsvTrabalhadores => Texto("csv/trabalhadores.csv");

    /// <summary>Lê um arquivo da massa pelo caminho relativo a <c>Data/</c>.</summary>
    /// <param name="caminho">Por exemplo, <c>json/S1010.json</c>.</param>
    /// <returns>O conteúdo em UTF-8.</returns>
    /// <exception cref="FileNotFoundException">Quando o arquivo não existe na massa.</exception>
    public static string Texto(string caminho)
    {
        using var stream = Recurso("Data/" + caminho)
            ?? throw new FileNotFoundException("Arquivo inexistente na massa de dados.", caminho);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Lê um esquema XSD do leiaute S-1.3 embutido (por exemplo, <c>evtRemun.xsd</c>).</summary>
    /// <param name="arquivo">Nome do arquivo XSD.</param>
    /// <returns>O conteúdo do esquema.</returns>
    /// <exception cref="FileNotFoundException">Quando o esquema não existe.</exception>
    public static Stream Leiaute(string arquivo)
        => Recurso("Leiaute/" + arquivo)
            ?? throw new FileNotFoundException("Esquema inexistente.", arquivo);

    private static string[] Arquivos(string prefixo)
        => [.. NomesDosRecursos.Value.Keys
            .Where(n => n.StartsWith("Data/" + prefixo, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => Texto(n["Data/".Length..]))];

    // No Windows, %(RecursiveDir) do MSBuild usa '\' ("Data/xml\S1010-01.xml"); os nomes são normalizados para '/'.
    private static readonly Lazy<Dictionary<string, string>> NomesDosRecursos = new(() => typeof(Massa).Assembly
        .GetManifestResourceNames()
        .ToDictionary(n => n.Replace('\\', '/'), n => n, StringComparer.Ordinal));

    private static Stream? Recurso(string nome)
        => NomesDosRecursos.Value.TryGetValue(nome, out var real) ? typeof(Massa).Assembly.GetManifestResourceStream(real) : null;
}
