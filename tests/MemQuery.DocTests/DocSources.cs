using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MemQuery.DocTests;

/// <summary>Extrai os exemplos dos XML docs gerados pelo build e dos blocos <c>csharp</c> dos arquivos Markdown.</summary>
internal static partial class DocSources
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

    /// <summary>Blocos <c>```csharp</c> do README e de <c>docs/</c> (exceto ADRs e saídas de fase).</summary>
    public static IReadOnlyList<DocExample> MarkdownExamples()
    {
        var files = new[] { Path.Combine(RepositoryRoot, "README.md") }
            .Concat(Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "docs"), "*.md", SearchOption.AllDirectories))
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "adr" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        return
        [
            .. files.SelectMany(file => CSharpBlock().Matches(File.ReadAllText(file))
                .Select((m, i) => new DocExample(Path.GetRelativePath(RepositoryRoot, file) + "#" + (i + 1), m.Groups[1].Value))),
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

    [GeneratedRegex(@"^```csharp[ \t]*\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex CSharpBlock();
}
