using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace MemQuery.DocTests;

/// <summary>Extrai os exemplos dos XML docs gerados pelo build e dos blocos C# dos arquivos Markdown.</summary>
internal static class DocSources
{
    public static readonly string[] LibraryAssemblies =
        ["MemQuery", "MemQuery.Xml", "MemQuery.InPlace", "MemQuery.Extensions.DependencyInjection", "MemQuery.Json", "MemQuery.Csv"];

    public static string RepositoryRoot { get; } = FindRoot();

    /// <summary>Exemplos <c>&lt;example&gt;&lt;code&gt;</c> de cada membro, por id de documentação.</summary>
    public static IReadOnlyList<DocExample> XmlExamples() =>
    [
        .. LibraryAssemblies.SelectMany(name => XDocument.Load(XmlDocPath(name)).Descendants("member")
            .SelectMany(member => member.Elements("example").Elements("code")
                .Select((code, i) => new DocExample(member.Attribute("name")!.Value + (i == 0 ? "" : "#" + i), Dedent(code.Value))))),
    ];

    /// <summary>Ids de documentação dos membros que têm ao menos um <c>&lt;example&gt;</c> com <c>&lt;code&gt;</c>.</summary>
    public static ISet<string> MembersWithExamples() => LibraryAssemblies
        .SelectMany(name => XDocument.Load(XmlDocPath(name)).Descendants("member"))
        .Where(member => member.Elements("example").Elements("code").Any())
        .Select(member => member.Attribute("name")!.Value)
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Blocos <c>csharp</c> e <c>cs</c> dos READMEs (repositório e pacotes) e <c>csharp</c> de <c>docs/</c> (exceto
    /// ADRs; os blocos <c>cs</c> dos guias são trechos do código da biblioteca, não exemplos). Os
    /// blocos que mostram o código de apoio (<see cref="MarkdownDocs.SupportSnippets"/>) ficam de fora: esse código já
    /// está compilado neste projeto e o teste de sincronia confere que o bloco é igual a ele. O exemplo completo de cada
    /// pacote também fica de fora: é um programa inteiro, compilado e executado em <c>samples/</c> (<see cref="ExemplosCompletos"/>).
    /// </summary>
    public static IReadOnlyList<DocExample> MarkdownExamples()
    {
        var support = MarkdownDocs.SupportSnippets().Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. MarkdownDocs.Readmes.Concat(MarkdownDocs.Guides).SelectMany(file =>
            {
                var text = MarkdownDocs.Read(file);
                var results = MarkdownDocs.Results(text);
                var readme = MarkdownDocs.Readmes.Contains(file, StringComparer.Ordinal);
                return MarkdownDocs.Blocks(file, text)
                    .Where(b => (b.Language == "csharp" || (readme && b.Language == "cs")) && (b.Id is null || !(support.Contains(b.Id) || b.Id == ExemplosCompletos.Id)))
                    .Select(b => new DocExample(
                        $"{MarkdownDocs.Relative(file)}:{b.Line}" + (b.Id is null ? "" : $" ({b.Id})"),
                        b.Code,
                        file,
                        b.Id,
                        b.Id is not null && results.ContainsKey(b.Id)));
            }),
        ];
    }

    public static string XmlDocPath(string assemblyName)
        => Path.Combine(AppContext.BaseDirectory, assemblyName + ".xml");

    private static string Dedent(string code)
    {
        var lines = code.Replace("\r", "", StringComparison.Ordinal).Split('\n').SkipWhile(string.IsNullOrWhiteSpace).Reverse().SkipWhile(string.IsNullOrWhiteSpace).Reverse().ToArray();

        // O compilador remove a indentação da primeira linha, mas não das seguintes.
        var indent = lines.Skip(1).Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join('\n', lines.Select((l, i) => i == 0 || l.Length < indent ? l.Trim() : l[indent..]));
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemQuery.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("MemQuery.sln não encontrado.");
    }
}
