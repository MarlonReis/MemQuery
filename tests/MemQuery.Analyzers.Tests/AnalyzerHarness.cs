using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MemQuery.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace MemQuery.Analyzers.Tests;

/// <summary>Compila um trecho que usa o MemQuery, roda o analisador e aplica correções.</summary>
internal static class AnalyzerHarness
{
    private const string Prelude = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using MemQuery;

        public sealed record Pessoa(string? Nome, int Idade, decimal? Salario, bool? Ativo);

        public static class Exemplo
        {
            public static void Rodar(List<Pessoa> pessoas)
            {
                var q = pessoas.AsQuery();
        """;

    private const string Epilogue = """

            }
        }
        """;

    // Só o CurrentSolution (imutável) é usado: cada documento vive numa solução nova, sem alterar o workspace.
    private static readonly AdhocWorkspace Workspace = new();

    private static ImmutableArray<DiagnosticAnalyzer> Analyzers() => [new FluentQueryAnalyzer(), new MaterializationAnalyzer()];

    private static CodeFixProvider FixerFor(string diagnosticId)
        => new CodeFixProvider[] { new FluentQueryCodeFixProvider(), new MaterializationCodeFixProvider() }
            .Single(f => f.FixableDiagnosticIds.Contains(diagnosticId));

    public static Document CreateDocument(string body)
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System", StringComparison.Ordinal) || Path.GetFileName(p) == "netstandard.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
        var id = ProjectId.CreateNewId();
        var project = Workspace.CurrentSolution.AddProject(id, "Exemplo", "Exemplo", LanguageNames.CSharp).GetProject(id)!
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithMetadataReferences([.. trusted, MetadataReference.CreateFromFile(typeof(Query).Assembly.Location)]);
        return project.AddDocument("Exemplo.cs", SourceText.From(Prelude + body + Epilogue));
    }

    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body)
    {
        var compilation = (await CreateDocument(body).Project.GetCompilationAsync().ConfigureAwait(false))!;
        return await compilation.WithAnalyzers(Analyzers()).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    /// <summary>Aplica a primeira correção oferecida para o diagnóstico e devolve o corpo do método resultante.</summary>
    public static async Task<string> FixAsync(string body, string diagnosticId)
    {
        var document = CreateDocument(body);
        var compilation = (await document.Project.GetCompilationAsync().ConfigureAwait(false))!;
        var diagnostic = (await compilation.WithAnalyzers(Analyzers()).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false)).Single(d => d.Id == diagnosticId);

        CodeAction? action = null;
        var context = new CodeFixContext(document, diagnostic, (a, _) => action ??= a, default);
        await FixerFor(diagnosticId).RegisterCodeFixesAsync(context).ConfigureAwait(false);
        if (action is null)
        {
            return body;
        }

        var operation = (await action.GetOperationsAsync(default).ConfigureAwait(false)).OfType<ApplyChangesOperation>().Single();
        var text = (await operation.ChangedSolution.GetDocument(document.Id)!.GetTextAsync().ConfigureAwait(false)).ToString();
        return text[Prelude.Length..^Epilogue.Length];
    }
}
