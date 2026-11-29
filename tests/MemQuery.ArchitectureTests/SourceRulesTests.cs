using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace MemQuery.ArchitectureTests;

/// <summary>Regras verificadas no código-fonte (não no assembly): tamanho de método (princípio S, docs/SOLID.md, regra 5).</summary>
public class SourceRulesTests
{
    /// <summary>Limite de linhas do corpo de um método, construtor, acessor ou função local (sem contar as chaves).</summary>
    public const int MaxMethodLines = 30;

    [Fact]
    public void NoMethodIsLongerThanTheLimit()
    {
        var tooLong = SourceFiles()
            .SelectMany(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetRoot().DescendantNodes()
                .Select(node => (Name: Describe(node), Lines: BodyLines(node), File: Path.GetFileName(file)))
                .Where(m => m.Lines > MaxMethodLines))
            .Select(m => $"{m.File}: {m.Name} tem {m.Lines} linhas")
            .ToArray();

        Assert.True(tooLong.Length == 0, $"Métodos acima de {MaxMethodLines} linhas:\n" + string.Join('\n', tooLong));
    }

    [Fact]
    public void SourceFilesAreFound() => Assert.True(SourceFiles().Length > 50);

    private static string[] SourceFiles()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemQuery.sln")))
        {
            dir = dir.Parent;
        }

        var src = Path.Combine(dir!.FullName, "src");
        var separator = Path.DirectorySeparatorChar;
        return [.. Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{separator}obj{separator}", StringComparison.Ordinal) && !f.Contains($"{separator}bin{separator}", StringComparison.Ordinal))];
    }

    private static int BodyLines(SyntaxNode node)
    {
        SyntaxNode? body = node switch
        {
            BaseMethodDeclarationSyntax m => (SyntaxNode?)m.Body ?? m.ExpressionBody,
            AccessorDeclarationSyntax a => (SyntaxNode?)a.Body ?? a.ExpressionBody,
            LocalFunctionStatementSyntax l => (SyntaxNode?)l.Body ?? l.ExpressionBody,
            _ => null,
        };

        if (body is null)
        {
            return 0;
        }

        var span = body.SyntaxTree.GetLineSpan(body.Span);
        var lines = span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
        return body is BlockSyntax ? lines - 2 : lines;
    }

    private static string Describe(SyntaxNode node) => node switch
    {
        MethodDeclarationSyntax m => m.Identifier.ValueText,
        ConstructorDeclarationSyntax c => c.Identifier.ValueText + " (construtor)",
        LocalFunctionStatementSyntax l => l.Identifier.ValueText + " (função local)",
        _ => node.Kind().ToString(),
    };
}
