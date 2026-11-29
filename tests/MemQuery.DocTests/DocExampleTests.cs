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
    [Fact]
    public void AllExamplesCompile()
    {
        var errors = CompiledExamples.All.Value.SelectMany(c => c.Errors).ToArray();
        Assert.True(errors.Length == 0, $"{errors.Length} problema(s) nos exemplos:\n" + string.Join('\n', errors));
    }

    [Fact]
    public void AllExamplesRun()
    {
        Assert.All(CompiledExamples.All.Value, c => Assert.NotNull(c.Assembly));
        var failures = CompiledExamples.All.Value
            .SelectMany(c => c.Methods.Select(m => (m.Value, Error: Run(c.Assembly!.GetType("Exemplos")!, m.Key))))
            .Where(r => r.Error is not null)
            .Select(r => $"{r.Value.Origin}: {r.Error}")
            .ToArray();

        Assert.True(failures.Length == 0, string.Join('\n', failures));
    }

    [Fact]
    public void ThereAreExamplesToTest() => Assert.All(CompiledExamples.All.Value, c => Assert.NotEmpty(c.Methods));

    private static string? Run(Type type, string method)
    {
        try
        {
            // Cada exemplo roda numa instância nova: um exemplo não pode alterar os dados de outro.
            type.GetMethod(method)!.Invoke(Activator.CreateInstance(type), null);
            return null;
        }
        catch (TargetInvocationException ex)
        {
            return ex.InnerException?.GetType().Name + ": " + ex.InnerException?.Message;
        }
    }
}
