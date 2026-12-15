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
        "System", "System.Collections.Generic", "System.Linq", "MemQuery", "MemQuery.Functions", "MemQuery.Batch",
        "System.IO", "System.Threading",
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

    /// <summary>
    /// Diretivas dos tipos declarados nos exemplos (blocos <c>cs</c> do README): o bloco mostra só o tipo, e o tipo usa
    /// as fontes, a leitura de JSON e as visões do eSocial.
    /// </summary>
    private static readonly string[] TypeUsings =
    [
        "System", "System.Collections.Generic", "System.Linq", "System.Text.Json", "MemQuery", "MemQuery.Functions",
        "MemQuery.Csv", "MemQuery.Json", "ESocial", "System.IO", "MemQuery.Batch",
    ];

    public sealed record Result(IReadOnlyList<string> Errors, Assembly? Assembly, IReadOnlyDictionary<string, DocExample> Methods);

    /// <summary>Compila os exemplos numa só assembly: os tipos declarados num exemplo valem para os outros.</summary>
    /// <param name="examples">Os exemplos.</param>
    /// <param name="assemblyName">Nome da assembly gerada.</param>
    /// <returns>Os erros, a assembly carregada (sem erros) e o exemplo de cada método.</returns>
    public static Result Compile(IReadOnlyList<DocExample> examples, string assemblyName)
    {
        var methods = new Dictionary<string, DocExample>(StringComparer.Ordinal);
        var trees = new List<SyntaxTree> { Parse(Resource("Vocabulario.cs"), "Vocabulario.cs") };

        for (var i = 0; i < examples.Count; i++)
        {
            var name = "Exemplo" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            methods[name] = examples[i];
            var (method, types) = Wrap(name, examples[i]);
            trees.Add(Parse(method, examples[i].Origin));
            if (types is not null)
            {
                trees.Add(Parse(types, examples[i].Origin));
            }
        }

        var compilation = CSharpCompilation.Create(
            assemblyName,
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

    private static SyntaxTree Parse(string code, string path) => CSharpSyntaxTree.ParseText(code, ParseOptions(), path, Encoding.UTF8);

    private static CSharpParseOptions ParseOptions() => new(LanguageVersion.Latest, preprocessorSymbols: TargetSymbols());

    // Os mesmos símbolos que o SDK define para o alvo em execução: um exemplo com #if NET9_0_OR_GREATER roda no net9+.
    private static string[] TargetSymbols()
        => [.. Enumerable.Range(8, Math.Max(0, Environment.Version.Major - 7)).Select(v => $"NET{v}_0_OR_GREATER")];

    /// <summary>
    /// Diretivas <c>using</c> no início do exemplo sobem para o topo do arquivo; o resto vira o corpo do método. Um
    /// exemplo com tabela de resultado devolve <c>resultado</c> ou, sem essa variável, a última variável declarada no
    /// nível de cima do exemplo.
    /// </summary>
    private static (string Method, string? Types) Wrap(string name, DocExample example)
    {
        var lines = example.Code.Split('\n');
        var usings = lines.TakeWhile(l => UsingDirective().IsMatch(l) || l.Trim().Length == 0).ToArray();   // "using var x = ..." fica no corpo

        // Declarações de tipo (a primeira linha "public ... class/record/struct" sem indentação, com os comentários de
        // documentação e atributos logo acima) ficam fora do método.
        var rest = lines.Skip(usings.Length).ToArray();
        var typesAt = Array.FindIndex(rest, l => TypeDeclaration().IsMatch(l));
        while (typesAt > 0 && (rest[typesAt - 1].StartsWith("///", StringComparison.Ordinal) || rest[typesAt - 1].StartsWith('[')))
        {
            typesAt--;
        }

        var body = string.Join('\n', typesAt < 0 ? rest : rest[..typesAt]);
        var types = typesAt < 0 ? "" : string.Join('\n', rest[typesAt..]);
        var result = example.HasResult ? ResultVariable(body) : null;      // sem variável, a tabela esperada é NULL

        var text = new StringBuilder("#nullable enable\n");
        foreach (var u in Usings)
        {
            text.Append("using ").Append(u).Append(";\n");
        }

        // As diretivas que o exemplo repete das padrões ficam de fora: repetidas, não compilariam (CS0105).
        text.AppendJoin('\n', usings.Where(u => u.Trim().Length > 0 && !Usings.Contains(UsingDirective().Match(u).Groups["ns"].Value, StringComparer.Ordinal))).Append('\n')
            .Append("public sealed partial class Exemplos : Vocabulario\n{\n")
            .Append("    public object? ").Append(name).Append("()\n    {\n")
            .Append("#line 1\n")
            .Append(body)
            .Append("\n#line default\n        return ").Append(result ?? "null").Append(";\n    }\n}\n");
        if (typesAt < 0)
        {
            return (text.ToString(), null);
        }

        var typeText = new StringBuilder("#nullable enable\n");
        foreach (var u in TypeUsings)
        {
            typeText.Append("using ").Append(u).Append(";\n");
        }

        typeText.AppendJoin('\n', usings.Where(u => u.Trim().Length > 0 && !TypeUsings.Contains(u.Trim()[6..^1], StringComparer.Ordinal))).Append('\n')
            .Append("#line ").Append((usings.Length + typesAt + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n')
            .Append(types).Append('\n');
        return (text.ToString(), typeText.ToString());
    }

    /// <summary>A variável <c>resultado</c> do nível de cima do exemplo ou, sem ela, a última declarada nesse nível.</summary>
    private static string? ResultVariable(string body)
    {
        var block = (Microsoft.CodeAnalysis.CSharp.Syntax.BlockSyntax)SyntaxFactory.ParseStatement("{\n" + body + "\n}", options: ParseOptions());
        var locals = block.Statements.OfType<Microsoft.CodeAnalysis.CSharp.Syntax.LocalDeclarationStatementSyntax>()
            .SelectMany(s => s.Declaration.Variables)
            .Select(v => v.Identifier.Text)
            .ToArray();
        return locals.Contains("resultado", StringComparer.Ordinal) ? "resultado" : locals.LastOrDefault();
    }

    [GeneratedRegex(@"^using (static )?(?<ns>[A-Za-z0-9_.]+)( = [A-Za-z0-9_.<>, ]+)?;\s*$")]
    private static partial Regex UsingDirective();

    [GeneratedRegex(@"^(public|internal) (sealed |static |abstract |readonly )*(partial )?(class|record|struct|interface) ")]
    private static partial Regex TypeDeclaration();

    private static IEnumerable<MetadataReference> References()
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var library = DocSources.LibraryAssemblies.Select(n => Path.Combine(AppContext.BaseDirectory, n + ".dll"));
        var extra = new[] { "Microsoft.Extensions.DependencyInjection.dll", "Microsoft.Extensions.DependencyInjection.Abstractions.dll" }
            .Select(n => Path.Combine(AppContext.BaseDirectory, n))
            .Append(typeof(ExampleCompiler).Assembly.Location);          // os modelos e as visões do eSocial (pasta ESocial)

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
