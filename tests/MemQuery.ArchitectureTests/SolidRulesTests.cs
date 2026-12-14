using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using MemQuery.ArchitectureTests.Exemplos.Batch.Certos;
using MemQuery.ArchitectureTests.Exemplos.Batch.Errados;
using MemQuery.Csv;
using Xunit;

namespace MemQuery.ArchitectureTests;

/// <summary>
/// Evidências automatizadas de S (um tipo público por arquivo) e L (nenhum contrato enfraquecido), e as regras do
/// processamento em massa (ADR 0030): interfaces pequenas, motor sem formatos e tipos públicos do motor fechados.
/// </summary>
public class SolidRulesTests
{
    private const string Errados = "MemQuery.ArchitectureTests.Exemplos.Batch.Errados";
    private const string Certos = "MemQuery.ArchitectureTests.Exemplos.Batch.Certos";

    private static readonly Assembly[] Pacotes = [Assemblies.Core, .. Assemblies.Optional];

    private static readonly Assembly Exemplos = typeof(SolidRulesTests).Assembly;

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

    [Fact]
    public void Massa_InterfacePublica_TemNoMaximoTresMembros()
    {
        // Todas as interfaces públicas de hoje (ICondition, IAccumulator, IAggregator...) já têm 3 membros ou menos,
        // então a regra vale para todas, sem lista de exceções: nenhuma pode crescer e nenhuma nova pode passar de 3.
        var grandes = RegrasDeMassa.InterfacesGrandes(Pacotes.SelectMany(a => a.GetExportedTypes()));

        Assert.Empty(grandes.Select(i => $"{i.Key}: {i.Value} membros"));
    }

    [Fact]
    public void Massa_TiposDoMotor_NaoDependemDeXmlJsonNemDosPacotesDeFormato()
        => Assert.Empty(RegrasDeMassa.DependenciasProibidas(RegrasDeMassa.NoNamespace(RegrasDeMassa.NamespaceDoMotor, Pacotes)));

    [Fact]
    public void Massa_TiposPublicosDoMotor_SaoSeladosOuAbstratos()
        => Assert.Empty(RegrasDeMassa.ClassesPublicasAbertas(RegrasDeMassa.NoNamespace(RegrasDeMassa.NamespaceDoMotor, Pacotes)));

    [Fact]
    public void RegraDeInterface_AcusaAInterfaceDeQuatroMembros()
    {
        var grandes = RegrasDeMassa.InterfacesGrandes(RegrasDeMassa.NoNamespace(Errados, Exemplos));

        Assert.Equal(new Dictionary<string, int> { [typeof(IContratoGrande).FullName!] = 4 }, grandes);
    }

    [Fact]
    public void RegraDeInterface_AceitaAInterfaceDeTresMembros()
    {
        Assert.Equal(3, RegrasDeMassa.Membros(typeof(IFonteDeArquivos)));
        Assert.Empty(RegrasDeMassa.InterfacesGrandes(RegrasDeMassa.NoNamespace(Certos, Exemplos)));
    }

    [Fact]
    public void RegraDeClasseFechada_AcusaAClassePublicaAberta()
        => Assert.Equal([typeof(MotorAberto).FullName!], RegrasDeMassa.ClassesPublicasAbertas(RegrasDeMassa.NoNamespace(Errados, Exemplos)));

    [Fact]
    public void RegraDeClasseFechada_AceitaSeladaAbstrataEEstatica()
        => Assert.Empty(RegrasDeMassa.ClassesPublicasAbertas(RegrasDeMassa.NoNamespace(Certos, Exemplos)));

    [Theory]
    [InlineData(typeof(LeitorComXmlNaAssinatura), typeof(XmlReader))]
    [InlineData(typeof(LeitorComJsonNoCorpo), typeof(JsonDocument))]
    [InlineData(typeof(LeitorComPacoteDeFormato), typeof(CsvOptions))]
    public void RegraDeDependencia_AcusaXmlJsonEPacoteDeFormato(Type tipo, Type dependencia)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        ArgumentNullException.ThrowIfNull(dependencia);
        Assert.Contains($"{tipo.FullName} -> {dependencia.FullName}", RegrasDeMassa.DependenciasProibidas([tipo]));
    }

    [Fact]
    public void RegraDeDependencia_AceitaBclEAbstracoes()
        => Assert.Empty(RegrasDeMassa.DependenciasProibidas(RegrasDeMassa.NoNamespace(Certos, Exemplos)));

    [Fact]
    public void RegraDeDependencia_AcusaOPacoteXmlReal()
        => Assert.NotEmpty(RegrasDeMassa.DependenciasProibidas(Assemblies.Xml.GetTypes()));

    [Fact]
    public void NamespaceDoMotor_IncluiSubnamespacesESoEle()
    {
        var tipos = RegrasDeMassa.NoNamespace("MemQuery.ArchitectureTests.Exemplos.Batch", Exemplos);

        Assert.Contains(typeof(MotorAberto), tipos);
        Assert.Contains(typeof(MotorSelado), tipos);
        Assert.DoesNotContain(typeof(SolidRulesTests), tipos);
        Assert.Empty(RegrasDeMassa.NoNamespace("MemQuery.ArchitectureTests.Exemplos.Bat", Exemplos));
    }
}
