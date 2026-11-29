using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>
/// Cada diagrama de docs/diagrams tem o SVG gerado do .mmd atual. O script samples/tools/gerar_diagramas.py grava no
/// SVG o SHA-256 da fonte; se o .mmd mudar sem gerar o SVG de novo, o hash não bate e o teste falha.
/// </summary>
public partial class DiagramsTests
{
    private static string Pasta => Path.Combine(Documentos.Raiz, "docs", "diagrams");

    /// <summary>Todo .mmd tem um SVG gerado da versão atual da fonte.</summary>
    [Fact]
    public void Svg_EstaAtualizadoComAFonte()
    {
        var problemas = Directory.EnumerateFiles(Pasta, "*.mmd").Order(StringComparer.Ordinal).Select(mmd =>
        {
            var svg = Path.ChangeExtension(mmd, ".svg");
            if (!File.Exists(svg))
            {
                return $"{Path.GetFileName(mmd)}: falta o SVG (rode samples/tools/gerar_diagramas.py)";
            }

            var esperado = Hash(File.ReadAllText(mmd));
            var gravado = HashGravado().Match(File.ReadAllText(svg)).Groups["hash"].Value;
            return gravado == esperado ? null : $"{Path.GetFileName(svg)}: desatualizado (rode samples/tools/gerar_diagramas.py)";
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

    /// <summary>SHA-256 da fonte com fins de linha LF, em hexadecimal maiúsculo (o mesmo cálculo do script).</summary>
    internal static string Hash(string fonte)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Documentos.Normalizar(fonte))));

    [GeneratedRegex(@"<!-- source-sha256: (?<hash>[0-9A-F]{64}) -->")]
    private static partial Regex HashGravado();
}
