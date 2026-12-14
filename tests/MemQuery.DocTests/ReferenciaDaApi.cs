using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MemQuery.DocTests;

/// <summary>
/// A seção "Referência da API" do README de cada pacote (ADR 0038): uma tabela por namespace com cada tipo público, a
/// categoria e a primeira frase do <c>&lt;summary&gt;</c>. Gerada dos XML docs, entre os marcadores
/// <c>[//]: # (api: inicio)</c> e <c>[//]: # (api: fim)</c>.
/// </summary>
internal static partial class ReferenciaDaApi
{
    public const string Inicio = "[//]: # (api: inicio)";
    public const string Fim = "[//]: # (api: fim)";

    /// <summary>As tabelas do pacote, em Markdown.</summary>
    public static string Gerar(string package)
    {
        var docs = XDocument.Load(DocSources.XmlDocPath(package)).Descendants("member")
            .ToDictionary(m => m.Attribute("name")!.Value, m => m.Element("summary"), StringComparer.Ordinal);
        var texto = new StringBuilder();
        foreach (var ns in Tipos(package).GroupBy(t => t.ContainingNamespace.ToDisplayString()).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            texto.Append("\n### `").Append(ns.Key).Append("`\n\n| Tipo | Categoria | Descrição |\n| --- | --- | --- |\n");
            foreach (var tipo in ns.OrderBy(Nome, StringComparer.Ordinal))
            {
                var resumo = docs.GetValueOrDefault(tipo.GetDocumentationCommentId()!);
                texto.Append("| `").Append(Nome(tipo)).Append("` | ").Append(Categoria(tipo)).Append(" | ")
                    .Append(PrimeiraFrase(resumo)).Append(" |\n");
            }
        }

        return texto.ToString().Trim('\n');
    }

    /// <summary>O trecho entre os marcadores no README; nulo sem os marcadores.</summary>
    public static string? Trecho(string readme)
    {
        var inicio = readme.IndexOf(Inicio, StringComparison.Ordinal);
        var fim = readme.IndexOf(Fim, StringComparison.Ordinal);
        return inicio < 0 || fim < inicio ? null : readme[(inicio + Inicio.Length)..fim].Trim('\n');
    }

    /// <summary>O README com o trecho entre os marcadores trocado.</summary>
    public static string ComTrecho(string readme, string trecho)
    {
        var inicio = readme.IndexOf(Inicio, StringComparison.Ordinal) + Inicio.Length;
        var fim = readme.IndexOf(Fim, StringComparison.Ordinal);
        return readme[..inicio] + "\n\n" + trecho + "\n\n" + readme[fim..];
    }

    private static IEnumerable<INamedTypeSymbol> Tipos(string package)
    {
        var referencias = DocSources.LibraryAssemblies.Select(n => MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, n + ".dll"))).ToArray();
        var plataforma = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => !referencias.Any(r => string.Equals(Path.GetFileName(r.FilePath), Path.GetFileName(p), StringComparison.Ordinal)))
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilacao = CSharpCompilation.Create("Referencia", references: [.. referencias, .. plataforma]);
        var assembly = (IAssemblySymbol)compilacao.GetAssemblyOrModuleSymbol(referencias[Array.IndexOf(DocSources.LibraryAssemblies, package)])!;
        return Todos(assembly.GlobalNamespace).Where(t => t.DeclaredAccessibility == Accessibility.Public && (t.ContainingType is null || t.ContainingType.DeclaredAccessibility == Accessibility.Public));
    }

    private static IEnumerable<INamedTypeSymbol> Todos(INamespaceSymbol ns)
        => ns.GetTypeMembers().SelectMany(Aninhados).Concat(ns.GetNamespaceMembers().SelectMany(Todos));

    private static IEnumerable<INamedTypeSymbol> Aninhados(INamedTypeSymbol tipo) => tipo.GetTypeMembers().SelectMany(Aninhados).Prepend(tipo);

    private static string Nome(INamedTypeSymbol tipo)
        => (tipo.ContainingType is { } externo ? Nome(externo) + "." : "")
            + tipo.Name + (tipo.TypeParameters.Length == 0 ? "" : "<" + string.Join(", ", tipo.TypeParameters.Select(p => p.Name)) + ">");

    private static string Categoria(INamedTypeSymbol tipo) => tipo switch
    {
        { TypeKind: TypeKind.Interface } => "interface",
        { TypeKind: TypeKind.Enum } => "enumeração",
        { TypeKind: TypeKind.Delegate } => "delegate",
        { TypeKind: TypeKind.Struct, IsRecord: true } => "record struct",
        { TypeKind: TypeKind.Struct } => "struct",
        { IsStatic: true } => "classe estática",
        { IsRecord: true } => "record",
        { IsAbstract: true } => "classe abstrata",
        { BaseType: { } b } when Herda(b, "Exception") => "exceção",
        _ => "classe",
    };

    private static bool Herda(INamedTypeSymbol? tipo, string nome)
        => tipo is not null && (tipo.Name == nome && tipo.ContainingNamespace.ToDisplayString() == "System" || Herda(tipo.BaseType, nome));

    /// <summary>A primeira frase do resumo, com <c>&lt;c&gt;</c> e <c>&lt;see&gt;</c> como código e o <c>|</c> escapado.</summary>
    private static string PrimeiraFrase(XElement? resumo)
    {
        if (resumo is null)
        {
            return "";
        }

        var texto = Espacos().Replace(string.Concat(resumo.Nodes().Select(Texto)), " ").Trim();
        // O ponto dentro de código (`CASE WHEN ... END`) não termina a frase: o número de crases antes dele é ímpar.
        var fim = FimDeFrase().Matches(texto).FirstOrDefault(m => texto[..m.Index].Count(c => c == '`') % 2 == 0);
        return (fim is null ? texto : texto[..(fim.Index + 1)]).Replace("|", "\\|", StringComparison.Ordinal);
    }

    private static string Texto(XNode no) => no switch
    {
        XText t => t.Value,
        XElement { Name.LocalName: "c" } e => "`" + e.Value + "`",
        XElement { Name.LocalName: "see" or "seealso" } e when e.Attribute("langword") is { } palavra => "`" + palavra.Value + "`",
        XElement { Name.LocalName: "see" or "seealso" } e when e.Attribute("cref") is { } cref => "`" + (e.Value.Length > 0 ? e.Value : Cref(cref.Value)) + "`",
        XElement { Name.LocalName: "paramref" or "typeparamref" } e => "`" + e.Attribute("name")?.Value + "`",
        XElement e => string.Concat(e.Nodes().Select(Texto)),
        _ => "",
    };

    /// <summary><c>T:MemQuery.Query`1</c> vira <c>Query</c>; <c>M:MemQuery.Query`1.Where(...)</c> vira <c>Query.Where</c>.</summary>
    private static string Cref(string cref)
    {
        var semParametros = cref[2..].Split('(')[0];
        var partes = semParametros.Split('.').Select(p => Generico().Replace(p, "")).ToArray();
        return cref[0] == 'T' ? partes[^1] : string.Join('.', partes[^2..]);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    // Ponto seguido de espaço e de letra maiúscula, ou ponto no fim: "e.g." e "1.5" não terminam a frase.
    [GeneratedRegex(@"\.(?=\s+\p{Lu}|$)")]
    private static partial Regex FimDeFrase();

    [GeneratedRegex(@"`+\d+")]
    private static partial Regex Generico();
}
