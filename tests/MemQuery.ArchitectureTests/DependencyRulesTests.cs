using System;
using System.Linq;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.xUnit;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace MemQuery.ArchitectureTests;

/// <summary>Princípio D e regras de módulos: o núcleo só depende da BCL.</summary>
public class DependencyRulesTests
{
    [Fact]
    public void Core_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = Assemblies.Core.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.All(references, name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) || name is "netstandard" or "mscorlib",
            $"O núcleo referencia '{name}', que não é da BCL."));
    }

    [Fact]
    public void Core_ReferencesOnlyAssembliesOfTheSharedFramework()
    {
        // "BCL" aqui é o framework compartilhado (Microsoft.NETCore.App): Immutable, Frozen, Channels, Concurrent e
        // ObjectModel estão nele desde o .NET 8 e não viram dependência de pacote (ADR 0019).
        var framework = System.IO.Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = Assemblies.Core.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.All(references, name => Assert.True(
            System.IO.File.Exists(System.IO.Path.Combine(framework, name + ".dll")),
            $"O núcleo referencia '{name}', que não faz parte do framework compartilhado."));
    }

    [Fact]
    public void Core_DoesNotDependOnDataFormatsDiOrUseCases()
        => Types().That().ResideInAssembly(Assemblies.Core)
            .Should().NotDependOnAny(Types().That().ResideInNamespace("System.Xml")
                .Or().ResideInNamespace("System.Xml.Serialization")
                .Or().ResideInNamespace("System.Text.Json")
                .Or().ResideInNamespace("System.Text.Json.Serialization")
                .Or().ResideInNamespace("System.Text.Json.Serialization.Metadata")
                .Or().ResideInNamespace("Microsoft.Extensions.DependencyInjection")
                .Or().ResideInAssembly(Assemblies.Xml)
                .Or().ResideInAssembly(Assemblies.DependencyInjection)
                .Or().ResideInAssembly(Assemblies.InPlace)
                .Or().ResideInAssembly(Assemblies.Json)
                .Or().ResideInAssembly(Assemblies.Csv))
            .Because("o núcleo não pode conhecer XML, JSON, CSV, DI ou casos de uso")
            .Check(Assemblies.Architecture);

    [Theory]
    [InlineData("System.Text.Json")]
    [InlineData("System.Xml")]
    [InlineData("System.Private.Xml")]
    [InlineData("System.Xml.ReaderWriter")]
    [InlineData("System.Xml.XmlSerializer")]
    public void Core_DoesNotReferenceDataFormatAssemblies(string forbidden)
    {
        // System.Text.Json começa com "System" e passaria pela regra da BCL; por isso a proibição explícita (ADR 0013).
        var references = Assemblies.Core.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.DoesNotContain(forbidden, references);
    }

    [Fact]
    public void Core_DoesNotMentionCsvOrJsonInTypeNames()
    {
        var offenders = Assemblies.Core.GetTypes()
            .Where(t => t.FullName!.Contains("Json", StringComparison.OrdinalIgnoreCase) || t.FullName.Contains("Csv", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.FullName)
            .ToArray();
        Assert.Empty(offenders);
    }

    [Fact]
    public void CsvPackage_ReferencesOnlyTheCoreAndTheBaseClassLibrary()
    {
        var references = Assemblies.Csv.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.All(references, name => Assert.True(
            name == "MemQuery" || (name.StartsWith("System", StringComparison.Ordinal) && name != "System.Text.Json"),
            $"MemQuery.Csv referencia '{name}'; o pacote CSV não tem dependências externas."));
    }

    [Fact]
    public void OptionalPackages_DoNotDependOnEachOther()
    {
        foreach (var package in Assemblies.Optional)
        {
            foreach (var other in Assemblies.Optional.Where(a => a != package))
            {
                Types().That().ResideInAssembly(package)
                    .Should().NotDependOnAny(Types().That().ResideInAssembly(other))
                    .Because("cada pacote opcional depende só do núcleo")
                    .Check(Assemblies.Architecture);
            }
        }
    }

    [Theory]
    [InlineData("MemQuery.Xml")]
    [InlineData("MemQuery.InPlace")]
    [InlineData("MemQuery.Extensions.DependencyInjection")]
    [InlineData("MemQuery.Json")]
    [InlineData("MemQuery.Csv")]
    public void OptionalPackages_ReferenceOnlyTheCoreAmongLibraryAssemblies(string assemblyName)
    {
        var libraries = Assemblies.ByName(assemblyName).GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("MemQuery", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(["MemQuery"], libraries);
    }

    [Fact]
    public void DependencyInjection_ReferencesTheAbstractionsOfTheSameMajorAsItsTargetFramework()
    {
        // ADR 0028: a 11.0 dos Microsoft.Extensions.* só suporta net10.0+ e quebrava o build de net8.0 e net9.0 com
        // -warnaserror. Cada TFM fica na major do próprio runtime, para não forçar quem consome o pacote a subir a DI.
        var assembly = Assemblies.DependencyInjection;
        var target = new System.Runtime.Versioning.FrameworkName(
            System.Reflection.CustomAttributeExtensions
                .GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>(assembly)!.FrameworkName);
        var abstractions = assembly.GetReferencedAssemblies()
            .Single(a => a.Name == "Microsoft.Extensions.DependencyInjection.Abstractions");
        Assert.Equal(target.Version.Major, abstractions.Version!.Major);
    }

    [Fact]
    public void InternalNamespaces_AreFreeOfCycles()
        => SliceRuleDefinition.Slices()
            .Matching("MemQuery.Internal.(*)")
            .Should().BeFreeOfCycles()
            .Check(Assemblies.Architecture);
}
