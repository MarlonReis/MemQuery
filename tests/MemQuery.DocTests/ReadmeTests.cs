using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>
/// O README é a fonte dos exemplos: cada bloco C# compila e roda (<see cref="DocExampleTests"/>), cada tabela de
/// resultado é o que o bloco devolve e cada bloco que mostra o código de apoio (modelos e visões do eSocial) é igual ao
/// código. Com <c>MQ_ATUALIZAR_README=1</c>, as tabelas dos READMEs são reescritas a partir dos resultados.
/// </summary>
public partial class ReadmeTests
{
    /// <summary>Cada bloco que mostra o código de apoio é o trecho do código, e os <c>using</c> do bloco existem no arquivo.</summary>
    [Fact]
    public void SupportBlocks_MatchTheSourceCode()
    {
        var snippets = MarkdownDocs.SupportSnippets().ToDictionary(s => s.Id, StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var file in MarkdownDocs.Readmes)
        {
            foreach (var block in MarkdownDocs.Blocks(file, MarkdownDocs.Read(file)).Where(b => b.Id is not null && snippets.ContainsKey(b.Id)))
            {
                var snippet = snippets[block.Id!];
                var lines = block.Code.Split('\n');
                var usings = lines.TakeWhile(l => UsingDirective().IsMatch(l) || l.Length == 0).ToArray();     // não confunde com "using var"
                var body = string.Join('\n', lines.Skip(usings.Length));
                var where = $"{MarkdownDocs.Relative(file)}:{block.Line}";
                problems.AddRange(usings.Where(u => u.Length > 0 && !snippet.Usings.Contains(u))
                    .Select(u => $"{where} '{u}' não está em {MarkdownDocs.Relative(snippet.File)}"));
                if (body != snippet.Code)
                {
                    problems.Add($"{where} bloco '{block.Id}' diverge de {MarkdownDocs.Relative(snippet.File)}:\n--- README\n{body}\n--- código\n{snippet.Code}");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>
    /// Todo bloco C# dos READMEs é marcado, os ids não se repetem num mesmo README, toda tabela de resultado segue um
    /// bloco C# de mesmo id e todo trecho do código de apoio aparece em algum README.
    /// </summary>
    [Fact]
    public void Markers_AreComplete()
    {
        var problems = new List<string>();
        var shown = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in MarkdownDocs.Readmes)
        {
            var name = MarkdownDocs.Relative(file);
            var text = MarkdownDocs.Read(file);
            var blocks = MarkdownDocs.Blocks(file, text);
            var csharp = blocks.Where(b => b.Language is "csharp" or "cs").ToArray();
            var ids = csharp.Where(b => b.Id is not null).Select(b => b.Id!).ToArray();
            shown.UnionWith(ids);
            problems.AddRange(csharp.Where(b => b.Id is null).Select(b => $"{name}:{b.Line} bloco C# sem marcador de trecho"));
            problems.AddRange(ids.GroupBy(i => i, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => $"{name}: bloco repetido: {g.Key}"));
            problems.AddRange(MarkdownDocs.Results(text).Keys.Except(ids).Select(id => $"{name}: tabela de resultado '{id}' sem o bloco do exemplo"));
        }

        problems.AddRange(MarkdownDocs.SupportSnippets().Select(s => s.Id).Except(shown).Select(id => $"trecho do código de apoio fora dos READMEs: {id}"));
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>Cada tabela de resultado dos READMEs é o que o exemplo devolve, formatado por <see cref="TabelaMarkdown"/>.</summary>
    [Fact]
    public void Results_AreTheOnesInTheReadme()
    {
        var compiled = CompiledExamples.All.Value;
        var update = Environment.GetEnvironmentVariable("MQ_ATUALIZAR_README") == "1";
        var problems = new List<string>();
        foreach (var file in MarkdownDocs.Readmes)
        {
            var text = MarkdownDocs.Read(file);
            if (compiled.Any(c => c.Assembly is null && c.Methods.Values.Any(e => e.File == file)))
            {
                problems.Add($"{MarkdownDocs.Relative(file)}: os exemplos não compilam (veja DocExampleTests.AllExamplesCompile)");
                continue;
            }

            var calculated = compiled
                .SelectMany(c => c.Methods.Where(m => m.Value.HasResult && m.Value.File == file).Select(m => (Compiled: c, Method: m.Key, Example: m.Value)))
                .ToDictionary(m => m.Example.Id!, m => Table(m.Compiled, m.Method, m.Example), StringComparer.Ordinal);
            if (update)
            {
                System.IO.File.WriteAllText(file, MarkdownDocs.WithResults(text, calculated));
                continue;
            }

            problems.AddRange(MarkdownDocs.Results(text)
                .Where(t => !calculated.TryGetValue(t.Key, out var c) || c != t.Value)
                .Select(t => $"{MarkdownDocs.Relative(file)} {t.Key}:\n--- README\n{t.Value}\n--- calculado\n{calculated.GetValueOrDefault(t.Key)}"));
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>A cultura da máquina não muda o resultado dos exemplos: <c>$"{decimal}"</c> usa a cultura da thread.</summary>
    [Fact]
    public void Results_DoNotDependOnTheMachineCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
            var text = CompiledExamples.WithInvariantCulture(() => $"{14.00m}");
            Assert.Equal("14.00", text);
            Assert.Same(CultureInfo.GetCultureInfo("pt-BR"), CultureInfo.CurrentCulture);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static string Table(ExampleCompiler.Result compiled, string method, DocExample example)
    {
        try
        {
            return TabelaMarkdown.De(CompiledExamples.Run(compiled, method));
        }
        catch (System.Reflection.TargetInvocationException e)
        {
            return $"{example.Origin}: {e.InnerException?.GetType().Name}: {e.InnerException?.Message}";
        }
    }

    [GeneratedRegex(@"^using [A-Za-z0-9_.]+;$")]
    private static partial Regex UsingDirective();
}
