using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MemQuery.DocTests;

/// <summary>
/// As compilações dos exemplos, compartilhadas pelos testes: uma com os XML docs e os guias de <c>docs/</c> e uma por
/// página com exemplos (READMEs e capítulos do livro). Cada página é própria (a do pacote vai para o nuget.org), então os tipos que ele declara valem
/// só para os exemplos dele.
/// </summary>
internal static class CompiledExamples
{
    public static Lazy<IReadOnlyList<ExampleCompiler.Result>> All { get; } = new(Compile);

    /// <summary>
    /// Executa um exemplo numa instância nova do vocabulário e devolve o valor do método gerado. Roda com a cultura
    /// invariante, a mesma do CI, para que o resultado não dependa do idioma da máquina (num Mac em pt-BR,
    /// <c>$"{decimal}"</c> sairia com vírgula).
    /// </summary>
    public static object? Run(ExampleCompiler.Result compiled, string method)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        var type = compiled.Assembly!.GetType("Exemplos")!;
        return WithInvariantCulture(() => type.GetMethod(method)!.Invoke(Activator.CreateInstance(type), null));
    }

    public static T WithInvariantCulture<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static IReadOnlyList<ExampleCompiler.Result> Compile()
    {
        var markdown = DocSources.MarkdownExamples();
        var readmes = MarkdownDocs.Pages;
        var shared = DocSources.XmlExamples().Concat(markdown.Where(e => !readmes.Contains(e.File, StringComparer.Ordinal))).ToArray();
        return
        [
            ExampleCompiler.Compile(shared, "MemQuery.DocExamples"),
            .. readmes.Where(file => markdown.Any(e => e.File == file)).Select((file, i) => ExampleCompiler.Compile(
                [.. markdown.Where(e => e.File == file)], "MemQuery.DocExamples.Page" + i.ToString(CultureInfo.InvariantCulture))),
        ];
    }
}
