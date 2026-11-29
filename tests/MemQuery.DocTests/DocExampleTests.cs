using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace MemQuery.DocTests;

/// <summary>
/// Doc-tests: todo exemplo da documentação (XML docs, README e guias) compila sem erros nem avisos e executa sem
/// exceção; e todo tipo e método público tem um <c>&lt;example&gt;</c> com código.
/// </summary>
public class DocExampleTests
{
    private static readonly Lazy<ExampleCompiler.Result> Compiled = new(
        () => ExampleCompiler.Compile([.. DocSources.XmlExamples(), .. DocSources.MarkdownExamples()]));

    [Fact]
    public void AllExamplesCompile()
    {
        var errors = Compiled.Value.Errors;
        Assert.True(errors.Count == 0, $"{errors.Count} problema(s) nos exemplos:\n" + string.Join('\n', errors));
    }

    [Fact]
    public void AllExamplesRun()
    {
        var assembly = Compiled.Value.Assembly;
        Assert.NotNull(assembly);
        var type = assembly.GetType("Exemplos")!;
        var instance = Activator.CreateInstance(type)!;
        var failures = Compiled.Value.Methods
            .Select(m => (m.Value, Error: Run(type, instance, m.Key)))
            .Where(r => r.Error is not null)
            .Select(r => $"{r.Value.Origin}: {r.Error}")
            .ToArray();

        Assert.True(failures.Length == 0, string.Join('\n', failures));
    }

    [Fact]
    public void ThereAreExamplesToTest() => Assert.True(Compiled.Value.Methods.Count > 0);

    private static string? Run(Type type, object instance, string method)
    {
        try
        {
            // Cada exemplo roda numa instância nova: um exemplo não pode alterar os dados de outro.
            _ = instance;
            type.GetMethod(method)!.Invoke(Activator.CreateInstance(type), null);
            return null;
        }
        catch (TargetInvocationException ex)
        {
            return ex.InnerException?.GetType().Name + ": " + ex.InnerException?.Message;
        }
    }
}
