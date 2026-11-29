using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace MemQuery.ArchitectureTests;

/// <summary>Evidências automatizadas de S (um tipo público por arquivo) e L (nenhum contrato enfraquecido).</summary>
public class SolidRulesTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Theory]
    [InlineData("MemQuery")]
    [InlineData("MemQuery.Xml")]
    [InlineData("MemQuery.InPlace")]
    [InlineData("MemQuery.Extensions.DependencyInjection")]
    public void NoImplementationThrowsNotSupportedOrNotImplemented(string assemblyName)
    {
        var assembly = Assemblies.ByName(assemblyName);
        var forbidden = new[] { typeof(NotSupportedException), typeof(NotImplementedException) };

        // Tipos gerados pelo compilador (por exemplo, <>z__ReadOnlyArray das collection expressions) ficam de fora:
        // não são código da biblioteca.
        var violations = assembly.GetTypes()
            .Where(t => !t.Name.StartsWith('<') && t.DeclaringType?.Name.StartsWith('<') != true)
            .SelectMany(t => t.GetMethods(All).Cast<MethodBase>().Concat(t.GetConstructors(All)))
            .SelectMany(m => IlScanner.ConstructedObjects(m).Where(c => forbidden.Contains(c.DeclaringType)).Select(_ => $"{m.DeclaringType!.Name}.{m.Name}"))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void EachSourceFile_DeclaresAtMostOnePublicType()
    {
        var src = Path.Combine(RepositoryRoot(), "src");
        var declaration = new Regex(@"^public\s+(?:(?:sealed|static|abstract|readonly|partial)\s+)*(?:class|struct|interface|enum|record)\s+(\w+)", RegexOptions.Multiline);

        var violations = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: Path.GetRelativePath(src, f), Types: declaration.Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value).Distinct().ToArray()))
            .Where(x => x.Types.Length > 1)
            .Select(x => $"{x.File}: {string.Join(", ", x.Types)}");

        Assert.Empty(violations);
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MemQuery.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (MemQuery.sln) não encontrada.");
    }
}
