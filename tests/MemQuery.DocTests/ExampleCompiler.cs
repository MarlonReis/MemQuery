using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MemQuery.DocTests;

/// <summary>
/// Compila cada exemplo como o corpo de um método de uma classe derivada de <c>Vocabulario</c>, todos numa só
/// compilação (um arquivo por exemplo, para que cada erro aponte o exemplo de origem), e executa os métodos.
/// </summary>
internal static partial class ExampleCompiler
{
    private static readonly string[] Usings =
    [
        "System", "System.Collections.Generic", "System.Linq", "MemQuery", "MemQuery.Functions",
    ];

    /// <summary>Avisos aceitos em exemplos: variáveis de ilustração que o exemplo não chega a usar.</summary>
    private static readonly HashSet<string> AllowedWarnings = new(StringComparer.Ordinal) { "CS0168", "CS0219", "CS8321" };

    /// <summary>
    /// Avisos que o SDK do .NET já suprime em todo projeto (<c>NoWarn</c> padrão CS1701;CS1702): unificação de versões
    /// de assemblies, como Microsoft.Extensions 8 compilado contra System.ComponentModel 8 rodando no .NET 10.
    /// </summary>
    private static readonly Dictionary<string, ReportDiagnostic> SdkDefaultSuppressions = new(StringComparer.Ordinal)
    {
        ["CS1701"] = ReportDiagnostic.Suppress,
        ["CS1702"] = ReportDiagnostic.Suppress,
    };

    public sealed record Result(IReadOnlyList<string> Errors, Assembly? Assembly, IReadOnlyDictionary<string, DocExample> Methods);

    public static Result Compile(IReadOnlyList<DocExample> examples)
    {
        var methods = new Dictionary<string, DocExample>(StringComparer.Ordinal);
        var trees = new List<SyntaxTree> { Parse(Resource("Vocabulario.cs"), "Vocabulario.cs") };

        for (var i = 0; i < examples.Count; i++)
        {
            var name = "Exemplo" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            methods[name] = examples[i];
            trees.Add(Parse(Wrap(name, examples[i].Code), examples[i].Origin));
        }

        var compilation = CSharpCompilation.Create(
            "MemQuery.DocExamples",
            trees,
            References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions(SdkDefaultSuppressions));

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        var errors = emit.Diagnostics
            .Where(d => d.Severity == DiagnosticSeverity.Error || (d.Severity == DiagnosticSeverity.Warning && !AllowedWarnings.Contains(d.Id)))
            .Select(d => $"{d.Location.SourceTree?.FilePath}: {d.Id} {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}  [{Line(d)}]")
            .ToArray();

        return new Result(errors, emit.Success && errors.Length == 0 ? Assembly.Load(stream.ToArray()) : null, methods);
    }

    private static string Line(Diagnostic d)
        => d.Location.SourceTree is { } tree ? tree.GetText().Lines[d.Location.GetLineSpan().StartLinePosition.Line].ToString().Trim() : "";

    private static SyntaxTree Parse(string code, string path)
        => CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: TargetSymbols()), path, Encoding.UTF8);

    // Os mesmos símbolos que o SDK define para o alvo em execução: um exemplo com #if NET9_0_OR_GREATER roda no net9+.
    private static string[] TargetSymbols()
        => [.. Enumerable.Range(8, Math.Max(0, Environment.Version.Major - 7)).Select(v => $"NET{v}_0_OR_GREATER")];

    /// <summary>Diretivas <c>using</c> no início do exemplo sobem para o topo do arquivo; o resto vira o corpo do método.</summary>
    private static string Wrap(string name, string code)
    {
        var lines = code.Split('\n');
        var usings = lines.TakeWhile(l => UsingDirective().IsMatch(l) || l.Trim().Length == 0).ToArray();   // "using var x = ..." fica no corpo

        // Declarações de tipo (a partir da primeira linha "public ... class/record/struct" sem indentação) ficam fora do método.
        var rest = lines.Skip(usings.Length).ToArray();
        var typesAt = Array.FindIndex(rest, l => TypeDeclaration().IsMatch(l));
        var body = string.Join('\n', typesAt < 0 ? rest : rest[..typesAt]);
        var types = typesAt < 0 ? "" : string.Join('\n', rest[typesAt..]);

        var text = new StringBuilder("#nullable enable\n");
        foreach (var u in Usings)
        {
            text.Append("using ").Append(u).Append(";\n");
        }

        text.AppendJoin('\n', usings.Where(u => u.Trim().Length > 0)).Append('\n')
            .Append("public sealed partial class Exemplos : Vocabulario\n{\n")
            .Append("    public void ").Append(name).Append("()\n    {\n")
            .Append("#line 1\n")
            .Append(body)
            .Append("\n    }\n}\n")
            .Append(types).Append('\n');
        return text.ToString();
    }

    [GeneratedRegex(@"^using (static )?[A-Za-z0-9_.]+( = [A-Za-z0-9_.<>, ]+)?;\s*$")]
    private static partial Regex UsingDirective();

    [GeneratedRegex(@"^(public|internal) (sealed |static |abstract |readonly )*(partial )?(class|record|struct|interface) ")]
    private static partial Regex TypeDeclaration();

    private static IEnumerable<MetadataReference> References()
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var library = DocSources.LibraryAssemblies.Select(n => Path.Combine(AppContext.BaseDirectory, n + ".dll"));
        var extra = new[] { "Microsoft.Extensions.DependencyInjection.dll", "Microsoft.Extensions.DependencyInjection.Abstractions.dll", "MemQuery.Docs.Samples.dll" }
            .Select(n => Path.Combine(AppContext.BaseDirectory, n));

        return trusted.Where(p => Path.GetFileName(p).StartsWith("System", StringComparison.Ordinal) || Path.GetFileName(p) is "netstandard.dll" or "mscorlib.dll")
            .Concat(library)
            .Concat(extra)
            .Distinct(StringComparer.Ordinal)
            .Select(p => MetadataReference.CreateFromFile(p));
    }

    private static string Resource(string name)
    {
        using var stream = typeof(ExampleCompiler).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
