using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MemQuery.Docs.Samples.Tests;

/// <summary>Um trecho marcado no código dos samples.</summary>
internal sealed record Trecho(string Id, string Arquivo, string Codigo, IReadOnlyList<string> Usings);

/// <summary>Um bloco de código do README precedido de <c>&lt;!-- snippet: id --&gt;</c>.</summary>
internal sealed record BlocoReadme(string Id, string Linguagem, string Codigo, int Linha);

/// <summary>Lê os trechos marcados nos fontes dos samples e os blocos e tabelas marcados no README.</summary>
internal static partial class Documentos
{
    public static string Raiz { get; } = AcharRaiz();

    public static string CaminhoReadme => Path.Combine(Raiz, "README.md");

    /// <summary>Os pacotes publicados: cada um tem o próprio README, que vai para a página do nuget.org.</summary>
    public static IReadOnlyList<string> Pacotes { get; } = ["MemQuery", "MemQuery.Xml", "MemQuery.Json", "MemQuery.Csv", "MemQuery.InPlace", "MemQuery.Extensions.DependencyInjection"];

    /// <summary>README de um pacote (<c>src/&lt;pacote&gt;/README.md</c>).</summary>
    public static string CaminhoReadmeDoPacote(string pacote) => Path.Combine(Raiz, "src", pacote, "README.md");

    /// <summary>O README do repositório e os READMEs dos pacotes, todos com exemplos marcados.</summary>
    public static IReadOnlyList<string> CaminhosDosReadmes => [CaminhoReadme, .. Pacotes.Select(CaminhoReadmeDoPacote)];

    /// <summary>Caminho relativo à raiz, com <c>/</c>, para as mensagens dos testes.</summary>
    public static string Relativo(string caminho) => Path.GetRelativePath(Raiz, caminho).Replace('\\', '/');

    public static string PastaSamples => Path.Combine(Raiz, "samples", "MemQuery.Docs.Samples");

    public static IReadOnlyList<Trecho> Trechos()
        => [.. Directory.EnumerateFiles(PastaSamples, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .SelectMany(arquivo =>
            {
                var texto = Normalizar(File.ReadAllText(arquivo));
                var usings = texto.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)).ToArray();
                return RegiaoSnippet().Matches(texto).Select(m => new Trecho(m.Groups["id"].Value, arquivo, Dedent(m.Groups["codigo"].Value), usings));
            })];

    public static IReadOnlyList<BlocoReadme> Blocos(string readme)
        => [.. BlocoMarcado().Matches(readme).Select(m => new BlocoReadme(
            m.Groups["id"].Value, m.Groups["lang"].Value, m.Groups["codigo"].Value.TrimEnd('\n'), Linha(readme, m.Index)))];

    /// <summary>Linguagem de cada bloco de código do README, com a linha e se tem marcador de trecho.</summary>
    public static IReadOnlyList<(string Linguagem, int Linha, bool Marcado)> TodosOsBlocos(string readme)
    {
        var linhas = readme.Split('\n');
        var blocos = new List<(string, int, bool)>();
        for (var i = 0; i < linhas.Length; i++)
        {
            if (!linhas[i].StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }

            var marcado = (i > 0 && linhas[i - 1].StartsWith("<!-- snippet: ", StringComparison.Ordinal))
                || (i > 1 && linhas[i - 1].Length == 0 && linhas[i - 2].StartsWith("[//]: # (snippet: ", StringComparison.Ordinal));
            blocos.Add((linhas[i][3..].Trim(), i + 1, marcado));
            i++;
            while (i < linhas.Length && !linhas[i].StartsWith("```", StringComparison.Ordinal))
            {
                i++;
            }
        }

        return blocos;
    }

    /// <summary>Tabelas de resultado: o id e as linhas <c>|...|</c> logo depois de <c>&lt;!-- result: id --&gt;</c>.</summary>
    public static IReadOnlyDictionary<string, string> Resultados(string readme)
        => TabelaMarcada().Matches(readme).ToDictionary(m => m.Groups["id"].Value, m => m.Groups["tabela"].Value.TrimEnd('\n'), StringComparer.Ordinal);

    /// <summary>Troca a tabela depois de cada marcador pela tabela calculada, mantendo o formato do marcador.</summary>
    public static string ComResultados(string readme, IReadOnlyDictionary<string, string> tabelas)
        => TabelaMarcada().Replace(readme, m => tabelas.TryGetValue(m.Groups["id"].Value, out var t)
            ? $"{m.Groups["marcador"].Value}\n\n{t}\n"
            : m.Value);

    public static string Normalizar(string texto) => texto.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Dedent(string codigo)
    {
        var linhas = codigo.TrimEnd('\n', ' ').Split('\n');
        var recuo = linhas.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join('\n', linhas.Select(l => l.Length < recuo ? l.Trim() : l[recuo..].TrimEnd()));
    }

    private static int Linha(string texto, int indice) => texto.AsSpan(0, indice).Count('\n') + 1;

    private static string AcharRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemQuery.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("MemQuery.sln não encontrado.");
    }

    [GeneratedRegex(@"^[ \t]*// begin-snippet: (?<id>[a-z0-9-]+)[ \t]*\n(?<codigo>.*?)^[ \t]*// end-snippet", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex RegiaoSnippet();

    // Dois formatos de marcador: o comentário HTML do README do repositório e a definição de link vazia
    // "[//]: # (...)" dos READMEs de pacote, que é Markdown puro (o nuget.org não aceita HTML) e vem separada do
    // bloco por uma linha em branco (regra MD031 do markdownlint).
    [GeneratedRegex(@"^(?:<!-- snippet: (?<id>[a-z0-9-]+) -->\n|\[//\]: # \(snippet: (?<id>[a-z0-9-]+)\)\n\n)```(?<lang>[a-z]+)\n(?<codigo>.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex BlocoMarcado();

    [GeneratedRegex(@"^(?<marcador><!-- result: (?<id>[a-z0-9-]+) -->|\[//\]: # \(result: (?<id>[a-z0-9-]+)\))\n\n(?<tabela>(?:\|.*\n)+)", RegexOptions.Multiline)]
    private static partial Regex TabelaMarcada();
}
