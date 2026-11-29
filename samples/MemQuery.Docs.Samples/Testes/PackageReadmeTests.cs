using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>
/// Os READMEs de pacote vão para a página do nuget.org, que só renderiza Markdown CommonMark: sem HTML, sem
/// Mermaid, sem links relativos e com imagens só de domínios confiáveis
/// (https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org).
/// </summary>
public partial class PackageReadmeTests
{
    /// <summary>Prefixos de imagem aceitos: badges do shields.io, badge do GitHub Actions e os SVG de docs/diagrams.</summary>
    private static readonly string[] ImagensPermitidas =
    [
        "https://img.shields.io/",
        "https://github.com/MarlonReis/MemQuery/actions/workflows/",
        "https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/",
    ];

    private const string PrefixoDosDiagramas = "https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/";

    /// <summary>Cada README de pacote passa nas restrições do nuget.org.</summary>
    [Fact]
    public void Readmes_UsamSoMarkdownAceitoPeloNuGet()
    {
        var problemas = Documentos.Pacotes.SelectMany(Problemas).ToArray();
        Assert.True(problemas.Length == 0, string.Join('\n', problemas));
    }

    private static IEnumerable<string> Problemas(string pacote)
    {
        var texto = Documentos.Normalizar(File.ReadAllText(Documentos.CaminhoReadmeDoPacote(pacote)));
        var problemas = new List<string>();

        if (Regex.IsMatch(texto, @"^```mermaid", RegexOptions.Multiline))
        {
            problemas.Add("bloco mermaid: use um SVG de docs/diagrams");
        }

        var prosa = SemCodigo(texto);
        problemas.AddRange(Html().Matches(prosa).Select(m => $"HTML: {m.Value}"));

        problemas.AddRange(Destino().Matches(prosa).Select(m => m.Groups["url"].Value)
            .Where(url => !url.StartsWith("https://", StringComparison.Ordinal))
            .Select(url => $"link não absoluto: {url}"));

        foreach (var url in Imagem().Matches(prosa).Select(m => m.Groups["url"].Value))
        {
            if (!ImagensPermitidas.Any(p => url.StartsWith(p, StringComparison.Ordinal)))
            {
                problemas.Add($"imagem de domínio não aceito: {url}");
            }
            else if (url.StartsWith(PrefixoDosDiagramas, StringComparison.Ordinal)
                && !File.Exists(Path.Combine(Documentos.Raiz, "docs", "diagrams", url[PrefixoDosDiagramas.Length..])))
            {
                problemas.Add($"diagrama inexistente: {url}");
            }
        }

        return problemas.Select(p => $"src/{pacote}/README.md: {p}");
    }

    /// <summary>Tira blocos de código, código inline e as linhas de marcador <c>[//]: # (...)</c>.</summary>
    private static string SemCodigo(string texto)
    {
        var semBlocos = Regex.Replace(texto, @"^```.*?^```", "", RegexOptions.Multiline | RegexOptions.Singleline);
        var semMarcadores = Regex.Replace(semBlocos, @"^\[//\]: # \(.*\)$", "", RegexOptions.Multiline);
        return Regex.Replace(semMarcadores, "`[^`\n]*`", "");
    }

    // Uma tag ou comentário HTML; autolinks <https://...> são Markdown e ficam de fora.
    [GeneratedRegex(@"<(?!https://)[A-Za-z!/][^>\n]*>")]
    private static partial Regex Html();

    // O destino de todo link e toda imagem: "](url)". Pega também a imagem dentro de um link (badge clicável).
    [GeneratedRegex(@"\]\((?<url>[^)\s]+)\)")]
    private static partial Regex Destino();

    [GeneratedRegex(@"!\[[^\]]*\]\((?<url>[^)\s]+)\)")]
    private static partial Regex Imagem();
}
