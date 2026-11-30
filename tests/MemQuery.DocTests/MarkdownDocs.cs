using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MemQuery.DocTests;

/// <summary>Um bloco de código cercado (<c>```</c>) de um arquivo Markdown, com o id do marcador de trecho, quando há.</summary>
/// <param name="File">Caminho do arquivo.</param>
/// <param name="Language">Linguagem do bloco (<c>csharp</c>, <c>cs</c>, <c>sql</c>...).</param>
/// <param name="Id">Id de <c>&lt;!-- snippet: id --&gt;</c> ou <c>[//]: # (snippet: id)</c>; <see langword="null"/> sem marcador.</param>
/// <param name="Code">O código, sem as cercas.</param>
/// <param name="Line">Linha da cerca de abertura, contada a partir de 1.</param>
internal sealed record MarkdownBlock(string File, string Language, string? Id, string Code, int Line);

/// <summary>Um trecho marcado com <c>// begin-snippet: id</c> no código de apoio dos exemplos (pasta <c>ESocial</c>).</summary>
/// <param name="Id">Id do trecho.</param>
/// <param name="File">Arquivo de origem.</param>
/// <param name="Code">O código, sem a indentação comum.</param>
/// <param name="Usings">As diretivas <c>using</c> do arquivo de origem.</param>
internal sealed record SupportSnippet(string Id, string File, string Code, IReadOnlyList<string> Usings);

/// <summary>
/// Lê os arquivos Markdown documentados: blocos de código, marcadores de trecho e tabelas de resultado
/// (<c>&lt;!-- result: id --&gt;</c>). O README é a fonte dos exemplos; só o código de apoio (modelos e visões do
/// eSocial) fica em C# neste projeto, e o README mostra trechos dele.
/// </summary>
internal static partial class MarkdownDocs
{
    /// <summary>Os pacotes publicados: cada um tem o próprio README, que vai para a página do nuget.org.</summary>
    public static IReadOnlyList<string> Packages { get; } =
        ["MemQuery", "MemQuery.Xml", "MemQuery.Json", "MemQuery.Csv", "MemQuery.InPlace", "MemQuery.Extensions.DependencyInjection"];

    public static string RootReadme => Path.Combine(DocSources.RepositoryRoot, "README.md");

    /// <summary>README de um pacote (<c>src/&lt;pacote&gt;/README.md</c>).</summary>
    public static string PackageReadme(string package) => Path.Combine(DocSources.RepositoryRoot, "src", package, "README.md");

    /// <summary>O README do repositório e os READMEs dos pacotes: todos os blocos C# deles são marcados.</summary>
    public static IReadOnlyList<string> Readmes => [RootReadme, .. Packages.Select(PackageReadme)];

    /// <summary>Os capítulos e apêndices do livro <c>book/chapters/*.md</c>, em ordem de leitura.</summary>
    public static IReadOnlyList<string> Book =>
    [
        .. Directory.EnumerateFiles(Path.Combine(DocSources.RepositoryRoot, "book", "chapters"), "*.md")
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// As páginas com exemplos marcados: os READMEs e os capítulos do livro. Cada página compila à parte (os tipos que
    /// ela declara valem só para os exemplos dela), todo bloco C# tem marcador e toda tabela de resultado é conferida.
    /// </summary>
    public static IReadOnlyList<string> Pages => [.. Readmes, .. Book];

    /// <summary>Os guias de <c>docs/</c> (exceto ADRs): os blocos C# compilam e rodam, mas não precisam de marcador.</summary>
    public static IReadOnlyList<string> Guides =>
    [
        .. Directory.EnumerateFiles(Path.Combine(DocSources.RepositoryRoot, "docs"), "*.md", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "adr" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>Pasta do código de apoio dos exemplos (modelos e visões do eSocial).</summary>
    public static string SupportFolder => Path.Combine(DocSources.RepositoryRoot, "tests", "MemQuery.DocTests", "ESocial");

    /// <summary>Caminho relativo à raiz, com <c>/</c>, para as mensagens dos testes.</summary>
    public static string Relative(string path) => Path.GetRelativePath(DocSources.RepositoryRoot, path).Replace('\\', '/');

    public static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    public static string Read(string path) => Normalize(File.ReadAllText(path));

    /// <summary>Todos os blocos cercados do texto, na ordem em que aparecem.</summary>
    public static IReadOnlyList<MarkdownBlock> Blocks(string file, string text)
    {
        var lines = text.Split('\n');
        var blocks = new List<MarkdownBlock>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }

            var start = i;
            var language = lines[i][3..].Trim();
            var id = MarkerBefore(lines, i);
            i++;
            var code = new List<string>();
            while (i < lines.Length && !lines[i].StartsWith("```", StringComparison.Ordinal))
            {
                code.Add(lines[i]);
                i++;
            }

            blocks.Add(new MarkdownBlock(file, language, id, string.Join('\n', code).TrimEnd('\n'), start + 1));
        }

        return blocks;
    }

    /// <summary>Tabelas de resultado: o id e as linhas <c>|...|</c> logo depois de <c>&lt;!-- result: id --&gt;</c>.</summary>
    public static IReadOnlyDictionary<string, string> Results(string text)
        => ResultTable().Matches(text).ToDictionary(m => m.Groups["id"].Value, m => m.Groups["table"].Value.TrimEnd('\n'), StringComparer.Ordinal);

    /// <summary>Troca a tabela depois de cada marcador pela tabela calculada, mantendo o formato do marcador.</summary>
    public static string WithResults(string text, IReadOnlyDictionary<string, string> tables)
        => ResultTable().Replace(text, m => tables.TryGetValue(m.Groups["id"].Value, out var t)
            ? $"{m.Groups["marker"].Value}\n\n{t}\n"
            : m.Value);

    /// <summary>Os trechos marcados no código de apoio, que o README mostra.</summary>
    public static IReadOnlyList<SupportSnippet> SupportSnippets()
        => [.. Directory.EnumerateFiles(SupportFolder, "*.cs", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .SelectMany(file =>
            {
                var text = Read(file);
                var usings = text.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)).ToArray();
                return SnippetRegion().Matches(text).Select(m => new SupportSnippet(m.Groups["id"].Value, file, Dedent(m.Groups["code"].Value), usings));
            })];

    private static string? MarkerBefore(string[] lines, int fence)
    {
        if (fence > 0 && HtmlMarker().Match(lines[fence - 1]) is { Success: true } html)
        {
            return html.Groups["id"].Value;
        }

        // Os READMEs de pacote usam "[//]: # (snippet: id)", Markdown puro (o nuget.org não aceita HTML), separado do
        // bloco por uma linha em branco (regra MD031 do markdownlint).
        return fence > 1 && lines[fence - 1].Length == 0 && LinkMarker().Match(lines[fence - 2]) is { Success: true } link
            ? link.Groups["id"].Value
            : null;
    }

    private static string Dedent(string code)
    {
        var lines = code.TrimEnd('\n', ' ').Split('\n');
        var indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join('\n', lines.Select(l => l.Length < indent ? l.Trim() : l[indent..].TrimEnd()));
    }

    [GeneratedRegex(@"^<!-- snippet: (?<id>[a-z0-9-]+) -->$")]
    private static partial Regex HtmlMarker();

    [GeneratedRegex(@"^\[//\]: # \(snippet: (?<id>[a-z0-9-]+)\)$")]
    private static partial Regex LinkMarker();

    [GeneratedRegex(@"^[ \t]*// begin-snippet: (?<id>[a-z0-9-]+)[ \t]*\n(?<code>.*?)^[ \t]*// end-snippet", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex SnippetRegion();

    [GeneratedRegex(@"^(?<marker><!-- result: (?<id>[a-z0-9-]+) -->|\[//\]: # \(result: (?<id>[a-z0-9-]+)\))\n\n(?<table>(?:\|.*\n)+)", RegexOptions.Multiline)]
    private static partial Regex ResultTable();
}
