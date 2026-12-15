using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>
/// Regras que ligam os READMEs entre si e ao leiaute do eSocial: um exemplo repetido num README de pacote é o mesmo
/// do README do repositório, e todo documento XML completo de um exemplo valida contra o XSD do evento.
/// </summary>
public class ReadmeConsistencyTests
{
    private static readonly string Leiaute = Path.Combine(DocSources.RepositoryRoot, "tools", "esocial", "leiaute");

    /// <summary>Um bloco de README de pacote com o id de um exemplo do README raiz tem o mesmo código.</summary>
    [Fact]
    public void SharedExamples_MatchTheRootReadme()
    {
        var root = MarkdownDocs.Blocks(MarkdownDocs.RootReadme, MarkdownDocs.Read(MarkdownDocs.RootReadme))
            .Where(b => b.Id is not null)
            .ToDictionary(b => b.Id!, StringComparer.Ordinal);
        var problems = new List<string>();
        var shared = 0;
        foreach (var file in MarkdownDocs.Packages.Select(MarkdownDocs.PackageReadme))
        {
            foreach (var block in MarkdownDocs.Blocks(file, MarkdownDocs.Read(file)).Where(b => b.Id is not null && root.ContainsKey(b.Id)))
            {
                shared++;
                if (block.Code != root[block.Id!].Code)
                {
                    problems.Add($"{MarkdownDocs.Relative(file)}:{block.Line} '{block.Id}' diverge do README raiz (linha {root[block.Id!].Line})");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
        Assert.True(shared > 0, "nenhum exemplo compartilhado encontrado");
    }

    /// <summary>
    /// Todo literal de texto que começa com <c>&lt;?xml</c> num exemplo é um evento completo e valida contra o XSD do
    /// leiaute S-1.3. A única falta aceita é a assinatura digital (<c>ds:Signature</c>), que um exemplo fictício não tem.
    /// </summary>
    [Fact]
    public void CompleteXmlDocuments_FollowTheLeiaute()
    {
        var schemas = new XmlSchemaSet { XmlResolver = new LeiauteResolver() };
        foreach (var xsd in new[] { "evtTabRubrica.xsd", "evtRemun.xsd", "evtPgtos.xsd" })
        {
            using var reader = XmlReader.Create(Path.Combine(Leiaute, xsd), new XmlReaderSettings { XmlResolver = new LeiauteResolver() });
            schemas.Add(null, reader);
        }

        schemas.Compile();
        var documents = MarkdownDocs.Readmes
            .SelectMany(f => MarkdownDocs.Blocks(f, MarkdownDocs.Read(f)))
            .SelectMany(b => XmlLiterals(b.Code).Select(xml => (Where: $"{MarkdownDocs.Relative(b.File)}:{b.Line}", Xml: xml)))
            .ToList();
        Assert.NotEmpty(documents);

        var problems = new List<string>();
        foreach (var (where, xml) in documents)
        {
            var errors = new List<string>();
            var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = schemas };
            settings.ValidationEventHandler += (_, e) => errors.Add(e.Message);
            using (var reader = XmlReader.Create(new StringReader(xml), settings))
            {
                while (reader.Read())
                {
                }
            }

            problems.AddRange(errors
                .Where(e => !(e.Contains("incomplete content", StringComparison.Ordinal) && e.Contains("xmldsig#", StringComparison.Ordinal)))
                .Select(e => $"{where}: {e}"));
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    private static IEnumerable<string> XmlLiterals(string code)
        => CSharpSyntaxTree.ParseText(code).GetRoot().DescendantTokens()
            .Where(t => t.IsKind(SyntaxKind.StringLiteralToken) || t.IsKind(SyntaxKind.SingleLineRawStringLiteralToken) || t.IsKind(SyntaxKind.MultiLineRawStringLiteralToken))
            .Select(t => t.ValueText)
            .Where(v => v.TrimStart().StartsWith("<?xml", StringComparison.Ordinal));

    /// <summary>Resolve <c>tipos.xsd</c> e <c>xmldsig-core-schema.xsd</c> na pasta do leiaute, sem rede.</summary>
    private sealed class LeiauteResolver : XmlUrlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
            => File.OpenRead(Path.Combine(Leiaute, Path.GetFileName(absoluteUri.LocalPath)));
    }
}
