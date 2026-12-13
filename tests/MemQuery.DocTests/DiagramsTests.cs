using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>
/// Cada diagrama de docs/diagrams tem o SVG gerado do .mmd atual. O script tools/gerar_diagramas.py grava no
/// SVG o SHA-256 da fonte; se o .mmd mudar sem gerar o SVG de novo, o hash não bate e o teste falha.
/// </summary>
public partial class DiagramsTests
{
    private static string Pasta => Path.Combine(DocSources.RepositoryRoot, "docs", "diagrams");

    /// <summary>A configuração do DocFX publica os diagramas para os links relativos dos ADRs.</summary>
    [Fact]
    public void Docfx_IncluiDiagramasComoRecursos()
    {
        var docfx = File.ReadAllText(Path.Combine(DocSources.RepositoryRoot, "docs", "docfx.json"));

        Assert.Contains("\"resource\"", docfx, StringComparison.Ordinal);
        Assert.Contains("\"diagrams/**\"", docfx, StringComparison.Ordinal);
    }

    /// <summary>Todo .mmd tem um SVG gerado da versão atual da fonte.</summary>
    [Fact]
    public void Svg_EstaAtualizadoComAFonte()
    {
        var problemas = Directory.EnumerateFiles(Pasta, "*.mmd").Order(StringComparer.Ordinal).Select(mmd =>
        {
            var svg = Path.ChangeExtension(mmd, ".svg");
            if (!File.Exists(svg))
            {
                return $"{Path.GetFileName(mmd)}: falta o SVG (rode tools/gerar_diagramas.py)";
            }

            var esperado = Hash(File.ReadAllText(mmd));
            var gravado = HashGravado().Match(File.ReadAllText(svg)).Groups["hash"].Value;
            return gravado == esperado ? null : $"{Path.GetFileName(svg)}: desatualizado (rode tools/gerar_diagramas.py)";
        }).OfType<string>().ToArray();

        Assert.True(problemas.Length == 0, string.Join('\n', problemas));
    }

    /// <summary>Não sobra SVG de um diagrama cuja fonte foi apagada.</summary>
    [Fact]
    public void Svg_SemFonte_NaoExiste()
    {
        var orfaos = Directory.EnumerateFiles(Pasta, "*.svg")
            .Where(svg => !File.Exists(Path.ChangeExtension(svg, ".mmd")))
            .Select(Path.GetFileName)
            .ToArray();
        Assert.Empty(orfaos);
    }

    /// <summary>
    /// Os diagramas do processamento em massa (ADR 0030) existem com fonte e SVG e são mostrados no ADR, que é a
    /// página que explica cada um.
    /// </summary>
    /// <param name="nome">Nome do diagrama, sem extensão.</param>
    [Theory]
    [InlineData("massa-pipeline")]
    [InlineData("massa-memoria")]
    public void Diagrama_DoProcessamentoEmMassa_TemFonteSvgEApareceNoAdr(string nome)
    {
        Assert.True(File.Exists(Path.Combine(Pasta, nome + ".mmd")), $"{nome}.mmd não existe");
        Assert.True(File.Exists(Path.Combine(Pasta, nome + ".svg")), $"{nome}.svg não existe (rode tools/gerar_diagramas.py)");

        var adr = File.ReadAllText(Path.Combine(DocSources.RepositoryRoot, "docs", "adr", "0030-processamento-em-massa.md"));
        Assert.Contains($"(../diagrams/{nome}.svg)", adr, StringComparison.Ordinal);
        Assert.Contains($"(../diagrams/{nome}.mmd)", adr, StringComparison.Ordinal);
    }

    /// <summary>
    /// O diagrama da leitura de XML em streaming (ADR 0031) existe com fonte e SVG, é explicado no ADR e aparece no
    /// README do pacote MemQuery.Xml pela URL absoluta que o nuget.org aceita.
    /// </summary>
    [Fact]
    public void Diagrama_DoXmlEmStreaming_TemFonteSvgEApareceNoAdrENoReadme()
    {
        const string nome = "xml-streaming";
        Assert.True(File.Exists(Path.Combine(Pasta, nome + ".mmd")), $"{nome}.mmd não existe");
        Assert.True(File.Exists(Path.Combine(Pasta, nome + ".svg")), $"{nome}.svg não existe (rode tools/gerar_diagramas.py)");

        var adr = File.ReadAllText(Path.Combine(DocSources.RepositoryRoot, "docs", "adr", "0031-xml-em-streaming.md"));
        Assert.Contains($"(../diagrams/{nome}.svg)", adr, StringComparison.Ordinal);
        Assert.Contains($"(../diagrams/{nome}.mmd)", adr, StringComparison.Ordinal);

        var readme = File.ReadAllText(Path.Combine(DocSources.RepositoryRoot, "src", "MemQuery.Xml", "README.md"));
        Assert.Contains($"(https://raw.githubusercontent.com/MarlonReis/MemQuery/main/docs/diagrams/{nome}.svg)", readme, StringComparison.Ordinal);
    }

    /// <summary>SHA-256 da fonte com fins de linha LF, em hexadecimal maiúsculo (o mesmo cálculo do script).</summary>
    internal static string Hash(string fonte)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(MarkdownDocs.Normalize(fonte))));

    [GeneratedRegex(@"<!-- source-sha256: (?<hash>[0-9A-F]{64}) -->")]
    private static partial Regex HashGravado();
}
