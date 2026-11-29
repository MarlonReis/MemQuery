using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>Regra do projeto: todo tipo público e todo método público tem <c>&lt;example&gt;</c> com código compilável.</summary>
public class ExampleCoverageTests
{
    [Fact]
    public void EveryPublicTypeAndMethodHasAnExample()
    {
        var documented = DocSources.MembersWithExamples();
        var missing = RequiredMembers().Where(id => !documented.Contains(id)).Order(StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0, $"{missing.Length} membro(s) público(s) sem <example><code>:\n" + string.Join('\n', missing));
    }

    /// <summary>Tipos públicos e métodos públicos declarados (sem operadores, membros gerados, acessores e sobrescritas de <see cref="object"/>).</summary>
    internal static IEnumerable<string> RequiredMembers()
    {
        var references = DocSources.LibraryAssemblies.Select(n => MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, n + ".dll"))).ToArray();
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("Inspect", references: [.. references, .. trusted.Where(r => !references.Any(l => l.FilePath == r.FilePath))]);

        foreach (var reference in references)
        {
            var assembly = (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(reference)!;
            foreach (var type in Types(assembly.GlobalNamespace).Where(IsVisible))
            {
                yield return type.GetDocumentationCommentId()!;

                foreach (var method in type.GetMembers().OfType<IMethodSymbol>().Where(m => IsVisible(m) && RequiresExample(m)))
                {
                    yield return method.GetDocumentationCommentId()!;
                }
            }
        }
    }

    private static bool RequiresExample(IMethodSymbol method)
        => method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor
            && !method.IsImplicitlyDeclared
            && method.ContainingType.TypeKind != TypeKind.Delegate   // construtor, Invoke e BeginInvoke/EndInvoke são gerados pelo compilador
            && !method.IsOverride
            && !(method.MethodKind == MethodKind.Constructor && (method.Parameters.Length == 0 || IsPositionalRecordConstructor(method)))
            && !method.GetAttributes().Any(a => a.AttributeClass?.Name == "EditorBrowsableAttribute")
            && method.Name is not ("Deconstruct" or "GetEnumerator" or "Equals" or "<Clone>$" or "PrintMembers");

    /// <summary>O construtor primário de um record posicional é documentado pelos <c>&lt;param&gt;</c> e pelo exemplo do próprio tipo.</summary>
    private static bool IsPositionalRecordConstructor(IMethodSymbol constructor)
        => constructor.ContainingType.GetMembers("Deconstruct").OfType<IMethodSymbol>().Any(d => d.Parameters.Length == constructor.Parameters.Length);

    private static bool IsVisible(ISymbol symbol)
        => symbol.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal
            && (symbol.ContainingType is null || IsVisible(symbol.ContainingType));

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol ns)
        => ns.GetTypeMembers().SelectMany(Nested).Concat(ns.GetNamespaceMembers().SelectMany(Types));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) => type.GetTypeMembers().SelectMany(Nested).Prepend(type);
}
