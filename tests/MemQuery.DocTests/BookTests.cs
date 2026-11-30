using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>
/// Regras de diagramação do livro (<c>book/</c>): o código cabe na página de 6×9 polegadas, toda imagem tem texto
/// alternativo e aponta para um diagrama que existe, e os capítulos começam com o título e os objetivos.
/// </summary>
public partial class BookTests
{
    /// <summary>Colunas que cabem na largura do texto (4,525 pol.) com a fonte monoespaçada do livro.</summary>
    public const int MaxColumns = 72;

    private static string BookRoot => Path.Combine(DocSources.RepositoryRoot, "book");

    [Fact]
    public void TheBookHasChapters() => Assert.True(MarkdownDocs.Book.Count >= 20, "o livro tem menos de 20 arquivos");

    /// <summary>
    /// Linhas de código com até <see cref="MaxColumns"/> colunas. Ficam de fora só as linhas de dados dentro de um
    /// literal bruto (<c>"""</c>) e os blocos de dados (<c>xml</c>, <c>json</c>, <c>csv</c>): no PDF essas linhas
    /// quebram com uma seta de continuação, sem mudar o código.
    /// </summary>
    [Fact]
    public void CodeLines_FitThePage()
    {
        var problems = new List<string>();
        foreach (var file in MarkdownDocs.Book)
        {
            foreach (var block in MarkdownDocs.Blocks(file, MarkdownDocs.Read(file)).Where(b => b.Language is not ("xml" or "json" or "csv" or "text")))
            {
                var inRaw = false;
                var lines = block.Code.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var quotes = Regex.Matches(line, "\"\"\"").Count;
                    if (!inRaw && line.Length > MaxColumns)
                    {
                        problems.Add($"{MarkdownDocs.Relative(file)}:{block.Line + i + 1} tem {line.Length} colunas");
                    }

                    if (quotes % 2 == 1)
                    {
                        inRaw = !inRaw;
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>Toda imagem tem texto alternativo (acessibilidade do EPUB) e aponta para um diagrama de <c>book/diagrams</c>.</summary>
    [Fact]
    public void Images_HaveAltTextAndSource()
    {
        var problems = new List<string>();
        foreach (var file in MarkdownDocs.Book)
        {
            foreach (Match m in Image().Matches(MarkdownDocs.Read(file)))
            {
                var name = Path.GetFileName(file);
                if (m.Groups["alt"].Value.Trim().Length < 10)
                {
                    problems.Add($"{name}: imagem '{m.Groups["src"].Value}' sem texto alternativo descritivo");
                }

                if (!File.Exists(Path.Combine(BookRoot, m.Groups["src"].Value + ".mmd")))
                {
                    problems.Add($"{name}: diagrama '{m.Groups["src"].Value}.mmd' não existe");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>Cada capítulo numerado tem objetivos, resumo e exercícios, e cada exercício tem resposta no apêndice.</summary>
    [Fact]
    public void Chapters_FollowTheTemplate()
    {
        var problems = new List<string>();
        var answers = MarkdownDocs.Read(MarkdownDocs.Book.Single(f => Path.GetFileName(f).StartsWith("96-", StringComparison.Ordinal)));
        foreach (var file in MarkdownDocs.Book.Where(f => ChapterFile().IsMatch(Path.GetFileName(f))))
        {
            var text = MarkdownDocs.Read(file);
            var name = Path.GetFileName(file);
            foreach (var part in new[] { "::: objetivos", "## Resumo", "## Exercícios" })
            {
                if (!text.Contains(part, StringComparison.Ordinal))
                {
                    problems.Add($"{name}: falta '{part}'");
                }
            }

            var number = int.Parse(name[..2], System.Globalization.CultureInfo.InvariantCulture);
            var exercises = Exercise().Matches(text[text.IndexOf("## Exercícios", StringComparison.Ordinal)..]).Count;
            for (var e = 1; e <= exercises; e++)
            {
                if (!answers.Contains($"**{number}.{e}**", StringComparison.Ordinal))
                {
                    problems.Add($"{name}: exercício {number}.{e} sem resposta no apêndice F");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [GeneratedRegex(@"!\[(?<alt>[^\]]*)\]\((?<src>diagrams/[a-z0-9-]+)\)")]
    private static partial Regex Image();

    [GeneratedRegex(@"^(0[1-9]|1[0-9]|2[0-3])-.*\.md$")]
    private static partial Regex ChapterFile();

    [GeneratedRegex(@"^\d+\. ", RegexOptions.Multiline)]
    private static partial Regex Exercise();
}
